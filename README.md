# StellarFramework

[![Release](https://img.shields.io/badge/release-v2.0.0-blue.svg)](https://github.com/StarrDream/StellarFramework/releases)
[![Unity](https://img.shields.io/badge/Unity-2022.3%20LTS%2B-black.svg)](https://unity.com/)
[![License](https://img.shields.io/badge/license-MIT-green.svg)](LICENSE)

[English](README_EN.md)

基于 Unity 2022.3+ 的模块化 C# 游戏框架。包含 MSV 分层架构、常用基础 Kit（UI、资源、网络、存档、配置、音频、对象池、本地化、屏幕适配等）与编辑器工具集，各模块均通过 `.asmdef` 独立拆分，可按需使用或替换底层实现。

## 特点

- **开箱即用**：支持 UPM 一行引入与自动补齐核心依赖，可选热更/扩展插件默认门控不报错，内置新项目向导和可按需导入/移除的 `Tank Arena` 示例。
- **边界清晰**：MSV 单向数据流，View 只能通过只读接口读取和订阅 Model，状态修改收口到 Service，减少模块间相互耦合。
- **模块化、可替换**：每个 Kit 独立 `.asmdef`，资源后端（Resources / AB / AA / YooAsset）、配置数据源、存档存储与音频加载均基于接口解耦。
- **覆盖常见实战细节**：自带安全区/挖孔/圆角屏适配、多账号 HTTP 会话隔离、配置表原子热重载、存档校验与备份恢复、支持关闭 Domain Reload，跨桌面端/移动端/WebGL 通用。
- **编辑器与 AI 辅助**：ToolsHub 集成文档中心、依赖状态管理、常用开发快捷工具，并随包附带可选的 AI Skills 与检查脚本。

## 安装

### 通过 Unity Package Manager（推荐）

打开 `Window → Package Manager → + → Add package from git URL...`，输入：

```text
https://github.com/StarrDream/StellarFramework.git?path=/Assets/StellarFramework#v2.0.0
```

- 首次导入时，若工程未安装 `UniTask`，编辑器会自动拉取该核心依赖。
- `YooAsset`、`HybridCLR`、`Addressables` 等可选扩展默认处于未激活状态（不会产生编译报错）；需要时可在 `StellarFramework → Tools Hub → Kit 安装状态` 中按需安装，装完后对应适配器自动生效。

### 导入 / 移除示例工程（Tank Arena）

1. 在 `Package Manager` 中选中 **StellarFramework**，切到 **Samples** 页签，点击 **`Tank Arena (Framework Demo)` → `Import`**。
2. 打开 `Assets/Samples/StellarFramework/2.0.0/Tank Arena (Framework Demo)/Scene/FrameworkDemo.unity` 运行。
3. 不再需要时，直接删除 `Assets/Samples/StellarFramework/` 目录即可。

### 导出 `.unitypackage`

如果需要以源码形式放进 `Assets/`，可克隆本仓库，在 Unity 中打开 `StellarFramework → Export` 勾选需要的 Kit，或使用内置预设导出：

- **Starter**（`preset.starter`）：MSV、UIKit、ResKit(Resources)、AudioKit、PoolKit、SaveKit、EventKit、BindableKit、LogKit
- **Standard Game**（`preset.standard-game`）：在 Starter 基础上增加 UIAdaptationKit、LocalizationKit、ConfigKit、SettingsKit、FSMKit、TimeKit、ActionKit
- **Online & HotUpdate**（`preset.online-hotupdate`）：在 Standard Game 基础上增加 HttpKit、YooAsset、HybridCLR 及热更发布工具

## 快速预览

框架采用 **MSV（Model / Service / View）** 单向数据流：View 只能通过只读接口读取 Model，写操作统一交给 Service。Model 可以直接使用原生 C# 属性/集合/事件定义（不强制使用 `BindableKit`，需要响应式订阅时再按需选用 `BindableKit` 即可）。

```csharp
// 1. 定义只读契约与 Model（原生 C# 写法，不强制依赖 BindableKit）
public interface IReadOnlyPlayerModel : IReadOnlyModel
{
    int Gold { get; }
    event Action<int> GoldChanged;
}

public sealed class PlayerModel : AbstractModel, IReadOnlyPlayerModel
{
    public int Gold { get; private set; } = 100;
    public event Action<int> GoldChanged;

    protected override void OnInit() { }

    public void SetGold(int value)
    {
        Gold = value;
        GoldChanged?.Invoke(Gold);
    }
}

// 2. Service 负责业务校验与状态修改
public sealed class ShopService : AbstractService
{
    protected override void OnInit() { }

    public bool TrySpend(int cost)
    {
        var model = GetModel<PlayerModel>();
        if (model.Gold < cost) return false;
        model.SetGold(model.Gold - cost);
        return true;
    }
}

// 3. View / UIPanel 只读订阅（关闭时自动注销；若使用 BindableKit 也可直接 RegisterCleanup）
public sealed class ShopPanel : StellarUIPanel
{
    public override IReadOnlyArchitecture Architecture => GameApp.Interface;

    public override void OnBind()
    {
        var player = this.GetReadOnlyModel<IReadOnlyPlayerModel>();
        void OnGoldChanged(int v) => goldText.text = v.ToString();

        OnGoldChanged(player.Gold);
        player.GoldChanged += OnGoldChanged;
        RegisterCleanup(() => player.GoldChanged -= OnGoldChanged);
    }
}
```

新建项目可直接在 Unity 顶部菜单打开 `StellarFramework → Tools Hub → 新项目向导` 生成启动脚本与示例场景，完整说明见 [快速开始](Assets/StellarFramework/FrameworkDoc/00-Overview/快速开始.md) 和 [文档索引](Assets/StellarFramework/FrameworkDoc/README.md)。

## 包含模块

| 分类 | 模块 | 说明 | 文档 |
| --- | --- | --- | --- |
| **核心** | `Architecture` / `StellarBootstrapBase` | MSV 容器与分阶段启动引导 | [文档](Assets/StellarFramework/FrameworkDoc/00-Overview/快速开始.md) |
| **界面** | `UIKit` | 面板堆栈、子视图、多实例、模态遮罩、层级管理与代码绑定生成 | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/UIKit/UIKit-界面系统-说明文档-Guide.md) |
| | `UIAdaptationKit` | SafeArea、挖孔避让、圆角屏边缘内缩（含 Android 12+ 探测）与断点布局 | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/UIAdaptationKit/UIAdaptationKit-说明文档-Guide.md) |
| | `LocalizationKit` | 多语言文本（UGUI / TMP）、多语言图片（离线表 / ResKit 异步加载） | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/LocalizationKit/LocalizationKit-Guide.md) |
| **资源与热更** | `ResKit` | 基于 `ResScope` 的资源生命周期管理，支持 Resources / AB / AA / YooAsset | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/Reskit/ResKit-统一资源-说明文档-Guide.md) |
| | `YooAsset` / `HybridCLR` | 可选资源内容更新与代码热更新 Provider（含 SHA256 校验与打包工具） | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/Reskit/CodeUpdate/HybridCLR/ResKit-CodeUpdate-HybridCLR-说明文档-Guide.md) |
| **网络与数据** | `HttpKit` | BaseUrl、拦截器、重试、断点下载、账号会话隔离与 401 刷新防串号 | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/HttpKit/HttpKit-网络请求-说明文档-Guide.md) |
| | `ConfigKit` | 强类型主键表、JSON 加载、原子热重载与 `ResKitConfigTextSource` 适配器 | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/ConfigKit/ConfigKit-配置系统-说明文档-Guide.md) |
| | `SaveKit` | 校验和、原子写入、备份恢复、版本迁移与 `PlayerPrefsSaveStorage`（适配 WebGL） | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/SaveKit/SaveKit-存档系统-说明文档-Guide.md) |
| | `SettingsKit` | 设置项管理、存储适配及音频/语言联动 | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/SettingsKit/SettingsKit-设置系统-说明文档-Guide.md) |
| **运行支撑** | `AudioKit` | 句柄控制、3D 音效、冷却与并发上限 | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/AudioKit/AudioKit-音频系统-说明文档-Guide.md) |
| | `PoolKit` | 泛型对象池与预制体对象池（`Spawn` / `Despawn`） | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/PoolKit/PoolKit-对象池-说明文档-Guide.md) |
| | `LogKit` | 分级频道日志与滚动文件输出（`RollingFileLogSink`） | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/LogKit/LogKit-PerformanceKit-说明文档-Guide.md) |
| | `EventKit` / `BindableKit` / `ActionKit` / `FSMKit` / `TimeKit` / `SingletonKit` | 强类型事件、数据绑定、动作链、状态机、计时器、单例管理 | [文档索引](Assets/StellarFramework/FrameworkDoc/README.md) |

