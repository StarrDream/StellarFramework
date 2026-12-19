# UIKit — 界面系统指南 / UI System Guide

## 中文

### 定位与依赖

`UIKit`（命名空间 `StellarFramework.UI`，程序集 `StellarFramework.UIKit`）是 Unity UGUI 面板的统一运行时入口，负责：

- 初始化与管理 `UIRoot`（`StaticCanvas` / `DynamicCanvas`、`FullScreenRoot` / `SafeAreaRoot` 及五层挂载点）
- 单例面板的加载、缓存、并发加载合并与销毁
- 栈式导航（`Push` / `Pop` / `PopTo` / `ClearStack`）与全屏面板自动遮挡/恢复
- 多实例面板管理（弹窗、提示、详情卡等可并存面板）
- 托管子视图（`UISubViewBase`）生命周期同步
- 自动模态遮罩、分层 `sortingOrder` 分配与异步过渡期防点穿输入锁

依赖边界：

- `StellarFramework.UIKit` 依赖 `StellarFramework.Runtime`、`StellarFramework.SingletonKit`、`StellarFramework.LogKit` 与 `UniTask`（`STELLAR_UNITASK`）。
- `UIKit` 核心默认内置 `ResourcesUILoadStrategy`，不强依赖 `ResKit`。导入可选适配器 `StellarFramework.UIKit.ResKit` 后，`UIKitResKitInstaller` 会在启动前自动将默认策略切换为 `ResKitUILoadStrategy`。
- 与 `UIAdaptationKit` 解耦；标准 `UIRoot` 预留了 `FullScreenRoot` / `SafeAreaRoot` 节点供二者组合。

### 核心类型速览

| 类型 | 职责 |
| --- | --- |
| `UIKit` | 单例主入口，提供初始化、开/关/预加载、页面栈、多实例与快照诊断 API |
| `UIPanelBase` | 面板抽象基类，定义层级、区域、模态、排序、过渡动画钩子与 SubView 托管 |
| `StellarUIPanel` | 继承 `UIPanelBase` 并实现 `IView`，自动衔接 MSV 的 `OnBind` / `OnUnbind` 与 `RegisterCleanup` |
| `UIPanelDataBase` | 强类型面板入参基类，配合 `TryGetPanelData<T>` 解包 |
| `UISubViewBase` | 宿主面板下属子视图/页签基类，随宿主关闭自动隐藏、随宿主销毁自动释放 |
| `UIKitSettings` | `ScriptableObject` 配置（默认 `Resources/UIKitSettings`），定义 `UIRootPath`、`PanelPathFormat` 与 `AllowSyncLoad` |
| `IUILoadStrategy` | 加载策略接口，内置 `ResourcesUILoadStrategy` 与可选 `ResKitUILoadStrategy` |
| `UIKitRuntimeSnapshot` | 运行时只读诊断快照，由 `UIKit.TakeSnapshot()` / `UIKit.LogSnapshot()` 输出 |

#### 面板配置枚举（`UIPanelBase` 嵌套枚举）

- `UIPanelBase.PanelLayer`：`Bottom = 0`、`Middle = 1`、`Top = 2`、`Popup = 3`、`System = 4`
- `UIPanelBase.PanelCanvasRole`：`Dynamic = 0`（常规切换页）、`Static = 1`（常驻 HUD）
- `UIPanelBase.PanelLayoutRegion`：`FullScreen = 0`（背景/遮罩/全屏视觉）、`SafeArea = 1`（按钮/导航/关键交互）

### 初始化与加载策略

在打开任何面板前必须先初始化 `UIKit`。推荐在启动流程中使用异步初始化：

```csharp
using Cysharp.Threading.Tasks;
using StellarFramework.UI;

public static class UIStartup
{
    public static async UniTask InitializeUIAsync()
    {
        // 可选：在 InitAsync 之前自定义 Settings 或显式注入加载策略
        // UIKit.Instance.Configure(customSettings);
        // UIKit.Instance.Configure(new ResKitUILoadStrategy(customSettings));

        await UIKit.Instance.InitAsync();
    }
}
```

加载策略解析规则：

