# UIAdaptationKit — 屏幕适配系统指南 / Screen Adaptation Guide

## 中文

### 定位与依赖

`UIAdaptationKit`（命名空间 `StellarFramework.UI.Adaptation`，程序集 `StellarFramework.UIAdaptationKit`）是可独立使用的 UGUI 多机型屏幕适配 Kit，解决不同分辨率、长宽比、横竖屏、Safe Area、硬件圆角和挖孔/灵动岛下的布局可用性问题。

依赖边界：

- 运行时程序集 `StellarFramework.UIAdaptationKit` 仅依赖 `UnityEngine.UI`，不依赖 `UIKit`、`ResKit`、`SingletonKit` 或其他任何运行时 Kit。
- Editor 预览与风险检查位于 `StellarFramework.ToolsHub.UIAdaptationKit.Editor`（`UIAdaptationKitHubModule`），运行时不会引用它。
- 不依赖设备型号白名单；业务层只声明 `None` / `SafeArea` / `PreciseCutout` 设计意图，由运行时的 `UIDisplayGeometry` 和自动降级链路解析最终策略。

### 核心类型速览

| 类型 | 职责 |
| --- | --- |
| `UIAdaptationProfile` | `ScriptableObject` 资产，定义 `DesignResolution`、`DefaultMatchWidthOrHeight`、`ApplySafeArea`、圆角安全内缩策略与 `UIAdaptationBreakpoint[]` |
| `UIAdaptationController` | 挂在 Canvas 根节点（`RequireComponent(typeof(CanvasScaler))`），驱动 `CanvasScaler`、`SafeAreaRoot` 锚点、硬件圆角探测与事件派发 |
| `UIDisplayGeometry` | 屏幕像素空间几何快照（左下角原点）：`Width`、`Height`、`SafeArea`、`SafeAreaDataValid`、`HasSafeAreaInsets`、`Cutouts`、`RoundedCorners` |
| `UIRoundedCornerInsets` | 四角硬件圆角半径值类型，提供 `ApplyToSafeArea` 与 `AppendCornerExclusionRects`，默认安全内缩系数 `DefaultSafeInsetFactor`（$1 - \sqrt{2}/2 \approx 0.2929$） |
| `UIRoundedCornerPadding` | 局部圆角避让组件，挂在全屏 HUD 容器或贴角控件组上，按 `RoundedCorners` 自动向内收缩 `offsetMin` / `offsetMax`，禁用时恢复基线 |
| `UICutoutAwareLayout` | 精确挖孔/危险区避让组件，基于 `UICutoutLayoutSolver` 仅移动与危险区相交的目标 `RectTransform` |
| `UILayoutVariant` | 断点布局变体组件，仅监听 `UIAdaptationController.BreakpointChanged`，在断点切换时应用预捕获的 `UILayoutTargetState` 快照 |

### 推荐 Canvas 层级与接入方式

独立使用（不依赖 UIKit）时的标准层级：

```text
UIAdaptationRoot (Canvas + CanvasScaler + GraphicRaycaster + UIAdaptationController)
├─ FullScreenRoot  (Stretch 0..1)  -> 背景、全屏特效、带 UICutoutAwareLayout / UIRoundedCornerPadding 的 HUD
└─ SafeAreaRoot    (Stretch 0..1)  -> 常规页面、弹窗、列表、按钮（由 Controller 自动写入归一化锚点）
```

搭配 `UIKit` 时，标准 `UIRoot` 的 `StaticCanvas` 与 `DynamicCanvas` 各自包含一套 `FullScreenRoot` / `SafeAreaRoot`，通过 `UIAdaptationController.ConfigureSafeAreaRoots(profile, safeAreaRoots)` 同步驱动全部 `SafeAreaRoot`。

### 运行时接入示例

