# StellarFramework 文档中心 / Documentation Index

## 中文

`FrameworkDoc` 集中存放 StellarFramework `v2.1.1` 的核心教学、架构说明、工具流与 Kit 使用示例。在 Unity 中打开 `StellarFramework → Tools Hub → 文档中心 (Docs)`，右侧正文会随 ToolsHub 顶栏/底栏语言切换自动显示中文或英文。

### 快速入口

- [快速开始 (30 分钟上手)](00-Overview/快速开始.md) — 安装、启动器 `StellarBootstrapBase`、最小 MSV 与 UI 示例
- [TankArena 完整案例解析](../Samples/TankArena/CaseStudy.md) — 在真实可玩 Demo 中观察各 Kit 的协作方式
- [StellarToolsHub 使用手册](04-ToolsHub/StellarToolsHub-说明文档-Guide.md) — 编辑器工具中心、自定义排序、语言切换与本地 MCP 服务

### 架构与扩展契约

- [MSV 架构与启动管线](01-Architecture/Architecture/Architecture-MSV-架构说明文档-Guide.md) — `Architecture<T>`、`IReadOnlyModel`、`StellarBootstrapBase` 五阶段启动
- [资源与热更新插件契约](01-Architecture/ResourceAndCodeUpdatePlugins.md) — `IResLoader`、`IResContentUpdateProvider` 与 `IResCodeUpdateProvider`

### Kit 教学与示例

| 分组 | Kit | 说明 |
| --- | --- | --- |
| 界面与多语言 | [UIKit](02-Kits/UIKit/UIKit-界面系统-说明文档-Guide.md) | 面板栈、`StellarUIPanel`、子视图、多实例弹窗与清理托管 |
| 界面与多语言 | [UIAdaptationKit](02-Kits/UIAdaptationKit/UIAdaptationKit-说明文档-Guide.md) | 安全区、刘海避让、圆角留白与多分辨率断点 |
| 界面与多语言 | [LocalizationKit](02-Kits/LocalizationKit/LocalizationKit-Guide.md) | 多语言文本/图片绑定、TMP 字体回退与 Settings 联动 |
| 资源与热更新 | [ResKit](02-Kits/Reskit/ResKit-统一资源-说明文档-Guide.md) | `ResScope` 资源生命周期与 Resources / AB / AA / YooAsset 后端 |
| 资源与热更新 | [HybridCLR 代码热更新](02-Kits/Reskit/CodeUpdate/HybridCLR/ResKit-CodeUpdate-HybridCLR-说明文档-Guide.md) | `IResCodeUpdateProvider`、AOT 元数据补充与程序集入口 |
| 资源与热更新 | [HotUpdate Publisher](02-Kits/Reskit/CodeUpdate/HybridCLR/HotUpdate-Publisher-使用文档-Guide.md) | 代码 + 资源一体化校验与发布流程 |
| 资源与热更新 | [热更新目录与开发规范](02-Kits/Reskit/CodeUpdate/HybridCLR/HotUpdate-开发规范-Guide.md) | `Base` / `HotUpdate` / `Content` 分层边界与风险分级 |
| 网络与数据 | [HttpKit](02-Kits/HttpKit/HttpKit-网络请求-说明文档-Guide.md) | 异步 HTTP、重试策略、拦截器、鉴权刷新与登出隔离 |
| 网络与数据 | [ConfigKit](02-Kits/ConfigKit/ConfigKit-配置系统-说明文档-Guide.md) | `ConfigTable<TKey, TRow>` 强类型查表与热重载 |
| 网络与数据 | [SaveKit](02-Kits/SaveKit/SaveKit-存档系统-说明文档-Guide.md) | 槽位存档、`RegisterSimple`、自定义段与版本迁移 |
| 网络与数据 | [SettingsKit](02-Kits/SettingsKit/SettingsKit-设置系统-说明文档-Guide.md) | `QuickStart`、设置持久化与 Audio / Localization / Unity 桥接 |
| 基础运行时 | [AudioKit](02-Kits/AudioKit/AudioKit-音频系统-说明文档-Guide.md) | BGM 淡入淡出、`AudioHandle` 控制与并发/冷却管理 |
| 基础运行时 | [PoolKit](02-Kits/PoolKit/PoolKit-对象池-说明文档-Guide.md) | 纯 C# 对象池与 `GameObjectPool` 预热复用 |
| 基础运行时 | [LogKit](02-Kits/LogKit/LogKit-PerformanceKit-说明文档-Guide.md) | 分级日志、Channel 过滤与 `RollingFileLogSink` 文件落盘 |
| 基础运行时 | [EventKit](02-Kits/EventKit/EventKit-事件系统-说明文档-Guide.md) | 强类型值事件与生命周期自动反注册 |
| 基础运行时 | [BindableKit](02-Kits/BindableKit/BindableKit-数据绑定-说明文档-Guide.md) | 可选响应式属性、列表与字典 |
| 基础运行时 | [ActionKit](02-Kits/ActionKit/ActionKit-动作系统-说明文档-Guide.md) | 延时、条件等待与串联异步动作链 |
| 基础运行时 | [FSMKit](02-Kits/FSMKit/FSMKit-状态机-说明文档-Guide.md) | 轻量化有限状态机与状态切换 |
| 基础运行时 | [TimeKit](02-Kits/TimeKit/TimeKit-时间系统-说明文档-Guide.md) | 独立时间通道缩放、定时回调与暂停控制 |
| 基础运行时 | [SingletonKit](02-Kits/SingletonKit/SingletonKit-单例系统-说明文档-Guide.md) | 纯 C# 与 MonoBehaviour 单例及域重载清理 |
| 基础运行时 | [RuntimeTools](02-Kits/RuntimeTools/RuntimeTools-说明文档-Guide.md) | 运行时调试面板与辅助工具 |

