# StellarToolsHub 使用手册 / StellarToolsHub User Guide

## 中文

`Tools Hub` 是 StellarFramework 在 Unity 编辑器中的统一工具入口，打开方式：

```text
StellarFramework → Tools Hub
```

### 1. 界面结构与 v2.1 特性

- **顶部常驻栏**：实时显示本地 **Stellar MCP** 状态与地址（端口池 `10010`–`10019` 自动递增分配）、一键复制地址、只读/读写模式切换，以及右上角设置抽屉图标。
- **自动更新横幅**：检测到 GitHub Releases 新版本时在顶部提示，支持 UPM 一键升级或“忽略此版本”。
- **底部栏**：内置 `中文 | EN` 一键语言切换，左侧菜单、工具面板与文档中心即时同步。
- **自定义模块排序**：在右侧设置抽屉中支持拖拽/上下移动调整模块显示优先级，结果保存在 `EditorPrefs` 中，下次打开保持原顺序，也可随时恢复默认。

### 2. 左侧分组与常用模块

左侧分组固定顺序如下：

- `Start Here`
- `资源管理`
- `框架核心`
- `热更新`
- `生产力`
- `常用工具`

各分组核心模块说明：

- **`Start Here`**
  - `Quick Start`：欢迎页（欢迎使用 StellarFramework）与 30 分钟上手清单，同时整合了新项目骨架生成向导。可从欢迎页进入 30 分钟上手，并在需要时返回欢迎页。
  - `文档中心`：聚合框架内所有双语教学文档与案例解析，随 ToolsHub 语言自动切换中英文。
  - `AI & MCP 助手`：整合了 AI Skills 一键部署与本地 Stellar MCP 控制面板。本地 MCP 采用零依赖 `Streamable HTTP`（`POST /mcp` + `GET /health`），提供 23 个覆盖 Editor Kit 工具与 Play Mode 运行时 Kit 检查的工具接口。
- **`资源管理`**（按以下默认顺序排列）
  - `资源打包 (AssetBundle)`：初始化 AB、构建默认包与当前平台 Manifest。
  - `Addressables`：仅负责本地 Settings / Group 配置检查与 `Player Content` 构建；正式远端内容热更由 `YooAsset` 链路承担。
  - `ResKit 资源审计`：检查资源引用与加载器配置。
  - `YooAsset 资源构建` 与 `CDN 资源发布`（安装对应工具模块后显示）。
- **`框架核心`**
  - `UIKit 工具`、`SettingsKit 设置中心`、`ConfigKit 配置中心`、`SaveKit 存档检视器`、`AudioKit 音频中心`、`Localization 本地化`、`Localization TMP`（安装 TMP 扩展后）、`UIAdaptationKit` 等。
  - `Localization 本地化` 提供 Prefab 扫描绑定、稳定 BindingId、翻译矩阵与 CSV/JSON 导入导出；`Localization TMP` 复用同一套规则自动绑定 `LocalizedTMPTextView`。
  - `UIAdaptationKit` 提供独立 UIRoot 创建、16:9 / 20:9 / 4:3 / 19.5:9 预览、Safe Area / Cutout 模拟与锚点风险检查。
- **`热更新`**
  - `HybridCLR DLL 导出`：编译热更 DLL、导出补充元数据 AOT DLL 与生成 Manifest。
  - `HotUpdate Publisher`：串联代码导出、YooAsset 内容构建、基线校验与发布。

### 3. 自定义扩展 ToolsHub 模块

业务项目可以零侵入地把自定义编辑器工具挂进 ToolsHub：继承 `ToolModule` 并标记 `[StellarTool]` 特性即可被自动发现。

```csharp
using StellarFramework.Editor;
using UnityEngine.UIElements;

[StellarTool("关卡校验器", "常用工具", 50)]
public sealed class LevelValidatorModule : ToolModule
{
    public override string Icon => "d_SceneAsset Icon";
    public override string Description => L("检查当前关卡配置。", "Validate active level assets.");

    public override VisualElement CreateView()
    {
        var root = new VisualElement();
        root.Add(new Label(L("在这里构建 UI Toolkit 界面。", "Build your UI Toolkit view here.")));
        return root;
    }
}
```

