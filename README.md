# StellarFramework

StellarFramework 是面向 Unity 项目的商业化模块化 C# 框架。此仓库既支持 **UPM 一行安装**，也包含可运行的 **Tank Arena 案例工程**、**3 套按场景一键导出预设**，以及 **原生内置 AI Skills（`.agents/skills/` + `AGENTS.md`）**。

发布版本：**2.0.0**

Dev 源码提交：[b12180e9b1d02a012049a75ca68d22b3eb17fca6](https://github.com/StarrDream/StellarFramework.Dev/commit/b12180e9b1d02a012049a75ca68d22b3eb17fca6)

## 快速接入（两种方式）

### 1. UPM 一行安装（推荐）

在你的 Unity 工程打开 `Window → Package Manager → + → Add package from git URL...`：

```text
https://github.com/StarrDream/StellarFramework.git?path=/Assets/StellarFramework#v2.0.0
```

> **零报错开箱说明**：由于 Unity UPM 规范不允许在 `package.json` 中直接写 Git URL 依赖，首次导入空工程时，`UpmDependencyBootstrap` 会自动拉取核心异步依赖 `UniTask`；而 `YooAsset`、`HybridCLR`、`Addressables` 等可选热更插件均已通过 `versionDefines + defineConstraints` 隔离（未安装时 **0 编译报错**），需要时打开 `StellarFramework → Tools Hub → Kit 安装状态` 一键安装即可自动激活。

### 2. 打开案例工程并按预设导出 `.unitypackage`

在 Unity Hub 中添加并打开本仓库：

1. 运行案例场景 `Assets/StellarFramework/Samples/TankArena/Scene/FrameworkDemo.unity`（详见 [Tank Arena 案例说明](Assets/StellarFramework/Samples/TankArena/CaseStudy.md)）。
2. 打开 `StellarFramework → Tools Hub`，可在 `Start Here → 新项目向导 (New Game Setup)` 一键生成标准 MSV + `StellarBootstrapBase` + `StellarUIPanel` 起步骨架。
3. 打开 `StellarFramework → Export`，一键选择 3 套场景预设或按需勾选单个 Kit 导出 `.unitypackage`：
   - **Starter (`preset.starter`)**：独立游戏 / 快速原型最小闭环
   - **Standard Game (`preset.standard-game`)**：商业单机 / 常规中大型项目全套核心能力
   - **Online & HotUpdate (`preset.online-hotupdate`)**：网游 / 商业热更完整套件（含 YooAsset + HybridCLR）

## 内置 AI Skills（让 AI 精准使用 StellarFramework）

本仓库根目录自带 `AGENTS.md`、6 个按领域拆分的原生 AI Skill 与 11 个零依赖 Python 3 自动化控制/审计脚本（位于 `.agents/skills/`），适配 **Antigravity / Codex / Cursor 等主流 AI 编程助手**：

| Skill | 职责范围与内置 `.py` 控制脚本 |
| --- | --- |
| `stellarframework-core` | MSV 只读边界、`StellarBootstrapBase` 启动黄金路径、3 套 Preset 选型（含 `inspect_project.py` / `scaffold_module.py` / `audit_framework_usage.py`） |
| `stellarframework-ui` | `UIKit 2.0`（`StellarUIPanel` / `UISubViewBase` / 多实例 / 模态）、UGUI 商业排版铁律、`UIAdaptationKit`、`LocalizationKit`（含 `uikit_helper.py` / `ui_adaptation_localization_helper.py`） |
| `stellarframework-resources-hotupdate` | `ResKit 2.0`（`ResScope` / `RegisterLoader`）、YooAsset 内容热更、HybridCLR 代码热更（含 `reskit_helper.py`） |
| `stellarframework-gameplay-services` | `HttpKit 2.0`、`AudioKit 2.0`、`PoolKit 2.0`、`SaveKit`、`SettingsKit`、`ConfigKit`、`LogKit`、`EventKit`、`ActionKit`、`FSMKit`、`TimeKit`、`BindableKit`、`SingletonKit`（含 `httpkit_helper.py` / `data_kits_helper.py` / `runtime_kits_helper.py`） |
| `stellarframework-integration-and-security` | 18 个 Kit 跨模块联动矩阵、多账号登出/切号 5 步有序清理与商业安全审计（含 `security_and_integration_audit.py`） |
| `stellarframework-setup-and-diagnostics` | UPM / Preset 导入、ToolsHub 新项目向导、依赖排查、UnitySkills / MCP 联动控制（含 `unity_control.py`） |

将 `.agents/skills/` 与 `AGENTS.md` 纳入你的目标工程（或在本仓库内直接对话），AI 即可自动遵循当前版本真实 API，避免拼凑过时或不存在的接口。

## 环境要求

- Unity Editor 2022.3.62f3c1（或兼容的 Unity 2022.3 LTS 版本）
- 首次打开需访问 Unity Package Manager，以解析 `Packages/manifest.json`
- 运行案例或导出 Kit 需要 Unity Editor；阅读文档不需要安装 Unity

## 架构介绍

`StellarFramework.cs` 定义 MSV 基础架构，配合 `StellarBootstrapBase` 形成清晰的单向数据流与 5 阶段有序启动：

~~~mermaid
flowchart LR
    Startup["StellarBootstrapBase<br/>5 阶段有序引导"] -->|"Init / Dispose"| Architecture["Architecture<T><br/>注册、查询、生命周期"]
    Architecture -->|"注册 / 初始化"| Model["Model<br/>应用状态与只读契约"]
    Architecture -->|"注册 / 初始化"| Service["Service<br/>应用操作与业务流程"]
    View["View<br/>StellarView / StellarUIPanel"] -->|"交互：调用"| Service
    Service -->|"读取 / 更新"| Model
    View -->|"只读查询"| Model
~~~

源码位于 `Assets/StellarFramework/Runtime/Core/Architecture/StellarFramework.cs` 与 `StellarBootstrapBase.cs`。阅读 [快速开始](Assets/StellarFramework/FrameworkDoc/00-Overview/快速开始.md) 或 [MSV 架构说明](https://github.com/StarrDream/StellarFramework.Dev/blob/b12180e9b1d02a012049a75ca68d22b3eb17fca6/Assets/StellarFramework/FrameworkDoc/01-Architecture/Architecture/Architecture-MSV-架构说明文档-Guide.md)。

## Kit 介绍

| Kit | 简介 | 文档 |
| --- | --- | --- |
| LogKit | 分级频道日志、滚动文件落盘（`RollingFileLogSink`）与运行时诊断 | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/LogKit/LogKit-PerformanceKit-说明文档-Guide.md) |
| EventKit | 强类型事件发布与订阅（`GlobalTypeEvent`） | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/EventKit/EventKit-事件系统-说明文档-Guide.md) |
| BindableKit | 可观察属性/列表/字典及其只读契约（`IReadOnlyBindable*`） | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/BindableKit/BindableKit-数据绑定-说明文档-Guide.md) |
| ActionKit | 零 GC 轻量协程/动作链编排（`UniActionChain`） | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/ActionKit/ActionKit-动作系统-说明文档-Guide.md) |
| FSMKit | 状态转换与状态机生命周期 | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/FSMKit/FSMKit-状态机-说明文档-Guide.md) |
| TimeKit | 统一时间和计时控制 | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/TimeKit/TimeKit-时间系统-说明文档-Guide.md) |
| PoolKit | 泛型对象池（含预热/上限）与 `GameObjectPool` 预制体两行复用 | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/PoolKit/PoolKit-对象池-说明文档-Guide.md) |
| SingletonKit | 注册单例对象及生命周期管理 | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/SingletonKit/SingletonKit-单例系统-说明文档-Guide.md) |
| ConfigKit | 强类型配置表（`ConfigTable<TKey, TRow>`）、JSON 加载器与热重载 | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/ConfigKit/ConfigKit-配置系统-说明文档-Guide.md) |
| SaveKit | 存档读写、版本迁移、`SaveKit.RegisterSimple` 快速接入 | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/SaveKit/SaveKit-存档系统-说明文档-Guide.md) |
| SettingsKit | 玩家设置、`SettingsKit.QuickStart` 一行初始化与存储适配 | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/SettingsKit/SettingsKit-设置系统-说明文档-Guide.md) |
| ResKit | 统一资源加载与 `ResScope` 生命周期管理，统一 `RegisterLoader` 扩展 | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/Reskit/ResKit-统一资源-说明文档-Guide.md) |
| Resources / AssetBundle / Addressables (AA) | 可选加载后端，可单独导出或组合 | [后端说明](Assets/StellarFramework/FrameworkDoc/02-Kits/Reskit/ResKit-统一资源-说明文档-Guide.md) |
| YooAsset | ResKit 资源后端；内容更新 Provider 管理版本、下载和缓存 | [资源说明](Assets/StellarFramework/FrameworkDoc/02-Kits/Reskit/ResKit-统一资源-说明文档-Guide.md) |
| HybridCLR | ResKit 可选代码更新 Provider（`ResKit.CodeUpdate.HybridCLR`） | [使用说明](Assets/StellarFramework/FrameworkDoc/02-Kits/Reskit/CodeUpdate/HybridCLR/ResKit-CodeUpdate-HybridCLR-说明文档-Guide.md) |
| UIKit | 商业级面板生命周期、`StellarUIPanel`、多实例、子视图、模态与防穿透 | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/UIKit/UIKit-界面系统-说明文档-Guide.md) |
| UIAdaptationKit | 安全区、挖孔避让和屏幕断点布局适配 | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/UIAdaptationKit/UIAdaptationKit-说明文档-Guide.md) |
| LocalizationKit | 语言切换与 UGUI/TMP 本地化扫描绑定 | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/LocalizationKit/LocalizationKit-Guide.md) |
| AudioKit | `AudioHandle` 句柄控制、3D/冷却/并发上限、无 Mixer 快速接入 | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/AudioKit/AudioKit-音频系统-说明文档-Guide.md) |
| HttpKit | `BaseUrl`、拦截器、重试、断点续传下载与账号会话防串号隔离 | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/HttpKit/HttpKit-网络请求-说明文档-Guide.md) |

## 发布链接

- [StellarFramework.Extensions 拓展仓](https://github.com/StarrDream/StellarFramework.Extensions)：Algorithms、World、Flow 扩展 Kit。
- [StellarFramework.Dev 开发仓](https://github.com/StarrDream/StellarFramework.Dev)：框架源码、工具和发布工程。

## 友情链接

- [QFramework 开源框架](https://github.com/liangxiegame/QFramework)
