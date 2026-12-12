# StellarFramework

<p align="center">
  <strong>面向 Unity 商业化项目的模块化 C# 架构与全链路 Kit 框架</strong><br/>
  无痛上手 · 零报错 UPM 一行安装 · 原生 AI Skills 协同 · 全平台可用 · MIT 开源协议
</p>

<p align="center">
  <a href="https://github.com/StarrDream/StellarFramework/releases"><img src="https://img.shields.io/badge/release-v2.0.0-blue.svg" alt="Release"></a>
  <img src="https://img.shields.io/badge/Unity-2022.3%20LTS%2B-black.svg" alt="Unity">
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-green.svg" alt="MIT License"></a>
  <img src="https://img.shields.io/badge/platform-Win%20%7C%20Mac%20%7C%20Linux%20%7C%20iOS%20%7C%20Android%20%7C%20WebGL%20%7C%20HarmonyOS-orange.svg" alt="Cross Platform">
</p>

<p align="center">
  <b>中文</b> | <a href="README_EN.md">English</a>
</p>

> 发布版本：**v2.0.0** · Dev 源码提交：[192c4ab4d4c5ff3c3bc81d54a1677095a0d33f1c](https://github.com/StarrDream/StellarFramework.Dev/commit/192c4ab4d4c5ff3c3bc81d54a1677095a0d33f1c)

---

## 核心特性

- **极简 MSV 单向架构**：`Architecture<T>` + `StellarBootstrapBase` 5 阶段有序引导，强制 View 只能通过 `IReadOnlyModel` / `IReadOnlyBindable*` 只读访问状态，从根源避免中后期“面条代码”。
- **真正零报错 UPM 一行接入**：所有可选第三方适配器（`YooAsset` / `HybridCLR` / `Addressables` / `TMP`）均采用 `versionDefines + defineConstraints` 自动门控；全新空工程首次导入由 `UpmDependencyBootstrap` 自动拉取核心异步依赖 `UniTask`，0 编译报错。
- **标准 UPM Samples 按需导入/移除**：案例工程 **Tank Arena** 位于 `Samples~/TankArena`，默认不污染你的工程；在 Package Manager 中一键 **Import** 试玩，删目录即完全移除。
- **商业级全链路 Kit 矩阵**：覆盖网络鉴权防串号（`HttpKit 2.0`）、商业面板与模态堆栈（`UIKit 2.0`）、刘海/挖孔/圆角屏边缘适配（`UIAdaptationKit`）、文本与热更图片本地化（`LocalizationKit`）、配置表热重载（`ConfigKit` + `ResKitConfigTextSource`）、校验防损与沙箱存档（`SaveKit` + `PlayerPrefsSaveStorage`）、资源与代码热更新（`ResKit 2.0` + `YooAsset` + `HybridCLR`）。
- **原生内置 AI Skills（6 大领域 + 11 个 `.py` 控制脚本）**：支持 ToolsHub 一键部署到工程根目录，赋能 Antigravity / Codex / Cursor 等 AI 助手精准按 2.0 真实 API 编码、生成脚手架并静态审计 UGUI 重叠越界与商业安全风险。

---

## 快速安装

### 方式一：UPM 一行安装（推荐）

在你的 Unity 工程中打开 `Window → Package Manager → + → Add package from git URL...`，输入：

```text
https://github.com/StarrDream/StellarFramework.git?path=/Assets/StellarFramework#v2.0.0
```

- **首次导入空工程**：`UpmDependencyBootstrap` 会自动安装核心异步依赖 `UniTask`，全程 0 编译报错。
- **按需安装可选热更插件**：打开 `StellarFramework → Tools Hub → Kit 安装状态`，一键安装 `YooAsset`、`HybridCLR` 或 `Addressables`，安装完成自动激活对应适配器。
- **一键生成起步骨架**：打开 `StellarFramework → Tools Hub → 新项目向导 (New Game Setup)`，30 秒生成标准 `Architecture + StellarBootstrapBase + StellarUIPanel` 可运行场景。

### 导入 / 移除官方案例（Tank Arena）

与 Unity 官方包（InputSystem / Cinemachine / URP）体验完全一致：

1. **导入案例**：打开 `Window → Package Manager`，选中 **StellarFramework**，切到右侧 **Samples** 页签，点击 **`Tank Arena (Framework Demo)` → `Import`**。
2. **运行体验**：打开 `Assets/Samples/StellarFramework/2.0.0/Tank Arena (Framework Demo)/Scene/FrameworkDemo.unity`，直接点击 **Play** 即可完整体验 MSV、UIKit、ResKit、ConfigKit、SaveKit、AudioKit、LocalizationKit 与 UIAdaptationKit 协同闭环。
3. **移除案例**：直接删除 `Assets/Samples/StellarFramework/` 目录即可干净移除，不影响框架本体。

### 方式二：按场景导出 `.unitypackage` 预设

如果你偏好将源码直接放入 `Assets/`，可克隆本仓库在 Unity 中打开 `StellarFramework → Export` 按需导出 3 套商业预设：

| 预设 ID | 适用场景 | 包含核心能力 |
| --- | --- | --- |
| **`preset.starter`** | 独立游戏 / GameJam / 快速原型 | Core MSV、`UIKit`、`ResKit(Resources)`、`AudioKit`、`PoolKit`、`SaveKit`、`EventKit`、`BindableKit`、`LogKit`、`ToolsHub` |
| **`preset.standard-game`** | 商业单机 / 中大型常规项目 | Starter 全量 + `UIAdaptationKit`（含圆角屏适配）+ `LocalizationKit`（文本/TMP/图片）+ `ConfigKit`（含 `ResKit` 适配器）+ `SettingsKit` + `FSMKit` + `TimeKit` + `ActionKit` |
| **`preset.online-hotupdate`** | 商业联网 / 长线热更项目 | Standard Game 全量 + `HttpKit 2.0`（含 UGUI 绑定）+ `YooAsset` 内容热更 + `HybridCLR` 代码热更与发布工具链 |

---

## 原生内置 AI Skills（6 大领域 + 11 个零依赖 `.py` 控制脚本）

通过 UPM 或 `.unitypackage` 安装后，打开 `StellarFramework → Tools Hub → AI Skills 助手` 点击**「一键部署 / 更新到工程根目录」**，即可将 `AGENTS.md`、6 个领域 Skill 与 11 个 Python 3 自动化控制/审计脚本部署到 `.agents/skills/`，适配 **Antigravity / Codex / Cursor** 等 AI 编程助手：

| Skill | 职责范围与内置 `.py` 自动化脚本 |
| --- | --- |
| `stellarframework-core` | MSV 只读边界、`StellarBootstrapBase` 启动黄金路径、3 套 Preset 选型（`inspect_project.py` / `scaffold_module.py` / `audit_framework_usage.py`） |
| `stellarframework-ui` | `UIKit 2.0`、UGUI 商业排版铁律（防重叠/越界 YAML 审计）、`UIAdaptationKit`（含圆角屏）、`LocalizationKit`（文本/TMP/图片）（`uikit_helper.py` / `ui_adaptation_localization_helper.py`） |
| `stellarframework-resources-hotupdate` | `ResKit 2.0`（`ResScope` / `RegisterLoader`）、YooAsset 内容热更、HybridCLR 代码热更（`reskit_helper.py`） |
| `stellarframework-gameplay-services` | `HttpKit 2.0`、`AudioKit 2.0`、`PoolKit 2.0`、`SaveKit`、`SettingsKit`、`ConfigKit`、`LogKit`、`EventKit`、`ActionKit`、`FSMKit`、`TimeKit`、`BindableKit`、`SingletonKit`（`httpkit_helper.py` / `data_kits_helper.py` / `runtime_kits_helper.py`） |
| `stellarframework-integration-and-security` | 全 Kit 跨模块联动矩阵、多账号登出/切号 5 步确定性清理与商业安全审计（`security_and_integration_audit.py`） |
| `stellarframework-setup-and-diagnostics` | UPM / Preset 安装、ToolsHub 向导、依赖排查、UnitySkills / MCP 联动控制（`unity_control.py`） |

---

## 架构概览（MSV）

```mermaid
flowchart LR
    Startup["StellarBootstrapBase<br/>5 阶段有序引导"] -->|"Init / Dispose"| Architecture["Architecture&lt;T&gt;<br/>注册、查询、生命周期"]
    Architecture -->|"注册 / 初始化"| Model["Model<br/>状态与只读契约"]
    Architecture -->|"注册 / 初始化"| Service["Service<br/>用例操作与业务流程"]
    View["View<br/>StellarView / StellarUIPanel"] -->|"用户交互：调用"| Service
    Service -->|"读写更新"| Model
    View -->|"只读查询 / 绑定"| Model
```

阅读 [快速开始](Assets/StellarFramework/FrameworkDoc/00-Overview/快速开始.md) 或 [FrameworkDoc 文档总索引](Assets/StellarFramework/FrameworkDoc/README.md)。

---

## 全量 Kit 与适配器矩阵

| Kit | 核心能力 | 文档 |
| --- | --- | --- |
| **LogKit** | 分级频道日志（`LogLevel` / `LogChannel`）、滚动文件落盘（`RollingFileLogSink`） | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/LogKit/LogKit-PerformanceKit-说明文档-Guide.md) |
| **EventKit** | 零依赖强类型事件总线（`GlobalTypeEvent` + `IUnRegister`） | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/EventKit/EventKit-事件系统-说明文档-Guide.md) |
| **BindableKit** | 可观察属性/列表/字典及只读契约（`IReadOnlyBindable*`） | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/BindableKit/BindableKit-数据绑定-说明文档-Guide.md) |
| **ActionKit** | 零 GC 轻量协程/动作链编排（`UniActionChain`） | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/ActionKit/ActionKit-动作系统-说明文档-Guide.md) |
| **FSMKit** | 强类型有限状态机与状态生命周期管理 | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/FSMKit/FSMKit-状态机-说明文档-Guide.md) |
| **TimeKit** | 统一时钟、暂停与倍速感知计时器 | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/TimeKit/TimeKit-时间系统-说明文档-Guide.md) |
| **PoolKit** | 泛型对象池（预热/上限）+ `GameObjectPool` 预制体复用（`Spawn`/`Despawn`） | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/PoolKit/PoolKit-对象池-说明文档-Guide.md) |
| **SingletonKit** | 编译期登记单例与域重载安全生命周期管理 | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/SingletonKit/SingletonKit-单例系统-说明文档-Guide.md) |
| **ConfigKit** | 强类型主键表（`ConfigTable<TKey, TRow>`）、原子热重载、`ResKitConfigTextSource` 适配器 | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/ConfigKit/ConfigKit-配置系统-说明文档-Guide.md) |
| **SaveKit** | 校验和、原子写入、备份恢复、版本迁移、`SaveKit.RegisterSimple` 与 `PlayerPrefsSaveStorage` | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/SaveKit/SaveKit-存档系统-说明文档-Guide.md) |
| **SettingsKit** | 玩家设置体系、`SettingsKit.QuickStart` 一行接入及音频/语言联动 | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/SettingsKit/SettingsKit-设置系统-说明文档-Guide.md) |
| **ResKit** | `ResScope` 作用域资源管理、统一 `RegisterLoader` 注册表（Resources / AB / AA / YooAsset） | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/Reskit/ResKit-统一资源-说明文档-Guide.md) |
| **YooAsset / HybridCLR** | 可选内容热更新 Provider 与代码热更新 Provider（含 SHA256 校验与发布工具链） | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/Reskit/CodeUpdate/HybridCLR/ResKit-CodeUpdate-HybridCLR-说明文档-Guide.md) |
| **UIKit** | `StellarUIPanel`、`UISubViewBase`、多实例、模态遮罩、层级步进、防穿透与 `UIKitCodeGen` | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/UIKit/UIKit-界面系统-说明文档-Guide.md) |
| **UIAdaptationKit** | 安全区、挖孔精确避让、**圆角屏边缘内缩**（Android 12+ 原生探测 + 高长宽比全面屏回退）与断点布局 | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/UIAdaptationKit/UIAdaptationKit-说明文档-Guide.md) |
| **LocalizationKit** | 多语言文本（UGUI/TMP）、**多语言图片**（离线 `LocalizedImageView` + 热更 `ResKitLocalizedImageView`）与扫描工具 | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/LocalizationKit/LocalizationKit-Guide.md) |
| **AudioKit** | `AudioHandle` 句柄控制、3D 空间音效、冷却/并发上限、无 Mixer 快速接入 | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/AudioKit/AudioKit-音频系统-说明文档-Guide.md) |
| **HttpKit** | `BaseUrl`、拦截器、指数重试、断点续传下载与多账号 Session Epoch 防串号隔离 | [文档](Assets/StellarFramework/FrameworkDoc/02-Kits/HttpKit/HttpKit-网络请求-说明文档-Guide.md) |

---

## 环境与跨平台支持

- **Unity 版本**：Unity 2022.3 LTS 及以上（基于 `2022.3.62f3c1` 验证）
- **支持平台**：Windows / macOS / Linux / Android / iOS / WebGL / OpenHarmony（所有 Runtime `.asmdef` 无单平台锁死；WebGL 内置配置覆盖直读与 `PlayerPrefsSaveStorage`）

## 相关仓库与友情链接

- [StellarFramework.Extensions 拓展仓](https://github.com/StarrDream/StellarFramework.Extensions)：Algorithms、World、Flow 专业领域扩展 Kit。
- [StellarFramework.Dev 开发仓](https://github.com/StarrDream/StellarFramework.Dev)：框架开发源码、自动化测试套件与发布工具链。
- [QFramework 开源框架](https://github.com/liangxiegame/QFramework)：优秀的 Unity 架构开源社区参考。

## 开源协议

本项目基于 **[MIT License](LICENSE)** 开源，允许个人及商业项目自由使用、修改与分发。