1. 未安装 `StellarFramework.UIKit.ResKit` 时，默认通过 `ResourcesUILoadStrategy` 从 `UIKitSettings` 配置的 `UIRootPath`（默认 `UIPanel/UIRoot`）和 `PanelPathFormat`（默认 `UIPanel/{0}`）加载。
2. 安装 `StellarFramework.UIKit.ResKit` 后，`UIKitResKitInstaller` 通过 `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]` 调用 `UIKit.RegisterDefaultLoadStrategyFactory(settings => new ResKitUILoadStrategy(settings))`，自动改由 `ResKit` 加载。
3. 需要在初始化前替换策略时，调用 `UIKit.Instance.Configure(IUILoadStrategy)` 或 `UIKit.Instance.Configure(UIKitSettings)`；初始化开始后不可再次 `Configure`。
4. 同步 API（`Init` / `Open` / `Push` / `Preload` / `OpenInstance`）仅在当前策略 `SupportSyncLoad == true` 时可用；Addressables 或远端热更资源统一使用 `*Async` 接口。

### 完整示例：StellarUIPanel + UISubViewBase

在 MSV 架构项目中，优先继承 `StellarUIPanel` 而非直接继承 `UIPanelBase`。它只暴露 `IReadOnlyArchitecture`，在 `OnOpen` 自动执行 `OnBind()`，在 `OnClose` 与 `OnDestroy` 自动执行 `OnUnbind()` 并按逆序执行所有通过 `RegisterCleanup` 注册的清理回调（如事件注销、`BindableProperty` 监听注销或 `ResScope.Dispose`）。

```csharp
using System.Threading;
using Cysharp.Threading.Tasks;
using StellarFramework;
using StellarFramework.Res;
using StellarFramework.UI;
using UnityEngine;
using UnityEngine.UI;

namespace MyGame.UI
{
    public sealed class InventoryPanelData : UIPanelDataBase
    {
        public int InitialTabIndex;
    }

    public sealed class EquipmentTabSubView : UISubViewBase
    {
        [SerializeField] private Text titleText;

        protected override void OnInit()
        {
            // 首次绑定到宿主面板时执行一次
        }

        protected override void OnShow(UIPanelDataBase data)
        {
            titleText.text = "Equipment";
        }

        protected override void OnHide()
        {
            // 隐藏或宿主面板关闭时自动调用
        }

        protected override void OnDispose()
        {
            // 宿主面板销毁时自动调用
        }
    }

    public sealed class InventoryPanel : StellarUIPanel
    {
        [SerializeField] private Button closeButton;
        [SerializeField] private Button equipTabButton;
        [SerializeField] private EquipmentTabSubView equipmentTab;

        private ResScope _iconScope;

        public override IReadOnlyArchitecture Architecture => GameApp.Interface;

        public override void OnInit()
        {
            // 注册子视图后，其生命周期自动跟随宿主面板
            RegisterSubView(equipmentTab);
            closeButton.onClick.AddListener(CloseSelf);
            equipTabButton.onClick.AddListener(() => ShowSubView(equipmentTab));
        }

        public override void OnOpen(UIPanelDataBase data)
        {
            // 必须调用 base.OnOpen(data) 以触发 OnBind()
            base.OnOpen(data);

            if (data != null && TryGetPanelData(data, out InventoryPanelData panelData) &&
                panelData.InitialTabIndex == 0)
            {
                ShowSubView(equipmentTab);
            }
        }

        public override void OnBind()
        {
            // 1. 订阅只读 Model 或 EventKit，并通过 RegisterCleanup 托管注销
            var inventory = this.GetReadOnlyModel<IReadOnlyInventoryModel>();
            IUnRegister unreg = inventory.Gold.RegisterWithInitValue(OnGoldChanged);
            RegisterCleanup(unreg.UnRegister);

            // 2. 托管 IDisposable（如 ResScope），关闭或销毁时自动 Dispose
            _iconScope = ResKit.CreateScope(nameof(InventoryPanel));
            RegisterCleanup(_iconScope);
        }

        public override void OnUnbind()
        {
            _iconScope = null;
        }

        public override async UniTask PlayOpenAnimationAsync(CancellationToken cancellationToken)
        {
            CanvasGroup.alpha = 0f;
            float elapsed = 0f;
            while (elapsed < 0.15f)
            {
                cancellationToken.ThrowIfCancellationRequested();
                elapsed += Time.unscaledDeltaTime;
                CanvasGroup.alpha = Mathf.Clamp01(elapsed / 0.15f);
                await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
            }
            CanvasGroup.alpha = 1f;
        }

        private void OnGoldChanged(int gold)
        {
            // 更新界面文本
        }
    }
}
```

