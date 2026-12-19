<p align="center">
  <img src=".github/assets/stellarframework-banner.jpg" alt="StellarFramework" width="100%" />
</p>

<p align="center">
  <a href="https://github.com/StarrDream/StellarFramework/releases"><img src="https://img.shields.io/badge/release-v2.1.1-38BDF8?style=flat-square" alt="Release" /></a>
  <a href="https://unity.com/"><img src="https://img.shields.io/badge/Unity-2022.3%20LTS%2B-111827?style=flat-square&logo=unity" alt="Unity 2022.3 LTS+" /></a>
  <a href="#installation"><img src="https://img.shields.io/badge/UPM-Git%20URL%20Ready-6366F1?style=flat-square" alt="UPM Ready" /></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-10B981?style=flat-square" alt="MIT License" /></a>
  <a href="https://github.com/StarrDream/StellarFramework/stargazers"><img src="https://img.shields.io/github/stars/StarrDream/StellarFramework?style=flat-square&color=F59E0B" alt="GitHub Stars" /></a>
</p>

<p align="center">
  <a href="README.md">简体中文</a> · <strong>English</strong>
  &nbsp;&nbsp;|&nbsp;&nbsp;
  <a href="#installation">Install</a> · <a href="#quick-look">Quick Look</a> · <a href="#modules">Modules</a> · <a href="CHANGELOG.md">Changelog</a> · <a href="Assets/StellarFramework/FrameworkDoc/README.md">Docs</a>
</p>

---

A modular C# game framework for **Unity 2022.3 LTS+**, built around unidirectional **MSV** boundaries and `.asmdef`-isolated Kits with swappable backends.

Includes `StellarFramework → Tools Hub` (`Ctrl+Shift+T`) with docs, project scaffolding, optional package setup, in-editor update checks, plus a built-in local MCP server and optional AI Skills.

## Installation

### Unity Package Manager (Recommended)

Open `Window → Package Manager → + → Add package from git URL...` and enter:

```text
https://github.com/StarrDream/StellarFramework.git?path=/Assets/StellarFramework#v2.1.1
```

- On first import into a project without `UniTask`, the Editor bootstrap automatically installs `UniTask`.
- Optional adapters (`YooAsset`, `HybridCLR`, `Addressables`) remain inactive until installed (zero compile errors) and can be added anytime via `StellarFramework → Tools Hub → Kit Installation`.
- For UPM installs, ToolsHub automatically checks GitHub Releases and lets you **update in one click** or **ignore a version**.

### Importing / Removing the Sample (`Tank Arena`)

1. Open `Window → Package Manager`, select **StellarFramework**, switch to the **Samples** tab, and click **Import** on **`Tank Arena (Framework Demo)`**.
2. Open `Assets/Samples/StellarFramework/2.1.1/Tank Arena (Framework Demo)/Scene/FrameworkDemo.unity` and press **Play**.
3. Delete `Assets/Samples/StellarFramework/` anytime to remove the sample cleanly.

<details>
<summary><strong>Prefer source import? View .unitypackage preset export options</strong></summary>

Clone this repository and open `StellarFramework → Export` to select individual Kits or export one of three built-in presets:

- **Starter** (`preset.starter`): MSV, UIKit, ResKit (Resources), AudioKit, PoolKit, SaveKit, EventKit, BindableKit, LogKit
- **Standard Game** (`preset.standard-game`): Starter + UIAdaptationKit, LocalizationKit, ConfigKit, SettingsKit, FSMKit, TimeKit, ActionKit
- **Online & HotUpdate** (`preset.online-hotupdate`): Standard Game + HttpKit, YooAsset, HybridCLR, and publisher tools

</details>

## Quick Look

The framework uses a unidirectional **MSV (Model / Service / View)** flow: Views only read Models through read-only interfaces, while Services perform state mutations. Models can use plain C# properties, collections, and events—`BindableKit` is optional.

```mermaid
flowchart LR
    Boot["StellarBootstrapBase<br/>5-stage startup & teardown"] --> Arch["Architecture&lt;T&gt;<br/>Module container"]
    Arch --> Model["Model<br/>State (IReadOnlyModel)"]
    Arch --> Service["Service<br/>Validation & mutations"]
    View["View / StellarUIPanel"] -->|"Call operations"| Service
    Service -->|"Read / mutate"| Model
    Model -.->|"Read-only contract / subscribe"| View
```