```csharp
using StellarFramework.UI.Adaptation;
using UnityEngine;

public sealed class AdaptationBootstrap : MonoBehaviour
{
    [SerializeField] private UIAdaptationController controller;
    [SerializeField] private UIAdaptationProfile profile;
    [SerializeField] private RectTransform safeAreaRoot;
    [SerializeField] private UICutoutAwareLayout hudCutoutLayout;
    [SerializeField] private RectTransform topLeftBackButton;
    [SerializeField] private RectTransform topCenterTitle;

    private void Awake()
    {
        // 1. 配置圆角屏内缩（Android 12+ 自动读取系统真实圆角；其余平台在长宽比 >= 2.0 时按 4.5% 短边回退）
        profile.ConfigureRoundedCorners(
            applyRoundedCornerSafeInset: true,
            cornerSafeInsetFactor: 0.30f,
            fallbackCornerRadiusRatio: 0.045f,
            fallbackCornerMinShapeAspect: 2.0f);

        // 2. 绑定 Controller 与 SafeAreaRoot 并立即应用当前屏幕
        controller.Configure(profile, safeAreaRoot);
        controller.BreakpointChanged += OnBreakpointChanged;
        controller.ApplyCurrentScreen();

        // 3. 为全屏 HUD 配置精确 Cutout 避让与自动降级
        hudCutoutLayout.ConfigureAvoidance(
            UIDisplayAvoidanceMode.PreciseCutout,
            UIDisplayFallbackMode.Automatic);
        hudCutoutLayout.Configure(
            controller,
            UICutoutSource.System,
            UICutoutEdge.Top,
            new[]
            {
                new UICutoutTarget(topLeftBackButton, UICutoutAvoidanceAxis.Horizontal),
                new UICutoutTarget(topCenterTitle, UICutoutAvoidanceAxis.Vertical)
            });
        hudCutoutLayout.RefreshNow();
    }

    private void OnDestroy()
    {
        if (controller != null)
        {
            controller.BreakpointChanged -= OnBreakpointChanged;
        }
    }

    private void OnBreakpointChanged(string breakpointId)
    {
        Debug.Log($"Active UI breakpoint: {breakpointId}");
    }
}
```

### 关键机制说明

#### 1. Shape Aspect 与 Breakpoint（`UIAdaptationProfile` & `UILayoutVariant`）

- 形状比例统一计算为 `UIAdaptationProfile.CalculateShapeAspect(w, h) = max(w, h) / min(w, h)`（始终 $\ge 1$），横竖屏方向由 `UIAdaptationProfile.ResolveOrientation(w, h)` 返回 `UIAdaptationOrientation.Landscape` / `Portrait` 单独判断。因此 2400×1080 与 1080×2400 共用同一长宽比区间（约 2.222），无需维护两套倒数配置。
- `UIAdaptationController` 在 `LateUpdate` 中按值比较 `Screen.width`、`Screen.height`、`Screen.safeArea`，变化时立即刷新；系统 `Screen.cutouts` 默认每 `0.5s` 低频探测一次，避免每帧分配数组。外部测试或自定义平台适配器可调用 `controller.Apply(width, height, safeArea, cutouts, roundedCorners)` 注入自定义几何数据，调用 `controller.RefreshDisplayGeometry()` 可立即重新采样系统屏幕。
- `UILayoutVariant` 只订阅 `controller.BreakpointChanged`，在断点真正切换时应用该断点下预捕获的 `anchorMin/anchorMax/pivot/anchoredPosition/sizeDelta/localScale/activeSelf` 快照，不做逐帧重算。

#### 2. 硬件圆角适配（`UIRoundedCornerInsets` & `UIRoundedCornerPadding`）

- `UIAdaptationController` 在 Android 12+（API 31+）通过 `WindowInsets.getRoundedCorner` 读取四角真实圆角半径；其他平台返回 `UIRoundedCornerInsets.None`，由 `UIAdaptationProfile.ResolveEffectiveRoundedCorners` 按 `FallbackCornerRadiusRatio` 与 `FallbackCornerMinShapeAspect`（默认 `>= 2.0`，不影响普通 16:9 平面显示器）计算保底圆角。
- 当 `Profile.ApplySafeArea` 与 `Profile.ApplyRoundedCornerSafeInset` 同时启用时，`SafeAreaRoot` 会通过 `UIRoundedCornerInsets.ApplyToSafeArea` 自动合并圆角安全内缩。
- 对于挂在 `FullScreenRoot` 下但贴近四角的 HUD 容器，可单独挂载 `UIRoundedCornerPadding`，按需要独立勾选 `_applyLeft / _applyRight / _applyTop / _applyBottom` 并设置 `_insetFactor`（默认 `0.30`），自动按当前 `Canvas.scaleFactor` 换算像素为 Canvas 单位收缩边距。

#### 3. 精确 Cutout 避让与自动降级（`UICutoutAwareLayout`）