### 常用运行操作

#### 打开、刷新、预加载与关闭

```csharp
// 异步打开并传参（同类型并发首次加载会共享同一个加载任务）
InventoryPanel panel = await UIKit.OpenAsync<InventoryPanel>(new InventoryPanelData
{
    InitialTabIndex = 0
});

// 仅预加载并缓存，不触发 OnOpen
await UIKit.PreloadAsync<InventoryPanel>();

// 获取已缓存实例（未创建返回 null）与刷新数据
InventoryPanel cached = UIKit.GetPanel<InventoryPanel>();
UIKit.RefreshPanel<InventoryPanel>(new InventoryPanelData { InitialTabIndex = 1 });

// 关闭：Close 立即关闭；CloseAsync 先播 PlayCloseAnimationAsync 再关闭
UIKit.Close<InventoryPanel>();
await UIKit.CloseAsync<InventoryPanel>();
```

#### 页面栈导航（`Push` / `Pop` / `PopTo` / `ClearStack`）

```csharp
await UIKit.PushAsync<MainMenuPanel>();
await UIKit.PushAsync<InventoryPanel>();

// 关闭栈顶并恢复下层被全屏遮挡的面板（触发 OnResume）
UIKit.Pop();

// 连续弹出直到 MainMenuPanel 成为栈顶
UIKit.PopTo<MainMenuPanel>();

// 关闭并清空栈内全部面板
UIKit.ClearStack();
```

规则说明：

- 只有通过 `Push` / `PushAsync` 打开的面板进入页面栈；普通 `Open` / `OpenAsync` 不入栈。
- 当栈内存在 `isFullScreen = true` 的面板时，其下方所有栈面板会被设置 `CanvasGroup.alpha = 0`、禁用交互并回调 `OnPause()`；当该全屏面板关闭出栈后，下层恢复显示并回调 `OnResume()`。
- 任意面板调用 `CloseSelf()` 或 `UIKit.Close<T>()` 时，通过 `UIPanelBase.OnPanelClosedGlobal` 自动从栈中移除并重算可见性。

#### 多实例面板（Multi-Instance）

适合确认框、物品提示、飘字等允许同时存在多个实例的面板。通过 `OpenInstance` / `OpenInstanceAsync` 打开时，`UIKit` 会自动标记 `panel.IsMultiInstance = true`，且关闭时销毁实例（在最后一个同类型实例关闭后通知加载策略卸载 Prefab）：

```csharp
ConfirmDialog dialog = await UIKit.OpenInstanceAsync<ConfirmDialog>(new ConfirmDialogData
{
    Message = "Discard item?"
});

// 查询同类型存活实例
var activeDialogs = UIKit.GetInstances<ConfirmDialog>();

// 关闭单个实例（面板内部也可直接调用 CloseSelf()）
await UIKit.CloseInstanceAsync(dialog);

// 关闭该类型全部实例，或关闭全部多实例面板
UIKit.CloseAllInstances<ConfirmDialog>();
UIKit.CloseAllInstances();
```

#### 模态遮罩、独立 SortingOrder 与防点穿锁

- **模态遮罩**：在面板 Prefab 勾选 `useModalBackdrop`，`UIKit` 会在面板后方自动生成全屏遮罩（使用 `backdropColor`）；勾选 `closeOnBackdropClick` 时点击空白遮罩自动关闭当前面板（兼容单例与多实例）。
- **独立 SortingOrder**：勾选 `overrideSortingOrder` 时，`UIKit` 为面板添加/配置 `Canvas`（`overrideSorting = true`）与 `GraphicRaycaster`。每层基础值按 `UIKit.GetLayerBaseSortingOrder(layer)` 以 `1000` 为步长分段，同层每个面板按 `sortingOrderStep`（默认 `100`）递增，为面板内部粒子或 3D 模型留出 `[AssignedSortingOrder + 1 .. AssignedSortingOrder + sortingOrderStep - 1]` 区间；模态遮罩自动置于 `AssignedSortingOrder - 1`。
- **过渡期防点穿锁**：`OpenAsync`、`OpenInstanceAsync`、`CloseAsync`、`CloseInstanceAsync` 期间，`UIKit` 自动在 `System` 层激活透明全屏 `[UIKit_InputShield]` 阻断输入。可通过 `UIKit.EnableTransitionInputShield` 开关，通过 `UIKit.IsInputBlocked` 查询当前是否被锁定。

