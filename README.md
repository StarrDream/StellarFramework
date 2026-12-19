<p align="center">
  <img src=".github/assets/stellarframework-banner.jpg" alt="StellarFramework" width="100%" />
</p>

<p align="center">
  <a href="https://github.com/StarrDream/StellarFramework/releases"><img src="https://img.shields.io/badge/release-v2.1.1-38BDF8?style=flat-square" alt="Release" /></a>
  <a href="https://unity.com/"><img src="https://img.shields.io/badge/Unity-2022.3%20LTS%2B-111827?style=flat-square&logo=unity" alt="Unity 2022.3 LTS+" /></a>
  <a href="#安装"><img src="https://img.shields.io/badge/UPM-Git%20URL%20Ready-6366F1?style=flat-square" alt="UPM Ready" /></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-10B981?style=flat-square" alt="MIT License" /></a>
  <a href="https://github.com/StarrDream/StellarFramework/stargazers"><img src="https://img.shields.io/github/stars/StarrDream/StellarFramework?style=flat-square&color=F59E0B" alt="GitHub Stars" /></a>
</p>

<p align="center">
  <strong>简体中文</strong> · <a href="README_EN.md">English</a>
  &nbsp;&nbsp;|&nbsp;&nbsp;
  <a href="#安装">安装</a> · <a href="#快速预览">架构预览</a> · <a href="#包含模块">模块列表</a> · <a href="#toolshub-与-stellar-mcp">ToolsHub &amp; MCP</a> · <a href="CHANGELOG.md">更新日志</a> · <a href="Assets/StellarFramework/FrameworkDoc/README.md">文档索引</a>
</p>

---

基于 **Unity 2022.3 LTS+** 的模块化 C# 游戏框架。内置 **MSV 单向分层架构**、独立 `.asmdef` 拆分的常用基础 Kit（UI、资源、热更、网络、存档、配置、音频、对象池、本地化、屏幕适配）与 **ToolsHub 编辑器工作台（含专属 MCP 服务与框架内自动更新）**，各模块均可按需启用或替换底层后端。

## 核心特点

- **一行 UPM 开箱即用**：自动补齐核心依赖 `UniTask`，可选扩展（`YooAsset` / `HybridCLR` / `Addressables` / `TMP`）通过 `versionDefines + defineConstraints` 默认门控零报错；内置 UPM 原生 `Tank Arena` 示例，随时一键导入或删除。
- **严格的 MSV 只读边界**：`View` / `StellarUIPanel` 只能通过只读契约读取和订阅 `Model`，所有状态修改收口到 `Service`；支持原生 C# 属性与事件，`BindableKit` 完全按需可选。
- **模块化、接口解耦**：每个 Kit 独立 `.asmdef`，资源后端（Resources / AssetBundle / Addressables / YooAsset）、配置数据源、存档存储与音频加载均可平滑替换。
- **覆盖实战细节**：自带安全区 / 挖孔 / 圆角屏适配（含 Android 12+ 探测）、多账号 HTTP 会话隔离与 401 刷新防串号、配置表原子热重载、存档校验与备份恢复、WebGL 兼容与关闭 Domain Reload 静态重置。
- **现代 ToolsHub、专属 MCP 与自动更新**：支持中/英文一键切换、内置框架专属本地 MCP 服务（Streamable HTTP，一键复制接入配置）、内置 GitHub Releases 自动检查更新 / UPM 一键升级 / 忽略指定版本，以及可选 AI Skills 生态。

## 安装

### 通过 Unity Package Manager（推荐）

打开 `Window → Package Manager → + → Add package from git URL...`，输入：

```text
https://github.com/StarrDream/StellarFramework.git?path=/Assets/StellarFramework#v2.1.1
```

- 首次导入若工程未安装 `UniTask`，编辑器会自动拉取该核心依赖。
- `YooAsset`、`HybridCLR`、`Addressables` 等可选扩展默认处于未激活状态（零编译报错）；需要时在 `StellarFramework → Tools Hub → Kit 安装状态` 一键安装即可自动激活对应适配器。
- 通过 UPM 引入后，可在 `StellarFramework → Tools Hub` 中**自动检查新版本**、**一键升级**或**忽略当前版本**。

