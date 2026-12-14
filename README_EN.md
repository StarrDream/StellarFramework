# StellarFramework

[![Release](https://img.shields.io/badge/release-v2.0.0-blue.svg)](https://github.com/StarrDream/StellarFramework/releases)
[![Unity](https://img.shields.io/badge/Unity-2022.3%20LTS%2B-black.svg)](https://unity.com/)
[![License](https://img.shields.io/badge/license-MIT-green.svg)](LICENSE)

[中文](README.md)

A modular C# game framework for Unity 2022.3+. It provides a lightweight MSV architecture, standalone Kits (UI, resources, networking, saves, configs, audio, pooling, localization, screen adaptation), and Editor tooling. Every module is isolated by its own `.asmdef` so you can adopt only what you need or swap backends cleanly.

## Features

- **Out of the Box**: One-line UPM install with automatic core dependency setup, zero compile errors when optional adapters are absent, project scaffolding wizard, and an importable/removable `Tank Arena` UPM sample.
- **Clear Boundaries**: Unidirectional MSV data flow where Views only consume read-only Model contracts and Services own all state mutations.
- **Modular & Swappable**: Every Kit lives in its own `.asmdef`; resource loaders (Resources / AB / AA / YooAsset), config text sources, save storage backends, and audio loaders are interface-driven.
- **Practical Runtime Details Built In**: SafeArea/cutout/rounded-corner screen adaptation, multi-account HTTP session isolation, atomic config hot-reload, checksummed save backup/recovery, Disable-Domain-Reload safety, and cross-platform support (Desktop / Mobile / WebGL / OpenHarmony).
- **Editor & AI Tooling**: ToolsHub bundles a doc viewer, optional package installer, quick developer utilities, and optional AI Skills + Python audit scripts.

## Installation

### Unity Package Manager (Recommended)

Open `Window → Package Manager → + → Add package from git URL...` and enter:

```text
https://github.com/StarrDream/StellarFramework.git?path=/Assets/StellarFramework#v2.0.0
```

- On first import into a project without `UniTask`, the Editor bootstrap automatically adds `UniTask`.
- Optional adapters (`YooAsset`, `HybridCLR`, `Addressables`) stay inactive until installed (zero compile errors out of the box) and can be installed from `StellarFramework → Tools Hub → Kit 安装状态`.

### Importing / Removing the Sample (`Tank Arena`)

1. Open `Window → Package Manager`, select **StellarFramework**, switch to the **Samples** tab, and click **Import** on **`Tank Arena (Framework Demo)`**.
2. Open `Assets/Samples/StellarFramework/2.0.0/Tank Arena (Framework Demo)/Scene/FrameworkDemo.unity` and press **Play**.
3. Delete `Assets/Samples/StellarFramework/` anytime to remove the sample cleanly.

### Exporting `.unitypackage` Presets

Clone this repository and open `StellarFramework → Export` to pick individual Kits or export one of three presets:

- **Starter** (`preset.starter`): MSV, UIKit, ResKit (Resources), AudioKit, PoolKit, SaveKit, EventKit, BindableKit, LogKit
- **Standard Game** (`preset.standard-game`): Starter + UIAdaptationKit, LocalizationKit, ConfigKit, SettingsKit, FSMKit, TimeKit, ActionKit
- **Online & HotUpdate** (`preset.online-hotupdate`): Standard Game + HttpKit, YooAsset, HybridCLR, and publisher tools

## Quick Look

The framework uses a unidirectional **MSV (Model / Service / View)** flow: Views only read Models through read-only interfaces, while Services perform state mutations. Models can use standard C# properties, collections, and events—`BindableKit` is completely optional when you want reactive binding.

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

Use `StellarFramework → Tools Hub → 新项目向导` to scaffold a starter setup, or browse the [FrameworkDoc Index](Assets/StellarFramework/FrameworkDoc/README.md).

## Modules

| Area | Module | Summary | Docs |
| --- | --- | --- | --- |
| **Core** | `Architecture` / `StellarBootstrapBase` | MSV container and staged startup/teardown | [Docs](Assets/StellarFramework/FrameworkDoc/00-Overview/快速开始.md) |
| **UI** | `UIKit` | Panel stack, SubViews, multi-instance, modals, order stride & binding codegen | [Docs](Assets/StellarFramework/FrameworkDoc/02-Kits/UIKit/UIKit-界面系统-说明文档-Guide.md) |
| | `UIAdaptationKit` | SafeArea, cutout avoidance, rounded-corner insets (incl. Android 12+ probe), breakpoints | [Docs](Assets/StellarFramework/FrameworkDoc/02-Kits/UIAdaptationKit/UIAdaptationKit-说明文档-Guide.md) |
| | `LocalizationKit` | Localized text (UGUI / TMP) and localized images (offline catalog / ResKit async) | [Docs](Assets/StellarFramework/FrameworkDoc/02-Kits/LocalizationKit/LocalizationKit-Guide.md) |
| **Resources & HotUpdate** | `ResKit` | `ResScope` lifetime management with Resources / AB / AA / YooAsset loaders | [Docs](Assets/StellarFramework/FrameworkDoc/02-Kits/Reskit/ResKit-统一资源-说明文档-Guide.md) |
| | `YooAsset` / `HybridCLR` | Optional content-update & code-update providers with SHA256 checks | [Docs](Assets/StellarFramework/FrameworkDoc/02-Kits/Reskit/CodeUpdate/HybridCLR/ResKit-CodeUpdate-HybridCLR-说明文档-Guide.md) |
| **Network & Data** | `HttpKit` | BaseUrl, interceptors, retries, resumable downloads, account session isolation | [Docs](Assets/StellarFramework/FrameworkDoc/02-Kits/HttpKit/HttpKit-网络请求-说明文档-Guide.md) |
| | `ConfigKit` | Typed key-indexed tables, JSON loading, atomic reload & `ResKitConfigTextSource` | [Docs](Assets/StellarFramework/FrameworkDoc/02-Kits/ConfigKit/ConfigKit-配置系统-说明文档-Guide.md) |
| | `SaveKit` | Checksums, atomic commits, backup recovery, migrations & `PlayerPrefsSaveStorage` | [Docs](Assets/StellarFramework/FrameworkDoc/02-Kits/SaveKit/SaveKit-存档系统-说明文档-Guide.md) |
| | `SettingsKit` | Settings registry, persistence, and AudioKit/LocalizationKit adapters | [Docs](Assets/StellarFramework/FrameworkDoc/02-Kits/SettingsKit/SettingsKit-设置系统-说明文档-Guide.md) |
| **Runtime** | `AudioKit` | Handle-based playback, 3D audio, cooldowns & concurrency caps | [Docs](Assets/StellarFramework/FrameworkDoc/02-Kits/AudioKit/AudioKit-音频系统-说明文档-Guide.md) |
| | `PoolKit` | Generic object pools & prefab pools (`Spawn` / `Despawn`) | [Docs](Assets/StellarFramework/FrameworkDoc/02-Kits/PoolKit/PoolKit-对象池-说明文档-Guide.md) |
| | `LogKit` | Level/channel logging & `RollingFileLogSink` | [Docs](Assets/StellarFramework/FrameworkDoc/02-Kits/LogKit/LogKit-PerformanceKit-说明文档-Guide.md) |
| | `EventKit` / `BindableKit` / `ActionKit` / `FSMKit` / `TimeKit` / `SingletonKit` | Typed events, bindable collections, action chains, FSM, timers & singletons | [Docs](Assets/StellarFramework/FrameworkDoc/README.md) |

## AI Coding Assistant Support (Optional)

The package includes `AGENTS.md`, 6 domain Skills, and 11 stdlib-only Python 3 scripts (project inspection, module scaffolding, UGUI prefab overlap checks, and static security checks). Deploy them to `.agents/skills/` via `StellarFramework → Tools Hub → AI Skills 助手`.

## Requirements

- Unity 2022.3 LTS or newer (verified on `2022.3.62f3c1`)
- Platforms: Windows, macOS, Linux, Android, iOS, WebGL, OpenHarmony

## Related Repositories

- [StellarFramework.Dev](https://github.com/StarrDream/StellarFramework.Dev): source repository and test suites (source commit: [d643cbc2c298b7375434337518dea503df593f51](https://github.com/StarrDream/StellarFramework.Dev/commit/d643cbc2c298b7375434337518dea503df593f51))
- [StellarFramework.Extensions](https://github.com/StarrDream/StellarFramework.Extensions): Algorithms, World, and Flow extension Kits
- Inspiration: [QFramework](https://github.com/liangxiegame/QFramework)

## License

[MIT License](LICENSE)
