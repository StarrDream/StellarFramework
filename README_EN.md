# StellarFramework

A commercial-grade, modular C# framework for Unity projects. This repository supports **one-line UPM Git URL installation**, ships the runnable **Tank Arena** case study, offers **3 scenario-based unitypackage export presets**, and bundles **first-class AI Skills (`.agents/skills/` + `AGENTS.md`)**.

Release: **2.0.0**

Dev source commit: [2099efc2ac917b53f2ac57ff9e5665c00ed6b1d8](https://github.com/StarrDream/StellarFramework.Dev/commit/2099efc2ac917b53f2ac57ff9e5665c00ed6b1d8)

## Quick Installation

### 1. One-Line UPM Install (Recommended)

In Unity, open `Window → Package Manager → + → Add package from git URL...` and enter:

```text
https://github.com/StarrDream/StellarFramework.git?path=/Assets/StellarFramework#v2.0.0
```

> **Zero-Error UPM Experience**: Because Unity UPM disallows Git URLs in `package.json` dependencies, `UpmDependencyBootstrap` automatically installs the core `UniTask` dependency on first import into a blank project, while optional adapters (`YooAsset`, `HybridCLR`, `Addressables`, `TMP`) are gated via `versionDefines + defineConstraints` (**0 compile errors** when uninstalled) and can be installed in 1 click from `StellarFramework → Tools Hub → Kit 安装状态`.

### 2. Sample Project & Scenario Presets (`.unitypackage`)

Open this repository in Unity Hub:

1. Run `Assets/StellarFramework/Samples/TankArena/Scene/FrameworkDemo.unity` (see the [Tank Arena case study](Assets/StellarFramework/Samples/TankArena/CaseStudy.md)).
2. Open `StellarFramework → Tools Hub` and use `Start Here → 新项目向导 (New Game Setup)` to scaffold a runnable MSV + `StellarBootstrapBase` + `StellarUIPanel` starter in seconds.
3. Open `StellarFramework → Export` to export individual Kits or pick one of 3 one-click scenario presets:
   - **Starter (`preset.starter`)**: Indie games / rapid prototyping minimal loop
   - **Standard Game (`preset.standard-game`)**: Commercial single-player & mid/large games
   - **Online & HotUpdate (`preset.online-hotupdate`)**: Live-ops games with YooAsset + HybridCLR

## Built-in AI Skills

This repository ships root `AGENTS.md`, 6 modular AI Skills, and 11 stdlib-only Python 3 control & audit scripts under `.agents/skills/`, ready for **Antigravity, Codex, and compatible AI coding agents**:

| Skill | Focus & Bundled `.py` Scripts |
| --- | --- |
| `stellarframework-core` | MSV read-only contracts, `StellarBootstrapBase` Golden Path, 3 preset selection (`inspect_project.py`, `scaffold_module.py`, `audit_framework_usage.py`) |
| `stellarframework-ui` | `UIKit 2.0` (`StellarUIPanel`, `UISubViewBase`, multi-instance, modal), UGUI layout iron rules, `UIAdaptationKit`, `LocalizationKit` (`uikit_helper.py`, `ui_adaptation_localization_helper.py`) |
| `stellarframework-resources-hotupdate` | `ResKit 2.0` (`ResScope`, `RegisterLoader`), YooAsset content update, HybridCLR code update (`reskit_helper.py`) |
| `stellarframework-gameplay-services` | `HttpKit 2.0`, `AudioKit 2.0`, `PoolKit 2.0`, `SaveKit`, `SettingsKit`, `ConfigKit`, `LogKit`, `EventKit`, `ActionKit`, `FSMKit`, `TimeKit`, `BindableKit`, `SingletonKit` (`httpkit_helper.py`, `data_kits_helper.py`, `runtime_kits_helper.py`) |
| `stellarframework-integration-and-security` | Cross-Kit integration matrix, deterministic 5-step account switch / logout teardown, commercial security guardrails (`security_and_integration_audit.py`) |
| `stellarframework-setup-and-diagnostics` | UPM / Preset setup, ToolsHub project setup wizard, dependency troubleshooting, UnitySkills/MCP control (`unity_control.py`) |

Copy `.agents/skills/` and `AGENTS.md` into your target Unity project (or work directly inside this repo) so AI assistants stay aligned with real 2.0 APIs.

## Requirements

- Unity Editor 2022.3.62f3c1 (or compatible Unity 2022.3 LTS)
- Unity Package Manager access on first open to resolve `Packages/manifest.json`
- Unity Editor is required to run the sample or export Kits, not to read the documentation

## Architecture

`StellarFramework.cs` defines the MSV foundation, paired with `StellarBootstrapBase` for deterministic 5-stage startup and teardown:

~~~mermaid
flowchart LR
    Startup["StellarBootstrapBase<br/>5-stage startup"] -->|"Init / Dispose"| Architecture["Architecture<T><br/>registration, lookup, lifecycle"]
    Architecture -->|"register / initialize"| Model["Model<br/>state & read-only contracts"]
    Architecture -->|"register / initialize"| Service["Service<br/>application operations"]
    View["View<br/>StellarView / StellarUIPanel"] -->|"interaction: call"| Service
    Service -->|"read / update"| Model
    View -->|"read-only query"| Model
~~~

Source: `Assets/StellarFramework/Runtime/Core/Architecture/StellarFramework.cs` and `StellarBootstrapBase.cs`. Read the [MSV architecture guide](https://github.com/StarrDream/StellarFramework.Dev/blob/2099efc2ac917b53f2ac57ff9e5665c00ed6b1d8/Assets/StellarFramework/FrameworkDoc/01-Architecture/Architecture/Architecture-MSV-架构说明文档-Guide.md).

## Kit Guide

| Kit | What it does | Guide |
| --- | --- | --- |
| LogKit | Level/channel logging, `RollingFileLogSink`, and runtime diagnostics | [Guide](Assets/StellarFramework/FrameworkDoc/02-Kits/LogKit/LogKit-PerformanceKit-说明文档-Guide.md) |
| EventKit | Strongly-typed event pub/sub (`GlobalTypeEvent`) | [Guide](Assets/StellarFramework/FrameworkDoc/02-Kits/EventKit/EventKit-事件系统-说明文档-Guide.md) |
| BindableKit | Observable properties/lists/dictionaries with `IReadOnlyBindable*` contracts | [Guide](Assets/StellarFramework/FrameworkDoc/02-Kits/BindableKit/BindableKit-数据绑定-说明文档-Guide.md) |
| ActionKit | Lightweight composable async/coroutine chains (`UniActionChain`) | [Guide](Assets/StellarFramework/FrameworkDoc/02-Kits/ActionKit/ActionKit-动作系统-说明文档-Guide.md) |
| FSMKit | State transitions and lifecycle | [Guide](Assets/StellarFramework/FrameworkDoc/02-Kits/FSMKit/FSMKit-状态机-说明文档-Guide.md) |
| TimeKit | Shared time and timer control | [Guide](Assets/StellarFramework/FrameworkDoc/02-Kits/TimeKit/TimeKit-时间系统-说明文档-Guide.md) |
| PoolKit | Generic object pools (prewarm/max cap) and 2-line `GameObjectPool` prefab reuse | [Guide](Assets/StellarFramework/FrameworkDoc/02-Kits/PoolKit/PoolKit-对象池-说明文档-Guide.md) |
| SingletonKit | Registered singleton lifecycle management | [Guide](Assets/StellarFramework/FrameworkDoc/02-Kits/SingletonKit/SingletonKit-单例系统-说明文档-Guide.md) |
| ConfigKit | Typed config tables (`ConfigTable<TKey, TRow>`), JSON loader, and atomic hot reload | [Guide](Assets/StellarFramework/FrameworkDoc/02-Kits/ConfigKit/ConfigKit-配置系统-说明文档-Guide.md) |
| SaveKit | Save read/write, schema migrations, and `SaveKit.RegisterSimple` | [Guide](Assets/StellarFramework/FrameworkDoc/02-Kits/SaveKit/SaveKit-存档系统-说明文档-Guide.md) |
| SettingsKit | Player settings, `SettingsKit.QuickStart`, and storage adapters | [Guide](Assets/StellarFramework/FrameworkDoc/02-Kits/SettingsKit/SettingsKit-设置系统-说明文档-Guide.md) |
| ResKit | Shared resource loading with `ResScope` disposal and unified `RegisterLoader` | [Guide](Assets/StellarFramework/FrameworkDoc/02-Kits/Reskit/ResKit-统一资源-说明文档-Guide.md) |
| Resources / AssetBundle / Addressables (AA) | Optional backends; export separately or combine them | [Backend guide](Assets/StellarFramework/FrameworkDoc/02-Kits/Reskit/ResKit-统一资源-说明文档-Guide.md) |
| YooAsset | ResKit resource backend; content update Provider manages versions, downloads, and cache | [Resource guide](Assets/StellarFramework/FrameworkDoc/02-Kits/Reskit/ResKit-统一资源-说明文档-Guide.md) |
| HybridCLR | Optional ResKit code update Provider (`ResKit.CodeUpdate.HybridCLR`) | [Usage guide](Assets/StellarFramework/FrameworkDoc/02-Kits/Reskit/CodeUpdate/HybridCLR/ResKit-CodeUpdate-HybridCLR-说明文档-Guide.md) |
| UIKit | Commercial panel lifecycle, `StellarUIPanel`, multi-instance, SubViews, modal & input shield | [Guide](Assets/StellarFramework/FrameworkDoc/02-Kits/UIKit/UIKit-界面系统-说明文档-Guide.md) |
| UIAdaptationKit | Safe area, cutout avoidance, and responsive breakpoint layout | [Guide](Assets/StellarFramework/FrameworkDoc/02-Kits/UIAdaptationKit/UIAdaptationKit-说明文档-Guide.md) |
| LocalizationKit | Language switching and UGUI/TMP localization scanner & binding | [Guide](Assets/StellarFramework/FrameworkDoc/02-Kits/LocalizationKit/LocalizationKit-Guide.md) |
| AudioKit | `AudioHandle` playback control, 3D/cooldown/concurrency caps, mixerless quick init | [Guide](Assets/StellarFramework/FrameworkDoc/02-Kits/AudioKit/AudioKit-音频系统-说明文档-Guide.md) |
| HttpKit | `BaseUrl`, interceptors, retries, resumable downloads, and account session isolation | [Guide](Assets/StellarFramework/FrameworkDoc/02-Kits/HttpKit/HttpKit-网络请求-说明文档-Guide.md) |

## Release Links

- [StellarFramework.Extensions](https://github.com/StarrDream/StellarFramework.Extensions): extension Kits for Algorithms, World, and Flow.
- [StellarFramework.Dev](https://github.com/StarrDream/StellarFramework.Dev): framework source, tools, and release project.

## Friend Link

- [QFramework](https://github.com/liangxiegame/QFramework)