## AI 编程助手支持（可选）

框架随包附带 `AGENTS.md`、6 份按领域整理的 Skill 规范与 11 个 Python 3 辅助脚本（用于工程检测、模块脚手架、UGUI Prefab 排版重叠检查与安全静态扫描）。

如使用 Antigravity、Codex、Cursor 等工具，可在 `StellarFramework → Tools Hub → AI Skills 助手` 点击部署，将文件同步至工程根目录 `.agents/skills/`。

## 环境要求

- Unity 2022.3 LTS 及以上（在 `2022.3.62f3c1` 上验证）
- 目标平台支持 Windows / macOS / Linux / Android / iOS / WebGL / OpenHarmony

## 相关仓库

- [StellarFramework.Dev](https://github.com/StarrDream/StellarFramework.Dev)：开发源码仓与完整测试套件（当前发布提交：[d643cbc2c298b7375434337518dea503df593f51](https://github.com/StarrDream/StellarFramework.Dev/commit/d643cbc2c298b7375434337518dea503df593f51)）
- [StellarFramework.Extensions](https://github.com/StarrDream/StellarFramework.Extensions)：Algorithms、World、Flow 扩展模块
- 致谢与参考：[QFramework](https://github.com/liangxiegame/QFramework)

## License

[MIT License](LICENSE)