### 导入 / 移除示例工程（Tank Arena）

1. 在 `Package Manager` 中选中 **StellarFramework**，切到 **Samples** 页签，点击 **`Tank Arena (Framework Demo)` → `Import`**。
2. 打开 `Assets/Samples/StellarFramework/2.1.1/Tank Arena (Framework Demo)/Scene/FrameworkDemo.unity` 运行。
3. 不再需要时，直接删除 `Assets/Samples/StellarFramework/` 目录即可干净移除。

<details>
<summary><strong>需要源码导入？查看 .unitypackage 预设导出说明</strong></summary>

克隆本仓库后在 Unity 中打开 `StellarFramework → Export`，可自由勾选单个 Kit，或使用内置预设导出：

- **Starter**（`preset.starter`）：MSV、UIKit、ResKit (Resources)、AudioKit、PoolKit、SaveKit、EventKit、BindableKit、LogKit
- **Standard Game**（`preset.standard-game`）：在 Starter 基础上增加 UIAdaptationKit、LocalizationKit、ConfigKit、SettingsKit、FSMKit、TimeKit、ActionKit
- **Online & HotUpdate**（`preset.online-hotupdate`）：在 Standard Game 基础上增加 HttpKit、YooAsset、HybridCLR 及热更发布工具

</details>

## 快速预览

框架采用 **MSV（Model / Service / View）** 单向数据流：View 只能通过只读接口读取 Model，写操作统一交给 Service。Model 可直接使用原生 C# 属性/集合/事件（不强制依赖 `BindableKit`）。

```mermaid
flowchart LR
    Boot["StellarBootstrapBase<br/>5 阶段启动与清理"] --> Arch["Architecture&lt;T&gt;<br/>模块容器"]
    Arch --> Model["Model<br/>应用状态 (IReadOnlyModel)"]
    Arch --> Service["Service<br/>业务校验与状态修改"]
    View["View / StellarUIPanel"] -->|"调用业务方法"| Service
    Service -->|"读写更新"| Model
    Model -.->|"只读契约 / 订阅"| View
```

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

// 3. View / UIPanel 只读订阅（关闭时通过 RegisterCleanup 自动注销）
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

新建项目可直接在菜单打开 `StellarFramework → Tools Hub → 新项目向导` 生成启动脚本与示例，完整说明见 [快速开始](Assets/StellarFramework/FrameworkDoc/00-Overview/快速开始.md) 和 [文档索引](Assets/StellarFramework/FrameworkDoc/README.md)。

## 包含模块

| 分类 | 模块 | 说明 | 文档 |
| --- | --- | --- | --- |
| **核心** | `Architecture` / `StellarBootstrapBase` | MSV 容器与分阶段启动引导 | [文档](Assets/StellarFramework/FrameworkDoc/00-Overview/快速开始.md) |
| **界面** | `UIKit` | 面板堆栈、子视图、多实例、模态遮罩、层级步长与绑定代码生成 | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/UIKit/UIKit-界面系统-说明文档-Guide.md) |
| | `UIAdaptationKit` | SafeArea、挖孔避让、圆角屏边缘内缩（含 Android 12+ 探测）与断点布局 | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/UIAdaptationKit/UIAdaptationKit-说明文档-Guide.md) |
| | `LocalizationKit` | 多语言文本（UGUI / TMP）、多语言图片（离线表 / ResKit 异步加载） | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/LocalizationKit/LocalizationKit-Guide.md) |
| **资源与热更** | `ResKit` | 基于 `ResScope` 的资源生命周期管理，支持 Resources / AB / AA / YooAsset | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/Reskit/ResKit-统一资源-说明文档-Guide.md) |
| | `YooAsset` / `HybridCLR` | 可选资源内容更新与代码热更新 Provider（含 SHA256 校验与打包/CDN 发布工具） | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/Reskit/CodeUpdate/HybridCLR/ResKit-CodeUpdate-HybridCLR-说明文档-Guide.md) |
| **网络与数据** | `HttpKit` | BaseUrl、拦截器、指数退避重试、断点下载、多账号会话隔离与 401 刷新防串号 | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/HttpKit/HttpKit-网络请求-说明文档-Guide.md) |
| | `ConfigKit` | 强类型主键表、JSON 加载、原子热重载与 `ResKitConfigTextSource` 适配器 | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/ConfigKit/ConfigKit-配置系统-说明文档-Guide.md) |
| | `SaveKit` | 校验和、原子写入、备份恢复、版本迁移与 `PlayerPrefsSaveStorage`（适配 WebGL） | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/SaveKit/SaveKit-存档系统-说明文档-Guide.md) |
| | `SettingsKit` | 设置项管理、存储适配及音频/语言联动 | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/SettingsKit/SettingsKit-设置系统-说明文档-Guide.md) |
| **运行支撑** | `AudioKit` | 句柄控制、3D 音效、冷却与并发上限 | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/AudioKit/AudioKit-音频系统-说明文档-Guide.md) |
| | `PoolKit` | 泛型对象池与预制体对象池（`Spawn` / `Despawn`） | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/PoolKit/PoolKit-对象池-说明文档-Guide.md) |
| | `LogKit` | 分级频道日志与滚动文件输出（`RollingFileLogSink`） | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/LogKit/LogKit-PerformanceKit-说明文档-Guide.md) |
| | `EventKit` / `BindableKit` / `ActionKit` / `FSMKit` / `TimeKit` / `SingletonKit` | 强类型事件、可选数据绑定、动作链、状态机、计时器、单例管理 | [文档索引](Assets/StellarFramework/FrameworkDoc/README.md) |