### 工具链与打包发布

- [YooAsset 资源构建指南](04-ToolsHub/ResKit/YooAssetResourceBuildGuide.md)
- [CDN 资源发布指南](04-ToolsHub/ResKit/ResourcePublisherGuide.md)
- [按需导出 Kit 与预设](04-ToolsHub/Packaging/KitExportGuide.md)

---

## English

`FrameworkDoc` holds the teaching guides, architecture contracts, tool workflows, and Kit examples for StellarFramework `v2.1.1`. Inside Unity (`StellarFramework → Tools Hub → Documentation`), the viewer automatically renders either the Chinese or English section based on the active ToolsHub language.

### Start Here

- [Quick Start (30-Min Guide)](00-Overview/快速开始.md) — UPM install, `StellarBootstrapBase`, minimal MSV and UI setup
- [TankArena Case Study](../Samples/TankArena/CaseStudy.md) — Walkthrough of a playable sample using multiple Kits together
- [StellarToolsHub User Guide](04-ToolsHub/StellarToolsHub-说明文档-Guide.md) — Editor Hub, custom module order, localization, and local MCP server

### Architecture & Plugin Contracts

- [MSV Architecture & Bootstrap](01-Architecture/Architecture/Architecture-MSV-架构说明文档-Guide.md) — `Architecture<T>`, `IReadOnlyModel`, and the 5-stage `StellarBootstrapBase` lifecycle
- [Resource & Code Update Contracts](01-Architecture/ResourceAndCodeUpdatePlugins.md) — `IResLoader`, `IResContentUpdateProvider`, and `IResCodeUpdateProvider`

### Kit Guides & Examples