- 设计意图（`UIDisplayAvoidanceMode`）：
  - `None`：不做避让（背景、视频、过场）
  - `SafeArea`：目标全部收缩进系统安全区
  - `PreciseCutout`：只移动与真实挖孔/手动排除区相交的目标（例如仅中央灵动岛挡住标题时，左右按钮保持原位）
- 数据源（`UICutoutSource`）：`System`、`Manual`、`SystemAndManual`；手动排除区由 `UIManualExclusionZone` 以归一化矩形 + 方向配置。
- 边缘与轴向约束：`UICutoutEdge`（`Top` / `Bottom` / `Any`），每个 `UICutoutTarget` 可独立指定 `UICutoutAvoidanceAxis`（`Auto` / `Horizontal` / `Vertical`）。
- 降级策略（`UIDisplayFallbackMode`）与运行时实际模式（`EffectiveMode`，类型为 `UIDisplayResolvedMode`）：
  - `Automatic`（推荐默认）：`PreciseCutout` 无有效 Cutout 数据或无解时，优先退到 `SafeArea`（需 `HasSafeAreaInsets`）；若 `SafeArea` 也不可用或返回全屏，再退到按设计短边换算的 `EdgePadding`。
  - `SafeArea`：仅允许退到 `SafeArea`，不可用时退为 `None`。
  - `EdgePadding`：直接退到参考像素边距。
  - `None`：不做降级，仅适合固定硬件项目。

### ToolsHub 预览与风险检查工作流

在 Unity 菜单打开 `StellarFramework -> Tools Hub -> UIAdaptationKit`（`UIAdaptationKitHubModule`）：

1. **创建推荐 Profile**：点击 **创建推荐 Adaptation Profile**，一键生成包含 `tablet`（1.00–1.59, Match 0.70）、`phone`（1.60–1.94, Match 0.50）、`phone_tall`（1.95–2.60, Match 0.35）的 `UIAdaptationProfile` 资产。
2. **搭建或绑定根节点**：点击 **一键创建独立 UIAdaptation Root** 生成标准 `FullScreenRoot / SafeAreaRoot` 层级，或选中现有 `UIRoot` 点击 **添加并配置 Adaptation Controller** 自动发现并绑定全部 `SafeAreaRoot`。
3. **设备与挖孔预览**：使用快捷按钮切换 `16:9`、`20:9`、`4:3`、`19.5:9 竖屏` 或输入自定义宽高与 `Safe Insets L/B/R/T`；勾选模拟挖孔并选择 `None`、`Center Punch`、`Dynamic Island`、`Left Punch` 或自定义像素矩形；点击 **应用当前 Preview 到选中 UIRoot** 立即在 Scene/Game 视图查看 `CanvasScaler`、`SafeAreaRoot`、`UILayoutVariant` 与 `UICutoutAwareLayout` 的实际效果。
4. **捕获与预览 Layout Variant**：在特定断点下手动调整目标子树 RectTransform，填写断点 ID（如 `tablet`）点击 **捕获当前布局**，之后可随时点击 **应用该 Variant 预览** 验证不同断点快照。
5. **运行风险检查（Validator）**：点击 **检查当前 UIRoot / Panel**，只读报告以下风险（不会擅自修改 UI）：
   - 缺少 `CanvasScaler` 或未设为 `ScaleWithScreenSize`
   - Profile 启用了 Safe Area 但层级内缺少 `SafeAreaRoot`
   - `UICutoutAwareLayout` 启用了避让但 `Targets` 为空、`Fallback=None` 或 `Source=Manual` 但未配 `ManualExclusions`
   - 中心固定锚点（`0.5, 0.5`）却偏离中心超过 30% 设计尺寸的贴边控件（宽窄屏易漂移）
   - 同方向下 `UIAdaptationBreakpoint` 的 Aspect 区间重叠

### 常见坑与排查

