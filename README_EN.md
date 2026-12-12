# StellarFramework

<p align="center">
  <strong>A Commercial-Grade Modular C# Architecture &amp; Kit Framework for Unity</strong><br/>
  Painless Onboarding · Zero-Error One-Line UPM Install · Native AI Skills · Cross-Platform · MIT Licensed
</p>

<p align="center">
  <a href="https://github.com/StarrDream/StellarFramework/releases"><img src="https://img.shields.io/badge/release-v2.0.0-blue.svg" alt="Release"></a>
  <img src="https://img.shields.io/badge/Unity-2022.3%20LTS%2B-black.svg" alt="Unity">
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-green.svg" alt="MIT License"></a>
  <img src="https://img.shields.io/badge/platform-Win%20%7C%20Mac%20%7C%20Linux%20%7C%20iOS%20%7C%20Android%20%7C%20WebGL%20%7C%20HarmonyOS-orange.svg" alt="Cross Platform">
</p>

<p align="center">
  <a href="README.md">中文</a> | <b>English</b>
</p>

> Release: **v2.0.0** · Dev Source Commit: [192c4ab4d4c5ff3c3bc81d54a1677095a0d33f1c](https://github.com/StarrDream/StellarFramework.Dev/commit/192c4ab4d4c5ff3c3bc81d54a1677095a0d33f1c)

---

## Highlights

- **Clean Unidirectional MSV Architecture**: `Architecture<T>` + `StellarBootstrapBase` deterministic 5-stage startup; Views read state exclusively through `IReadOnlyModel` / `IReadOnlyBindable*` contracts.
- **True Zero-Error One-Line UPM Install**: Optional adapters (`YooAsset`, `HybridCLR`, `Addressables`, `TMP`) are gated with Unity `versionDefines + defineConstraints`; `UpmDependencyBootstrap` automatically installs core `UniTask` on first import into a blank project.
- **Native UPM Samples (Import / Remove Anytime)**: **Tank Arena** ships under `Samples~/TankArena`—zero bloat on install, one-click **Import** in Unity Package Manager, delete `Assets/Samples/StellarFramework/` anytime to remove.
- **Commercial-Ready Full Stack**: Auth-isolated `HttpKit 2.0`, modal/multi-instance `UIKit 2.0`, SafeArea/Cutout/**Rounded-Corner** `UIAdaptationKit`, Text/TMP/**Localized Image** `LocalizationKit`, hot-reloadable `ConfigKit` (`ResKitConfigTextSource`), checksum + backup + WebGL `PlayerPrefsSaveStorage` `SaveKit`, and `ResKit 2.0` + `YooAsset` + `HybridCLR`.
- **First-Class Native AI Skills (6 Domain Skills + 11 Stdlib Python 3 Scripts)**: One-click deploy via ToolsHub (`AGENTS.md` + `.agents/skills/`) for Antigravity, Codex, and Cursor—including YAML UGUI overlap auditing and cross-Kit security auditing.

---

## Quick Installation

### Option 1: One-Line UPM Install (Recommended)

In Unity, open `Window → Package Manager → + → Add package from git URL...` and enter:

```text
https://github.com/StarrDream/StellarFramework.git?path=/Assets/StellarFramework#v2.0.0
```

- **Blank Project Zero-Error Setup**: `UpmDependencyBootstrap` automatically resolves `UniTask`; optional hot-update dependencies (`YooAsset`, `HybridCLR`, `Addressables`) can be installed in 1 click from `StellarFramework → Tools Hub → Kit 安装状态` and activate automatically.
- **Scaffold a Runnable Project in 30s**: Open `StellarFramework → Tools Hub → 新项目向导 (New Game Setup)` to generate `Architecture + StellarBootstrapBase + StellarUIPanel`.

### Importing / Removing the Official Sample (`Tank Arena`)

Works identically to official Unity packages (InputSystem / Cinemachine / URP):

1. **Import**: Open `Window → Package Manager` → select **StellarFramework** → open the **Samples** tab → click **Import** on **`Tank Arena (Framework Demo)`**.
2. **Play**: Open `Assets/Samples/StellarFramework/2.0.0/Tank Arena (Framework Demo)/Scene/FrameworkDemo.unity` and press **Play**.
3. **Remove**: Delete `Assets/Samples/StellarFramework/` anytime without affecting the framework package.

### Option 2: Scenario-Based `.unitypackage` Presets

Open `StellarFramework → Export` to export individual Kits or 3 commercial presets:

| Preset ID | Target Scenario | Included Core Capabilities |
| --- | --- | --- |
| **`preset.starter`** | Indie / GameJam / Prototyping | Core MSV, `UIKit`, `ResKit(Resources)`, `AudioKit`, `PoolKit`, `SaveKit`, `EventKit`, `BindableKit`, `LogKit`, `ToolsHub` |
| **`preset.standard-game`** | Commercial Single-Player / Mid-Large | Starter + `UIAdaptationKit` (incl. rounded corners) + `LocalizationKit` (text/TMP/images) + `ConfigKit` (+ `ResKit` adapter) + `SettingsKit` + `FSMKit` + `TimeKit` + `ActionKit` |
| **`preset.online-hotupdate`** | Live-Ops & Hot-Update Games | Standard Game + `HttpKit 2.0` (+ UGUI) + `YooAsset` content update + `HybridCLR` code update & publisher |

---

## Built-In AI Skills (6 Domain Skills + 11 Python 3 Control Scripts)

Open `StellarFramework → Tools Hub → AI Skills 助手` and click **Deploy to Project Root** to install `AGENTS.md` and `.agents/skills/` (works identically for UPM and `.unitypackage`):

| Skill | Focus & Bundled `.py` Scripts |
| --- | --- |
| `stellarframework-core` | MSV read-only contracts, `StellarBootstrapBase`, 3 presets (`inspect_project.py`, `scaffold_module.py`, `audit_framework_usage.py`) |
| `stellarframework-ui` | `UIKit 2.0`, UGUI layout iron rules & YAML overlap audit, `UIAdaptationKit` (incl. rounded corners), `LocalizationKit` (`uikit_helper.py`, `ui_adaptation_localization_helper.py`) |
| `stellarframework-resources-hotupdate` | `ResKit 2.0` (`ResScope`, `RegisterLoader`), YooAsset content update, HybridCLR code update (`reskit_helper.py`) |
| `stellarframework-gameplay-services` | `HttpKit 2.0`, `AudioKit 2.0`, `PoolKit 2.0`, `SaveKit`, `SettingsKit`, `ConfigKit`, `LogKit`, `EventKit`, `ActionKit`, `FSMKit`, `TimeKit`, `BindableKit`, `SingletonKit` (`httpkit_helper.py`, `data_kits_helper.py`, `runtime_kits_helper.py`) |
| `stellarframework-integration-and-security` | Cross-Kit integration matrix, deterministic 5-step account switch / logout teardown, commercial security audit (`security_and_integration_audit.py`) |
| `stellarframework-setup-and-diagnostics` | UPM / Preset setup, ToolsHub wizard, dependency diagnostics, UnitySkills/MCP control (`unity_control.py`) |

---

## Architecture (MSV)

```mermaid
flowchart LR
    Startup["StellarBootstrapBase<br/>5-stage startup"] -->|"Init / Dispose"| Architecture["Architecture&lt;T&gt;<br/>registration, lookup, lifecycle"]
    Architecture -->|"register / initialize"| Model["Model<br/>state &amp; read-only contracts"]
    Architecture -->|"register / initialize"| Service["Service<br/>application operations"]
    View["View<br/>StellarView / StellarUIPanel"] -->|"interaction: call"| Service
    Service -->|"read / update"| Model
    View -->|"read-only query"| Model
```

See the [FrameworkDoc Index](Assets/StellarFramework/FrameworkDoc/README.md) for detailed Kit guides.

---

## Complete Kit & Adapter Matrix

| Kit | Capabilities | Guide |
| --- | --- | --- |
| **LogKit** | Level/channel logging (`LogLevel`/`LogChannel`) & `RollingFileLogSink` | [Guide](Assets/StellarFramework/FrameworkDoc/02-Kits/LogKit/LogKit-PerformanceKit-说明文档-Guide.md) |
| **EventKit** | Zero-dependency strongly-typed pub/sub (`GlobalTypeEvent`) | [Guide](Assets/StellarFramework/FrameworkDoc/02-Kits/EventKit/EventKit-事件系统-说明文档-Guide.md) |
| **BindableKit** | Observable properties/lists/dictionaries with `IReadOnlyBindable*` contracts | [Guide](Assets/StellarFramework/FrameworkDoc/02-Kits/BindableKit/BindableKit-数据绑定-说明文档-Guide.md) |
| **ActionKit** | Zero-GC composable async/coroutine chains (`UniActionChain`) | [Guide](Assets/StellarFramework/FrameworkDoc/02-Kits/ActionKit/ActionKit-动作系统-说明文档-Guide.md) |
| **FSMKit** | Strongly-typed finite state machines & lifecycle hooks | [Guide](Assets/StellarFramework/FrameworkDoc/02-Kits/FSMKit/FSMKit-状态机-说明文档-Guide.md) |
| **TimeKit** | Shared clock, pause/scale-aware gameplay timers | [Guide](Assets/StellarFramework/FrameworkDoc/02-Kits/TimeKit/TimeKit-时间系统-说明文档-Guide.md) |
| **PoolKit** | Generic object pools + `GameObjectPool` prefab reuse (`Spawn`/`Despawn`) | [Guide](Assets/StellarFramework/FrameworkDoc/02-Kits/PoolKit/PoolKit-对象池-说明文档-Guide.md) |
| **SingletonKit** | Registered singleton lifecycle with domain-reload safety | [Guide](Assets/StellarFramework/FrameworkDoc/02-Kits/SingletonKit/SingletonKit-单例系统-说明文档-Guide.md) |
| **ConfigKit** | Typed `ConfigTable<TKey, TRow>`, atomic hot reload, `ResKitConfigTextSource` | [Guide](Assets/StellarFramework/FrameworkDoc/02-Kits/ConfigKit/ConfigKit-配置系统-说明文档-Guide.md) |
| **SaveKit** | Checksums, atomic writes, backup recovery, migrations, `RegisterSimple`, `PlayerPrefsSaveStorage` | [Guide](Assets/StellarFramework/FrameworkDoc/02-Kits/SaveKit/SaveKit-存档系统-说明文档-Guide.md) |
| **SettingsKit** | Player settings, `SettingsKit.QuickStart`, AudioKit/LocalizationKit adapters | [Guide](Assets/StellarFramework/FrameworkDoc/02-Kits/SettingsKit/SettingsKit-设置系统-说明文档-Guide.md) |
| **ResKit** | `ResScope` lifetime management & unified `RegisterLoader` (Resources / AB / AA / YooAsset) | [Guide](Assets/StellarFramework/FrameworkDoc/02-Kits/Reskit/ResKit-统一资源-说明文档-Guide.md) |
| **YooAsset / HybridCLR** | Optional content-update & code-update Providers (SHA256 verified + publisher) | [Guide](Assets/StellarFramework/FrameworkDoc/02-Kits/Reskit/CodeUpdate/HybridCLR/ResKit-CodeUpdate-HybridCLR-说明文档-Guide.md) |
| **UIKit** | `StellarUIPanel`, `UISubViewBase`, multi-instance, modal backdrop, order stride & `UIKitCodeGen` | [Guide](Assets/StellarFramework/FrameworkDoc/02-Kits/UIKit/UIKit-界面系统-说明文档-Guide.md) |
| **UIAdaptationKit** | SafeArea, precise cutout avoidance, **rounded-corner insets** (Android 12+ native probe + fallback), breakpoints | [Guide](Assets/StellarFramework/FrameworkDoc/02-Kits/UIAdaptationKit/UIAdaptationKit-说明文档-Guide.md) |
| **LocalizationKit** | UGUI/TMP text localization, **localized images** (`LocalizedImageView` + `ResKitLocalizedImageView`) & scanner | [Guide](Assets/StellarFramework/FrameworkDoc/02-Kits/LocalizationKit/LocalizationKit-Guide.md) |
| **AudioKit** | `AudioHandle` control, 3D audio, cooldown/concurrency caps, mixerless init | [Guide](Assets/StellarFramework/FrameworkDoc/02-Kits/AudioKit/AudioKit-音频系统-说明文档-Guide.md) |
| **HttpKit** | `BaseUrl`, interceptors, retries, resumable downloads & account session isolation | [Guide](Assets/StellarFramework/FrameworkDoc/02-Kits/HttpKit/HttpKit-网络请求-说明文档-Guide.md) |

---

## Requirements & Cross-Platform Support

- **Unity**: 2022.3 LTS or newer (verified on `2022.3.62f3c1`)
- **Platforms**: Windows, macOS, Linux, Android, iOS, WebGL, OpenHarmony (zero platform-locked runtime assemblies; WebGL persistent config direct read & `PlayerPrefsSaveStorage` built in)

## Related Repositories & Links

- [StellarFramework.Extensions](https://github.com/StarrDream/StellarFramework.Extensions): domain extension Kits for Algorithms, World, and Flow.
- [StellarFramework.Dev](https://github.com/StarrDream/StellarFramework.Dev): framework source, automated tests, and release publisher.
- [QFramework](https://github.com/liangxiegame/QFramework): inspiring Unity open-source architecture community.

## License

Released under the **[MIT License](LICENSE)** — free for personal and commercial projects.