#### 运行时快照与压测诊断

```csharp
UIKitRuntimeSnapshot snapshot = UIKit.TakeSnapshot();
UIKit.LogSnapshot();

// 仅用于开发期压测缓存与生命周期对称性
await UIKit.StressOpenCloseAsync<InventoryPanel>(iterations: 20);
```

### 生命周期与常见坑

1. **完整生命周期顺序**：首次创建 → `OnInit()` → `OnOpen(data)`（`StellarUIPanel` 内自动 `OnBind()`）→ `PlayOpenAnimationAsync` → （栈遮挡时 `OnPause()` / `OnResume()`）→ （`CloseAsync` 时 `PlayCloseAnimationAsync`）→ `OnClose()`（`StellarUIPanel` 先 `OnUnbind()` 并执行清理列表，再 `HideAllSubViews()` 并触发 `OnPanelClosedGlobal`）→ 若 `destroyOnClose == true` 则销毁并触发 `OnDestroy()`（自动 `DisposeSubViews()`）。
2. **重写 `OnOpen` / `OnClose` / `OnDestroy` 忘记调用 `base`**：在 `StellarUIPanel` 子类中遗漏 `base.OnOpen(data)` 会导致 `OnBind()` 不执行；遗漏 `base.OnClose()` 会导致清理列表、`OnUnbind()`、子视图隐藏与页面栈同步全部失效。
3. **复用缓存面板时重复绑定事件**：`destroyOnClose = false` 的面板每次重新打开都会调用 `OnOpen` / `OnBind`，不会再次调用 `OnInit`。所有按钮一次性的监听放 `OnInit`，所有随打开建立的 Model/Event 订阅放 `OnBind` 并配对 `RegisterCleanup`。
4. **混用 `Open` 与 `Push`**：直接 `OpenAsync` 打开的面板不会进入页面栈，此时调用 `UIKit.Pop()` 关闭的是下层栈顶而非当前视觉最上层的面板。
5. **`Root` 节点回退语义**：`UIPanelBase.Root` 优先返回 Inspector 指定的 `rootNode`，其次查找名为 `"root"` 的子节点，若不存在则回退到面板自身 `gameObject`，不要假设子节点 `"root"` 必然存在。
6. **场景重置与登出清理**：需要彻底释放全部缓存面板及加载句柄时调用 `UIKit.DestroyAllPanels()`；仅隐藏保留缓存时调用 `UIKit.CloseAllPanels()`。

---

## English

### Scope & Dependencies

`UIKit` (namespace `StellarFramework.UI`, assembly `StellarFramework.UIKit`) is the runtime entry point for Unity UGUI panels. It manages:

- `UIRoot` initialization and hierarchy routing (`StaticCanvas` / `DynamicCanvas`, `FullScreenRoot` / `SafeAreaRoot`, and five panel layers)
- Single-instance panel loading, caching, concurrent load deduplication, and teardown
- Stack navigation (`Push` / `Pop` / `PopTo` / `ClearStack`) with automatic pause/resume for lower panels obscured by fullscreen panels
- Multi-instance panels (confirm dialogs, tooltips, floating cards)
- Hosted sub-view (`UISubViewBase`) lifecycle synchronization
- Automatic modal backdrops, per-layer `sortingOrder` allocation, and transition input shields

Dependency boundary:

- `StellarFramework.UIKit` depends on `StellarFramework.Runtime`, `StellarFramework.SingletonKit`, `StellarFramework.LogKit`, and `UniTask` (`STELLAR_UNITASK`).
- Core ships with `ResourcesUILoadStrategy` and does not require `ResKit`. When the optional `StellarFramework.UIKit.ResKit` adapter is installed, `UIKitResKitInstaller` automatically swaps the default strategy factory to `ResKitUILoadStrategy` before scene load.
- Decoupled from `UIAdaptationKit`; the standard `UIRoot` provides `FullScreenRoot` and `SafeAreaRoot` containers so both Kits compose cleanly.

### Core Types Overview