1. **同时将控件放在 `SafeAreaRoot` 下又对它套用 `UIRoundedCornerPadding`**：若 Profile 已开启 `ApplyRoundedCornerSafeInset`，`SafeAreaRoot` 已经包含圆角内缩，再次叠加 `UIRoundedCornerPadding` 会导致双重内缩。`UIRoundedCornerPadding` 主要用于 `FullScreenRoot` 下的贴角 HUD。
2. **代码动态移动了 `UICutoutAwareLayout` 的目标后位置回弹**：`UICutoutAwareLayout` 会记录目标的基线 `anchoredPosition`，几何变化时先恢复基线再施加偏移。若其他逻辑主动改了布局且未触发断点切换，需要调用 `cutoutLayout.CaptureCurrentLayout()` 重新捕获基线。
3. **手动调用 `Apply(...)` 后不再响应系统 Cutout 轮询**：`Apply(...)` 是测试与外部平台适配器入口，会暂停内置 `Screen.cutouts` 轮询；恢复实时系统监测需调用 `ApplyCurrentScreen()` 或 `RefreshDisplayGeometry()`。
4. **断点顺序覆盖**：当两个 `UIAdaptationBreakpoint` 的 Aspect 区间重叠时，`ResolveBreakpoint` 按数组顺序命中第一个匹配项，务必通过 ToolsHub Validator 检查重叠警告。

---

## English

### Scope & Dependencies

`UIAdaptationKit` (namespace `StellarFramework.UI.Adaptation`, assembly `StellarFramework.UIAdaptationKit`) is a standalone UGUI screen-adaptation Kit handling aspect ratios, orientation changes, Safe Area insets, hardware rounded corners, and display cutouts/notches.

Dependency boundary:

- Runtime assembly `StellarFramework.UIAdaptationKit` depends only on `UnityEngine.UI`, with zero dependency on `UIKit`, `ResKit`, `SingletonKit`, or any other runtime Kit.
- Editor preview and validation live in `StellarFramework.ToolsHub.UIAdaptationKit.Editor` (`UIAdaptationKitHubModule`) and are never referenced by runtime code.
- No device-model allowlists: UI authors declare design intent (`None`, `SafeArea`, or `PreciseCutout`), while runtime `UIDisplayGeometry` and the fallback pipeline resolve the active mode.

### Core Types Overview

| Type | Responsibility |
| --- | --- |
| `UIAdaptationProfile` | `ScriptableObject` defining `DesignResolution`, `DefaultMatchWidthOrHeight`, `ApplySafeArea`, rounded-corner settings, and `UIAdaptationBreakpoint[]` |
| `UIAdaptationController` | Component on the root Canvas (`RequireComponent(typeof(CanvasScaler))`) driving `CanvasScaler`, `SafeAreaRoot` anchors, hardware corner probing, and change events |
| `UIDisplayGeometry` | Screen-pixel geometry snapshot (bottom-left origin): `Width`, `Height`, `SafeArea`, `SafeAreaDataValid`, `HasSafeAreaInsets`, `Cutouts`, `RoundedCorners` |
| `UIRoundedCornerInsets` | Per-corner pixel radii struct with `ApplyToSafeArea` and `AppendCornerExclusionRects`; default safe inset factor `DefaultSafeInsetFactor` ($1 - \sqrt{2}/2 \approx 0.2929$) |
| `UIRoundedCornerPadding` | Local rounded-corner padding component for full-screen HUD containers or corner button groups; shrinks `offsetMin` / `offsetMax` when enabled and restores baseline on disable |
| `UICutoutAwareLayout` | Target-level cutout avoidance component powered by `UICutoutLayoutSolver`, shifting only targets that intersect exclusion zones |
| `UILayoutVariant` | Breakpoint layout snapshot component listening to `UIAdaptationController.BreakpointChanged` and applying captured `UILayoutTargetState` arrays only when the breakpoint changes |

### Recommended Canvas Hierarchy

Standalone setup (without `UIKit`):

```text
UIAdaptationRoot (Canvas + CanvasScaler + GraphicRaycaster + UIAdaptationController)
├─ FullScreenRoot  (Stretch 0..1)  -> backgrounds, VFX, HUDs using UICutoutAwareLayout / UIRoundedCornerPadding
└─ SafeAreaRoot    (Stretch 0..1)  -> standard pages, dialogs, lists, buttons (anchors driven by Controller)
```

When combined with `UIKit`, `StaticCanvas` and `DynamicCanvas` each own a `FullScreenRoot` and `SafeAreaRoot`, and `UIAdaptationController.ConfigureSafeAreaRoots(profile, safeAreaRoots)` drives all of them together.

### Runtime Setup Example