| Area | Kit | Summary |
| --- | --- | --- |
| UI & i18n | [UIKit](02-Kits/UIKit/UIKit-界面系统-说明文档-Guide.md) | Panel stack, `StellarUIPanel`, sub-views, multi-instance popups, and cleanup tracking |
| UI & i18n | [UIAdaptationKit](02-Kits/UIAdaptationKit/UIAdaptationKit-说明文档-Guide.md) | Safe area, cutout avoidance, rounded corners, and resolution breakpoints |
| UI & i18n | [LocalizationKit](02-Kits/LocalizationKit/LocalizationKit-Guide.md) | Localized text/images, TMP font fallback, and SettingsKit bridge |
| Resources & Hot-Update | [ResKit](02-Kits/Reskit/ResKit-统一资源-说明文档-Guide.md) | `ResScope` lifetime management across Resources, AB, AA, and YooAsset |
| Resources & Hot-Update | [HybridCLR Code Hot-Update](02-Kits/Reskit/CodeUpdate/HybridCLR/ResKit-CodeUpdate-HybridCLR-说明文档-Guide.md) | `IResCodeUpdateProvider`, AOT metadata loading, and assembly entry |
| Resources & Hot-Update | [HotUpdate Publisher](02-Kits/Reskit/CodeUpdate/HybridCLR/HotUpdate-Publisher-使用文档-Guide.md) | Combined code + asset verification and publishing workflow |
| Resources & Hot-Update | [Hot-Update Conventions](02-Kits/Reskit/CodeUpdate/HybridCLR/HotUpdate-开发规范-Guide.md) | `Base` / `HotUpdate` / `Content` boundaries and risk levels |
| Network & Data | [HttpKit](02-Kits/HttpKit/HttpKit-网络请求-说明文档-Guide.md) | Async HTTP, retries, interceptors, token refresh, and logout cleanup |
| Network & Data | [ConfigKit](02-Kits/ConfigKit/ConfigKit-配置系统-说明文档-Guide.md) | Typed `ConfigTable<TKey, TRow>` lookups and hot reload |
| Network & Data | [SaveKit](02-Kits/SaveKit/SaveKit-存档系统-说明文档-Guide.md) | Save slots, `RegisterSimple`, custom sections, and version migration |
| Network & Data | [SettingsKit](02-Kits/SettingsKit/SettingsKit-设置系统-说明文档-Guide.md) | `QuickStart`, settings persistence, and Audio/Localization/Unity bridges |
| Runtime Foundation | [AudioKit](02-Kits/AudioKit/AudioKit-音频系统-说明文档-Guide.md) | BGM fading, `AudioHandle` controls, cooldowns, and concurrency limits |
| Runtime Foundation | [PoolKit](02-Kits/PoolKit/PoolKit-对象池-说明文档-Guide.md) | Pure C# pools and `GameObjectPool` prewarm/reuse |
| Runtime Foundation | [LogKit](02-Kits/LogKit/LogKit-PerformanceKit-说明文档-Guide.md) | Log levels, channels, and `RollingFileLogSink` file output |
| Runtime Foundation | [EventKit](02-Kits/EventKit/EventKit-事件系统-说明文档-Guide.md) | Strongly-typed struct events with auto-unregister |
| Runtime Foundation | [BindableKit](02-Kits/BindableKit/BindableKit-数据绑定-说明文档-Guide.md) | Optional reactive properties, lists, and dictionaries |
| Runtime Foundation | [ActionKit](02-Kits/ActionKit/ActionKit-动作系统-说明文档-Guide.md) | Delays, condition waits, and chained async actions |
| Runtime Foundation | [FSMKit](02-Kits/FSMKit/FSMKit-状态机-说明文档-Guide.md) | Lightweight finite state machine |
| Runtime Foundation | [TimeKit](02-Kits/TimeKit/TimeKit-时间系统-说明文档-Guide.md) | Independent time channels, timers, and pause control |
| Runtime Foundation | [SingletonKit](02-Kits/SingletonKit/SingletonKit-单例系统-说明文档-Guide.md) | Pure C# and MonoBehaviour singletons with domain-reload reset |
| Runtime Foundation | [RuntimeTools](02-Kits/RuntimeTools/RuntimeTools-说明文档-Guide.md) | In-game debug helpers and diagnostics |

### Tooling & Pipelines

- [YooAsset Build Guide](04-ToolsHub/ResKit/YooAssetResourceBuildGuide.md)
- [Resource Publisher Guide](04-ToolsHub/ResKit/ResourcePublisherGuide.md)
- [Kit Export & Presets Guide](04-ToolsHub/Packaging/KitExportGuide.md)