| Type | Responsibility |
| --- | --- |
| `UIKit` | Singleton runtime manager for initialization, open/close/preload, stack navigation, multi-instance panels, and snapshots |
| `UIPanelBase` | Abstract panel base class defining layer, canvas role, layout region, modal backdrop, sorting order, animation hooks, and sub-view hosting |
| `StellarUIPanel` | Subclass of `UIPanelBase` implementing `IView`; automatically runs `OnBind` / `OnUnbind` and `RegisterCleanup` across open/close/destroy |
| `UIPanelDataBase` | Strongly-typed payload base class unpacked via `TryGetPanelData<T>` |
| `UISubViewBase` | Base class for child tabs/sub-views whose hide and dispose lifecycles follow their host panel |
| `UIKitSettings` | `ScriptableObject` config (default `Resources/UIKitSettings`) holding `UIRootPath`, `PanelPathFormat`, and `AllowSyncLoad` |
| `IUILoadStrategy` | Loading abstraction implemented by `ResourcesUILoadStrategy` and optional `ResKitUILoadStrategy` |
| `UIKitRuntimeSnapshot` | Read-only diagnostic snapshot returned by `UIKit.TakeSnapshot()` / `UIKit.LogSnapshot()` |

#### Panel Configuration Enums (Nested on `UIPanelBase`)

- `UIPanelBase.PanelLayer`: `Bottom = 0`, `Middle = 1`, `Top = 2`, `Popup = 3`, `System = 4`
- `UIPanelBase.PanelCanvasRole`: `Dynamic = 0` (switchable screens), `Static = 1` (persistent HUD)
- `UIPanelBase.PanelLayoutRegion`: `FullScreen = 0` (backgrounds, fades, full-bleed visuals), `SafeArea = 1` (navigation, buttons, interactive content)

### Initialization & Load Strategies

Initialize `UIKit` before opening any panel. Prefer async initialization during startup:

```csharp
using Cysharp.Threading.Tasks;
using StellarFramework.UI;

public static class UIStartup
{
    public static async UniTask InitializeUIAsync()
    {
        // Optional: inject custom settings or load strategy before InitAsync
        // UIKit.Instance.Configure(customSettings);
        // UIKit.Instance.Configure(new ResKitUILoadStrategy(customSettings));

        await UIKit.Instance.InitAsync();
    }
}
```

Load strategy rules:

1. Without `StellarFramework.UIKit.ResKit`, `UIKit` defaults to `ResourcesUILoadStrategy` using `UIKitSettings.UIRootPath` (default `UIPanel/UIRoot`) and `PanelPathFormat` (default `UIPanel/{0}`).
2. With `StellarFramework.UIKit.ResKit` installed, `UIKitResKitInstaller` runs on `RuntimeInitializeLoadType.BeforeSceneLoad` and registers `ResKitUILoadStrategy` via `UIKit.RegisterDefaultLoadStrategyFactory(...)`.
3. Call `UIKit.Instance.Configure(IUILoadStrategy)` or `UIKit.Instance.Configure(UIKitSettings)` before `Init` / `InitAsync`; reconfiguring after initialization starts is rejected.
4. Synchronous APIs (`Init`, `Open`, `Push`, `Preload`, `OpenInstance`) require `SupportSyncLoad == true`. Use `*Async` APIs for Addressables, YooAsset, or any remote/hot-update backend.

### Complete Example: StellarUIPanel + UISubViewBase

For MSV projects, inherit from `StellarUIPanel` rather than raw `UIPanelBase`. It exposes only `IReadOnlyArchitecture`, invokes `OnBind()` inside `OnOpen`, and runs `OnUnbind()` plus every `RegisterCleanup` callback (in reverse order) on `OnClose` and `OnDestroy`.