```csharp
using StellarFramework.UI.Adaptation;
using UnityEngine;

public sealed class AdaptationBootstrap : MonoBehaviour
{
    [SerializeField] private UIAdaptationController controller;
    [SerializeField] private UIAdaptationProfile profile;
    [SerializeField] private RectTransform safeAreaRoot;
    [SerializeField] private UICutoutAwareLayout hudCutoutLayout;
    [SerializeField] private RectTransform topLeftBackButton;
    [SerializeField] private RectTransform topCenterTitle;

    private void Awake()
    {
        // 1. Configure rounded-corner insets (Android 12+ reads OS radii; other platforms fall back when aspect >= 2.0)
        profile.ConfigureRoundedCorners(
            applyRoundedCornerSafeInset: true,
            cornerSafeInsetFactor: 0.30f,
            fallbackCornerRadiusRatio: 0.045f,
            fallbackCornerMinShapeAspect: 2.0f);

        // 2. Bind controller to SafeAreaRoot and apply current screen immediately
        controller.Configure(profile, safeAreaRoot);
        controller.BreakpointChanged += OnBreakpointChanged;
        controller.ApplyCurrentScreen();

        // 3. Configure precise cutout avoidance with automatic fallback for a full-screen HUD
        hudCutoutLayout.ConfigureAvoidance(
            UIDisplayAvoidanceMode.PreciseCutout,
            UIDisplayFallbackMode.Automatic);
        hudCutoutLayout.Configure(
            controller,
            UICutoutSource.System,
            UICutoutEdge.Top,
            new[]
            {
                new UICutoutTarget(topLeftBackButton, UICutoutAvoidanceAxis.Horizontal),
                new UICutoutTarget(topCenterTitle, UICutoutAvoidanceAxis.Vertical)
            });
        hudCutoutLayout.RefreshNow();
    }

    private void OnDestroy()
    {
        if (controller != null)
        {
            controller.BreakpointChanged -= OnBreakpointChanged;
        }
    }

    private void OnBreakpointChanged(string breakpointId)
    {
        Debug.Log($"Active UI breakpoint: {breakpointId}");
    }
}
```

### Key Mechanisms

#### 1. Shape Aspect & Breakpoints (`UIAdaptationProfile` & `UILayoutVariant`)

- Shape aspect is always `UIAdaptationProfile.CalculateShapeAspect(w, h) = max(w, h) / min(w, h)` ($\ge 1$), while orientation is resolved independently via `UIAdaptationProfile.ResolveOrientation(w, h)` (`UIAdaptationOrientation.Landscape` / `Portrait`). Both 2400×1080 and 1080×2400 share the same ~2.222 shape aspect range.
- `UIAdaptationController.LateUpdate` compares `Screen.width`, `Screen.height`, and `Screen.safeArea` by value and reapplies immediately on change. `Screen.cutouts` is probed at a low `0.5s` interval to avoid per-frame array allocations. Tests or platform adapters can inject custom snapshots via `controller.Apply(width, height, safeArea, cutouts, roundedCorners)`, and `controller.RefreshDisplayGeometry()` forces an immediate system re-sample.
- `UILayoutVariant` subscribes only to `controller.BreakpointChanged` and applies captured `anchorMin`, `anchorMax`, `pivot`, `anchoredPosition`, `sizeDelta`, `localScale`, and `activeSelf` states once per breakpoint transition.

#### 2. Rounded Corners (`UIRoundedCornerInsets` & `UIRoundedCornerPadding`)

- On Android 12+ (API 31+), `UIAdaptationController` queries native corner radii through `WindowInsets.getRoundedCorner`. On other platforms it returns `UIRoundedCornerInsets.None`, letting `UIAdaptationProfile.ResolveEffectiveRoundedCorners` apply a fallback ratio when the shape aspect meets `FallbackCornerMinShapeAspect` (default `2.0`, leaving standard 16:9 flat monitors untouched).
- When both `ApplySafeArea` and `ApplyRoundedCornerSafeInset` are enabled, `SafeAreaRoot` automatically intersects its bounds with `UIRoundedCornerInsets.ApplyToSafeArea`.
- For corner HUD widgets placed under `FullScreenRoot`, attach `UIRoundedCornerPadding` and toggle `_applyLeft`, `_applyRight`, `_applyTop`, `_applyBottom` plus `_insetFactor` (default `0.30`). Offsets are converted from screen pixels using `Canvas.scaleFactor` and restored automatically in `OnDisable`.

#### 3. Cutout Avoidance & Fallback Chain (`UICutoutAwareLayout`)