### 4. 相关文档

- [快速开始](../00-Overview/快速开始.md)
- [YooAsset 资源构建指南](ResKit/YooAssetResourceBuildGuide.md)
- [CDN 资源发布指南](ResKit/ResourcePublisherGuide.md)
- [按需导出 Kit 与预设](Packaging/KitExportGuide.md)

---

## English

`Tools Hub` is the unified Unity Editor hub for StellarFramework:

```text
StellarFramework → Tools Hub
```

### 1. Layout & v2.1 Features

- **Persistent Top Bar**: Live status and endpoint URL for the built-in **Stellar MCP** server (auto-assigned port pool `10010`–`10019`), one-click URL copy, Read-Only / Read-Write toggle, and Settings Drawer trigger.
- **Update Banner**: Checks GitHub Releases for newer versions with one-click UPM update or ignore-version actions.
- **Footer**: `中文 | EN` language switcher that immediately updates the sidebar, modules, and Documentation Center.
- **Custom Module Ordering**: Reorder sidebar modules from the Settings Drawer; preferences persist in `EditorPrefs` and can be reset anytime.

### 2. Sidebar Groups & Key Modules

Default sidebar groups appear in this fixed order:

- `Start Here`
- `Asset Management` (`资源管理`)
- `Framework Core` (`框架核心`)
- `Hot Update` (`热更新`)
- `Productivity` (`生产力`)
- `Utilities` (`常用工具`)

Highlights:

- **`Start Here`**:
  - `Quick Start`: Welcome portal, 30-minute onboarding checklist, and the integrated New Project Setup scaffold.
  - `Documentation`: Bilingual viewer for all framework guides and case studies, synced to the active ToolsHub language.
  - `AI & MCP Assistant`: Combined AI Skills deployer and local Stellar MCP control panel. The local server uses zero-dependency Streamable HTTP (`POST /mcp`, `GET /health`) exposing 23 Editor Kit and Play Mode runtime inspection tools.
- **`Asset Management`**:
  - `AssetBundle Builder`, `Addressables` (local Settings/Group validation and `Player Content` builds only; remote content updates use `YooAsset`), `ResKit Audit`, plus optional `YooAsset Build` and `Resource Publisher`.
- **`Framework Core`**:
  - Dedicated Editor panels for `UIKit`, `SettingsKit`, `ConfigKit`, `SaveKit`, `AudioKit`, `Localization` (`Localization TMP` when TMP extension is installed), and `UIAdaptationKit` (Safe Area / Cutout / breakpoint preview and anchor checks).
- **`Hot Update`**:
  - `HybridCLR DLL Exporter` and `HotUpdate Publisher`.

### 3. Adding Your Own ToolsHub Module

Subclass `ToolModule` and decorate it with `[StellarTool]`—ToolsHub discovers it automatically:

```csharp
using StellarFramework.Editor;
using UnityEngine.UIElements;

[StellarTool("Level Validator", "常用工具", 50)]
public sealed class LevelValidatorModule : ToolModule
{
    public override string Icon => "d_SceneAsset Icon";
    public override string Description => L("检查当前关卡配置。", "Validate active level assets.");

    public override VisualElement CreateView()
    {
        var root = new VisualElement();
        root.Add(new Label(L("在这里构建 UI Toolkit 界面。", "Build your UI Toolkit view here.")));
        return root;
    }
}
```

### 4. Related Guides

- [Quick Start](../00-Overview/快速开始.md)
- [YooAsset Build Guide](ResKit/YooAssetResourceBuildGuide.md)
- [Resource Publisher Guide](ResKit/ResourcePublisherGuide.md)
- [Kit Export & Presets Guide](Packaging/KitExportGuide.md)