```csharp
using System.Threading;
using Cysharp.Threading.Tasks;
using StellarFramework;
using StellarFramework.Res;
using StellarFramework.UI;
using UnityEngine;
using UnityEngine.UI;

namespace MyGame.UI
{
    public sealed class InventoryPanelData : UIPanelDataBase
    {
        public int InitialTabIndex;
    }

    public sealed class EquipmentTabSubView : UISubViewBase
    {
        [SerializeField] private Text titleText;

        protected override void OnInit()
        {
            // Called once when attached to the host panel
        }

        protected override void OnShow(UIPanelDataBase data)
        {
            titleText.text = "Equipment";
        }

        protected override void OnHide()
        {
            // Called when hidden or when the host panel closes
        }

        protected override void OnDispose()
        {
            // Called when the host panel is destroyed
        }
    }

    public sealed class InventoryPanel : StellarUIPanel
    {
        [SerializeField] private Button closeButton;
        [SerializeField] private Button equipTabButton;
        [SerializeField] private EquipmentTabSubView equipmentTab;

        private ResScope _iconScope;

        public override IReadOnlyArchitecture Architecture => GameApp.Interface;

        public override void OnInit()
        {
            // Sub-views automatically hide on host close and dispose on host destroy
            RegisterSubView(equipmentTab);
            closeButton.onClick.AddListener(CloseSelf);
            equipTabButton.onClick.AddListener(() => ShowSubView(equipmentTab));
        }

        public override void OnOpen(UIPanelDataBase data)
        {
            // Always call base.OnOpen(data) so OnBind() executes
            base.OnOpen(data);

            if (data != null && TryGetPanelData(data, out InventoryPanelData panelData) &&
                panelData.InitialTabIndex == 0)
            {
                ShowSubView(equipmentTab);
            }
        }

        public override void OnBind()
        {
            // 1. Subscribe to read-only Models or EventKit and register cleanup
            var inventory = this.GetReadOnlyModel<IReadOnlyInventoryModel>();
            IUnRegister unreg = inventory.Gold.RegisterWithInitValue(OnGoldChanged);
            RegisterCleanup(unreg.UnRegister);

            // 2. Track IDisposable resources such as ResScope for automatic disposal
            _iconScope = ResKit.CreateScope(nameof(InventoryPanel));
            RegisterCleanup(_iconScope);
        }

        public override void OnUnbind()
        {
            _iconScope = null;
        }

        public override async UniTask PlayOpenAnimationAsync(CancellationToken cancellationToken)
        {
            CanvasGroup.alpha = 0f;
            float elapsed = 0f;
            while (elapsed < 0.15f)
            {
                cancellationToken.ThrowIfCancellationRequested();
                elapsed += Time.unscaledDeltaTime;
                CanvasGroup.alpha = Mathf.Clamp01(elapsed / 0.15f);
                await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
            }
            CanvasGroup.alpha = 1f;
        }

        private void OnGoldChanged(int gold)
        {
            // Update view labels
        }
    }
}
```

### Common Runtime Operations

#### Open, Refresh, Preload, and Close

```csharp
// Async open with typed payload (concurrent first-time loads share one load task)
InventoryPanel panel = await UIKit.OpenAsync<InventoryPanel>(new InventoryPanelData
{
    InitialTabIndex = 0
});

// Preload into cache without invoking OnOpen
await UIKit.PreloadAsync<InventoryPanel>();

// Query cached panel (returns null if not loaded) and refresh data
InventoryPanel cached = UIKit.GetPanel<InventoryPanel>();
UIKit.RefreshPanel<InventoryPanel>(new InventoryPanelData { InitialTabIndex = 1 });

// Close immediately, or run PlayCloseAnimationAsync before closing
UIKit.Close<InventoryPanel>();
await UIKit.CloseAsync<InventoryPanel>();
```

#### Stack Navigation (`Push` / `Pop` / `PopTo` / `ClearStack`)

```csharp
await UIKit.PushAsync<MainMenuPanel>();
await UIKit.PushAsync<InventoryPanel>();

// Close the top panel and resume obscured lower panels
UIKit.Pop();

// Pop repeatedly until MainMenuPanel is at the top
UIKit.PopTo<MainMenuPanel>();

// Close and clear all panels currently in the stack
UIKit.ClearStack();
```

Stack rules:

- Only panels opened via `Push` / `PushAsync` enter the stack; `Open` / `OpenAsync` panels are not stacked.
- When a panel with `isFullScreen = true` is on the stack, all lower stacked panels have their `CanvasGroup` hidden/disabled and receive `OnPause()`. When the fullscreen panel closes, lower panels become visible again and receive `OnResume()`.
- Closing a stacked panel via `CloseSelf()` or `UIKit.Close<T>()` automatically removes it from the stack via `UIPanelBase.OnPanelClosedGlobal` and re-evaluates visibility.

#### Multi-Instance Panels