- Authoring modes (`UIDisplayAvoidanceMode`):
  - `None`: No avoidance (backgrounds, videos, transitions)
  - `SafeArea`: Contain all targets inside the safe area
  - `PreciseCutout`: Shift only targets that overlap a cutout or manual exclusion zone (e.g., a centered Dynamic Island moves only the title while leaving corner buttons intact)
- Sources (`UICutoutSource`): `System`, `Manual`, or `SystemAndManual` (using `UIManualExclusionZone` normalized rects filtered by orientation).
- Edge & axis constraints: `UICutoutEdge` (`Top` / `Bottom` / `Any`) and per-target `UICutoutAvoidanceAxis` (`Auto` / `Horizontal` / `Vertical`).
- Fallback policy (`UIDisplayFallbackMode`) and resolved runtime mode (`EffectiveMode` of type `UIDisplayResolvedMode`):
  - `Automatic` (recommended default): When `PreciseCutout` has no usable cutouts or cannot solve containment, falls back to `SafeArea` (if `HasSafeAreaInsets`), and otherwise to reference-scaled `EdgePadding`.
  - `SafeArea`: Falls back only to `SafeArea`, or `None` if unavailable.
  - `EdgePadding`: Falls back directly to conservative reference-pixel padding.
  - `None`: Disables fallback (only for controlled fixed-hardware targets).

### ToolsHub Preview & Validation Workflow

Open `StellarFramework -> Tools Hub -> UIAdaptationKit` (`UIAdaptationKitHubModule`):

1. **Create a Profile**: Click **Create Recommended Adaptation Profile** to generate a `UIAdaptationProfile` asset with `tablet` (1.00–1.59, Match 0.70), `phone` (1.60–1.94, Match 0.50), and `phone_tall` (1.95–2.60, Match 0.35).
2. **Create or wire a Root**: Click **Create Standalone UIAdaptation Root** to build a `FullScreenRoot` / `SafeAreaRoot` canvas, or select an existing `UIRoot` and click **Add & Configure Adaptation Controller** to auto-bind all `SafeAreaRoot` transforms.
3. **Preview Devices & Cutouts**: Switch between `16:9`, `20:9`, `4:3`, and `19.5:9 Portrait` presets or enter custom Width/Height and `Safe Insets L/B/R/T`; simulate `None`, `Center Punch`, `Dynamic Island`, `Left Punch`, or a custom pixel `Rect`; click **Apply Current Preview to Selected UIRoot** to inspect `CanvasScaler`, `SafeAreaRoot`, `UILayoutVariant`, and `UICutoutAwareLayout` in place.
4. **Capture & Preview Layout Variants**: Adjust a subtree for a target breakpoint ID (such as `tablet`), click **Capture Current Layout**, and use **Preview This Variant** to verify switching.
5. **Run Validator**: Click **Validate Selected UIRoot / Panel** for read-only risk checks (never mutates your hierarchy):
   - Missing `CanvasScaler` or scale mode not set to `ScaleWithScreenSize`
   - `ApplySafeArea` enabled without any `SafeAreaRoot` in the hierarchy
   - `UICutoutAwareLayout` with empty `Targets`, `Fallback=None`, or `Source=Manual` without `ManualExclusions`
   - Fixed center-anchored (`0.5, 0.5`) controls positioned more than 30% off-center (drift risk across aspect ratios)
   - Overlapping `UIAdaptationBreakpoint` aspect ranges for the same orientation

### Common Pitfalls

1. **Double-insetting rounded corners**: If `UIAdaptationProfile.ApplyRoundedCornerSafeInset` is enabled, `SafeAreaRoot` already includes rounded-corner insets. Do not also add `UIRoundedCornerPadding` to children inside `SafeAreaRoot`; reserve it for corner HUD groups under `FullScreenRoot`.
2. **Stale cutout baselines after dynamic layout edits**: `UICutoutAwareLayout` restores captured baseline positions before applying offsets. If runtime code moves targets outside a breakpoint transition, call `cutoutLayout.CaptureCurrentLayout()` so the new positions become the baseline.
3. **Cutout polling paused after `Apply(...)`**: Calling `controller.Apply(...)` switches the controller into explicit snapshot mode (used by tests and custom platform adapters). Call `ApplyCurrentScreen()` or `RefreshDisplayGeometry()` to resume periodic system cutout probing.
4. **Overlapping breakpoint ranges**: `ResolveBreakpoint` returns the first matching entry in array order. Keep breakpoint aspect ranges disjoint and run the ToolsHub Validator after edits.