```csharp
// 1. Read-only contract & Model (plain C# — BindableKit is optional)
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

// 2. Service handles mutations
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

// 3. View / UIPanel subscribes read-only (auto-unregistered on close)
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

Use `StellarFramework → Tools Hub → Quick Start` (built-in New Project Setup tab) to scaffold a starter project, or browse the [FrameworkDoc Index](Assets/StellarFramework/FrameworkDoc/README.md).

## Modules

| Area | Module | Summary | Docs |
| --- | --- | --- | --- |
| **Core** | `Architecture` / `StellarBootstrapBase` | MSV container and staged startup/teardown | [Docs](Assets/StellarFramework/FrameworkDoc/00-Overview/快速开始.md) |
| **UI** | `UIKit` | Panel stack, SubViews, multi-instance, modals, order stride & binding codegen | [Docs](Assets/StellarFramework/FrameworkDoc/02-Kits/UIKit/UIKit-界面系统-说明文档-Guide.md) |
| | `UIAdaptationKit` | SafeArea, cutout avoidance, rounded-corner insets (incl. Android 12+ probe), breakpoints | [Docs](Assets/StellarFramework/FrameworkDoc/02-Kits/UIAdaptationKit/UIAdaptationKit-说明文档-Guide.md) |
| | `LocalizationKit` | Localized text (UGUI / TMP) and localized images (offline catalog / ResKit async) | [Docs](Assets/StellarFramework/FrameworkDoc/02-Kits/LocalizationKit/LocalizationKit-Guide.md) |
| **Resources & HotUpdate** | `ResKit` | `ResScope` lifetime management with Resources / AB / AA / YooAsset loaders | [Docs](Assets/StellarFramework/FrameworkDoc/02-Kits/Reskit/ResKit-统一资源-说明文档-Guide.md) |
| | `YooAsset` / `HybridCLR` | Optional content-update & code-update providers with SHA256 checks & CDN publisher | [Docs](Assets/StellarFramework/FrameworkDoc/02-Kits/Reskit/CodeUpdate/HybridCLR/ResKit-CodeUpdate-HybridCLR-说明文档-Guide.md) |
| **Network & Data** | `HttpKit` | BaseUrl, interceptors, exponential retries, resumable downloads, account session isolation | [Docs](Assets/StellarFramework/FrameworkDoc/02-Kits/HttpKit/HttpKit-网络请求-说明文档-Guide.md) |
| | `ConfigKit` | Typed key-indexed tables, JSON loading, atomic reload & `ResKitConfigTextSource` | [Docs](Assets/StellarFramework/FrameworkDoc/02-Kits/ConfigKit/ConfigKit-配置系统-说明文档-Guide.md) |
| | `SaveKit` | Checksums, atomic commits, backup recovery, migrations & `PlayerPrefsSaveStorage` | [Docs](Assets/StellarFramework/FrameworkDoc/02-Kits/SaveKit/SaveKit-存档系统-说明文档-Guide.md) |
| | `SettingsKit` | Settings registry, persistence, and AudioKit/LocalizationKit adapters | [Docs](Assets/StellarFramework/FrameworkDoc/02-Kits/SettingsKit/SettingsKit-设置系统-说明文档-Guide.md) |
| **Runtime** | `AudioKit` | Handle-based playback, 3D audio, cooldowns & concurrency caps | [Docs](Assets/StellarFramework/FrameworkDoc/02-Kits/AudioKit/AudioKit-音频系统-说明文档-Guide.md) |
| | `PoolKit` | Generic object pools & prefab pools (`Spawn` / `Despawn`) | [Docs](Assets/StellarFramework/FrameworkDoc/02-Kits/PoolKit/PoolKit-对象池-说明文档-Guide.md) |
| | `LogKit` | Level/channel logging & `RollingFileLogSink` | [Docs](Assets/StellarFramework/FrameworkDoc/02-Kits/LogKit/LogKit-PerformanceKit-说明文档-Guide.md) |
| | `EventKit` / `BindableKit` / `ActionKit` / `FSMKit` / `TimeKit` / `SingletonKit` | Typed events, optional bindables, action chains, FSM, timers & singletons | [Docs](Assets/StellarFramework/FrameworkDoc/README.md) |

## Requirements

- Unity 2022.3 LTS or newer (verified on `2022.3.62f3c1`)
- Platforms: Windows, macOS, Linux, Android, iOS, WebGL, OpenHarmony

## Community & Related Repositories

- [Changelog](CHANGELOG.md) · [Contributing](CONTRIBUTING.md) · [Security Policy](SECURITY.md)
- [StellarFramework.Dev](https://github.com/StarrDream/StellarFramework.Dev): source repository and full test suites (source commit: [9204093ab28b3edd049e99930782ccf65635e399](https://github.com/StarrDream/StellarFramework.Dev/commit/9204093ab28b3edd049e99930782ccf65635e399))
- Inspiration: [QFramework](https://github.com/liangxiegame/QFramework)

## License

[MIT License](LICENSE)