Use multi-instance APIs for panels that can coexist simultaneously (dialogs, item tooltips, toasts). Panels opened via `OpenInstance` / `OpenInstanceAsync` have `panel.IsMultiInstance = true`, are destroyed on close, and trigger `UnloadPanelPrefab` once the last instance of that type closes:

```csharp
ConfirmDialog dialog = await UIKit.OpenInstanceAsync<ConfirmDialog>(new ConfirmDialogData
{
    Message = "Discard item?"
});

// Inspect active instances of this type
var activeDialogs = UIKit.GetInstances<ConfirmDialog>();

// Close one instance (inside the panel, CloseSelf() also routes to CloseInstance)
await UIKit.CloseInstanceAsync(dialog);

// Close all instances of a type, or all multi-instance panels
UIKit.CloseAllInstances<ConfirmDialog>();
UIKit.CloseAllInstances();
```

#### Modal Backdrop, SortingOrder & Transition Input Shield

- **Modal backdrop**: Enable `useModalBackdrop` on the panel prefab to spawn a full-screen backdrop behind the panel using `backdropColor`. Enable `closeOnBackdropClick` to auto-close the panel (single-instance or multi-instance) when the backdrop is clicked.
- **Per-panel SortingOrder**: Enable `overrideSortingOrder` so `UIKit` attaches/configures a `Canvas` (`overrideSorting = true`) and `GraphicRaycaster`. Base layer orders use a `1000` stride (`UIKit.GetLayerBaseSortingOrder(layer)`), and each panel advances by `sortingOrderStep` (default `100`), reserving `[AssignedSortingOrder + 1 .. AssignedSortingOrder + sortingOrderStep - 1]` for embedded particles or 3D models. The modal backdrop is placed at `AssignedSortingOrder - 1`.
- **Transition input shield**: During `OpenAsync`, `OpenInstanceAsync`, `CloseAsync`, and `CloseInstanceAsync`, `UIKit` enables a transparent `[UIKit_InputShield]` under the `System` layer to block click-through. Control it via `UIKit.EnableTransitionInputShield` and query it via `UIKit.IsInputBlocked`.

#### Runtime Snapshots & Stress Testing

```csharp
UIKitRuntimeSnapshot snapshot = UIKit.TakeSnapshot();
UIKit.LogSnapshot();

// Development diagnostic helper for cache/lifecycle symmetry checks
await UIKit.StressOpenCloseAsync<InventoryPanel>(iterations: 20);
```

### Lifecycle & Common Pitfalls

1. **Lifecycle order**: First instantiation → `OnInit()` → `OnOpen(data)` (`StellarUIPanel` runs `OnBind()`) → `PlayOpenAnimationAsync` → (`OnPause()` / `OnResume()` on stack occlusion) → (`PlayCloseAnimationAsync` on `CloseAsync`) → `OnClose()` (`StellarUIPanel` runs `OnUnbind()` + cleanup actions, then `HideAllSubViews()` and `OnPanelClosedGlobal`) → if `destroyOnClose == true`, GameObject is destroyed and `OnDestroy()` runs `DisposeSubViews()`.
2. **Omitting `base` calls in overrides**: Skipping `base.OnOpen(data)` in a `StellarUIPanel` prevents `OnBind()` from running; skipping `base.OnClose()` breaks cleanup execution, `OnUnbind()`, sub-view hiding, and stack removal.
3. **Duplicate subscriptions on cached panels**: When `destroyOnClose == false`, `OnInit()` runs only once while `OnOpen` / `OnBind` run on every reopen. Wire one-time button listeners in `OnInit()`, and bind reactive/event subscriptions in `OnBind()` paired with `RegisterCleanup`.
4. **Mixing `Open` and `Push`**: Calling `UIKit.Pop()` closes the top of the stack, which may not be the topmost visual panel if an unstacked panel was opened with `OpenAsync`.
5. **`Root` fallback behavior**: `UIPanelBase.Root` checks the serialized `rootNode` first, then a child named `"root"`, and falls back to `gameObject` itself—do not assume a `"root"` child always exists.
6. **Teardown on logout or scene reset**: Call `UIKit.DestroyAllPanels()` to destroy all cached and multi-instance panels and release load strategy handles; use `UIKit.CloseAllPanels()` when you want cached panels kept alive.