## ToolsHub 与 Stellar MCP

打开 `StellarFramework → Tools Hub`（快捷键 `Ctrl+Shift+T`）：

- **现代化工作台与自定义排序**：支持 Unity 亮/暗主题自适应、底栏/设置抽屉一键切换 **简体中文 / English**；侧边栏内置常用优先级排序，并支持点击「排序」自定义分组与模块顺序且本地持久记忆。
- **StellarFramework 专属 MCP 服务**：零外部依赖的本地 Streamable HTTP MCP 服务（默认从 `10010` 起递增探测至 `10019`，含 `/health` 健康检查）。已与 AI Skills 合并为 **`AI & MCP 助手`** 统一页面，支持一键启停、复制地址与客户端配置（Antigravity / Cursor / Claude Code / Codex）、只读安全模式（`RO / RW`），并覆盖 **Editor Kit（脚手架、UIKitCodeGen、Singleton/AssetsMap 生成、UPM 安装、MSV 审计）** 与 **Play Mode Runtime Kit（UIKit / AudioKit / TimeKit / SaveKit / SettingsKit 实时快照与调试）** 共 23 项工具。
- **自动检查与一键更新**：自动对比 GitHub Releases 最新版本；检测到更新后可在顶栏直接 **一键通过 UPM 更新**、**查看 Release** 或 **忽略此版本**（并在设置抽屉随时手动检查或重置忽略记录）。
- **可选 AI Skills 生态**：随包附带 `AGENTS.md`、6 份领域 Skill 与 11 个 Python 3 静态检查/脚手架脚本，可在 `Tools Hub → AI Skills 助手` 一键同步至工程根目录 `.agents/skills/`。

## 环境要求

- Unity 2022.3 LTS 及以上（在 `2022.3.62f3c1` 上验证）
- 目标平台支持 Windows / macOS / Linux / Android / iOS / WebGL / OpenHarmony

## 相关链接与社区

- [更新日志 (CHANGELOG)](CHANGELOG.md) · [贡献指南 (CONTRIBUTING)](CONTRIBUTING.md) · [安全策略 (SECURITY)](SECURITY.md)
- [StellarFramework.Dev](https://github.com/StarrDream/StellarFramework.Dev)：开发源码仓与完整测试套件（当前发布提交：[38e44a5a78182d0fa2ded5a720170a367a69023c](https://github.com/StarrDream/StellarFramework.Dev/commit/38e44a5a78182d0fa2ded5a720170a367a69023c)）
- 致谢与参考：[QFramework](https://github.com/liangxiegame/QFramework)

## License

[MIT License](LICENSE)
