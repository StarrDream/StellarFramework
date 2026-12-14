---
name: stellarframework-core
description: Use when designing architecture, startup flow, Model/Service/View boundaries, reactive state bindings, or selecting Kits and presets in a Unity project using StellarFramework 2.0.
---

# StellarFramework 2.0 Core Architecture & Kit Selection

Follow this skill whenever creating or reviewing `Architecture<T>`, Models, Services, Views, startup bootstraps, or Kit selection in a StellarFramework 2.0 project.

## 1. Inspect the Installed Project First

Before writing or changing code:
1. Check `Packages/manifest.json`, `ProjectSettings/ProjectVersion.txt`, and installed `.asmdef` files.
2. Read `Assets/StellarFramework/KitCatalog/KitDistributionCatalog.json` (and `RELEASE-MANIFEST.json` if present) as the source of truth for installed profiles, UPM requirements, and version.
3. Never assume an optional Kit, adapter, or Extension repository package is installed without verifying its files/asmdef on disk.

## 2. MSV Architecture Rules (Strict Boundaries)

StellarFramework uses **MSV (Model - Service - View)** managed by `Architecture<T>` (`Assets/StellarFramework/Runtime/Core/Architecture/StellarFramework.cs`):

- **Architecture (`Architecture<T>`)**:
  - Register Models and Services inside `protected override void InitModules()`.
  - `RegisterModel(new MyModel())` automatically registers all `IReadOnlyModel` sub-interfaces implemented by that Model.
  - Initialize via `MyApp.Interface.Init()` and dispose cleanly via `app.Dispose()`.
- **Model (`AbstractModel` + `IReadOnlyModel`)**:
  - Holds pure application state. Never reference Unity UI, scene objects, or presentation logic inside Models.
  - Expose state to Views strictly through a dedicated `IReadOnly*Model : IReadOnlyModel` interface.
  - **`BindableKit` is optional, NOT mandatory**: Models may freely use plain C# read-only properties (`int`, `string`, structs), `IReadOnlyList<T>`, `IReadOnlyDictionary<K, V>`, standard C# `event Action<...>`, or `EventKit` (`GlobalTypeEvent`).
  - If you choose to use `BindableKit` for reactive binding, expose only its read-only contracts (`IReadOnlyBindableProperty<T>`, `IReadOnlyBindableList<T>`, `IReadOnlyBindableDictionary<K, V>`). Never expose mutable `BindableProperty<T>`, `List<T>`, or `Dictionary<K, V>` on `IReadOnly*Model`.
- **Service (`AbstractService`)**:
  - Owns all use-case logic, rule validation, and writes to Models via `GetModel<T>()`.
  - Override `public override void Init()` / `Deinit()` for lifecycle hooks.
- **View (`StellarView` or `StellarUIPanel`)**:
  - Exposes `public override IReadOnlyArchitecture Architecture => MyApp.Interface;`.
  - Reads state via `this.GetReadOnlyModel<IReadOnlyXModel>()` and dispatches actions via `this.GetService<XService>()`.
  - Never accesses mutable Models directly. Always unregister subscriptions in `OnUnbind()` (or `RegisterCleanup(...)` when using `StellarUIPanel`).
  - Do not introduce an extra Command layer unless the user explicitly asks for one.

## 3. Golden Path Startup (`StellarBootstrapBase`)

Prefer inheriting `StellarBootstrapBase` (`Assets/StellarFramework/Runtime/Core/Architecture/StellarBootstrapBase.cs`) instead of scattering initialization across random `Awake`/`Start` scripts. It enforces a 5-stage startup sequence with failure interception and idempotent shutdown:

1. `OnConfigureLogging()` — configure `LogKit` levels, channels, or `RollingFileLogSink`.
2. `OnConfigureServices()` — configure `SettingsKit.QuickStart()`, `SaveKit.RegisterSimple(...)`, `HttpKit`, `AudioKit`, etc.
3. `OnInitializeResources()` (`IEnumerator`) — initialize `ResKit` backend and optional content/code hot update.
4. `OnCreateAndInitArchitecture()` — instantiate/init `Architecture<T>` and return it as `IDisposable` so the base class disposes it on quit/destroy.
5. `OnGameReady()` (`IEnumerator`) — open the first UI panel or transition into the main scene.

Override `OnBootstrapFailed(string stageName, Exception exception)` for user-facing fallback handling and `OnShutdown()` for custom teardown prior to Architecture disposal.

## 4. Choosing Scenario Presets

When choosing Kits from `KitDistributionCatalog.json`, prefer the 3 official scenario presets before hand-picking individual profiles:

- `preset.starter`: Indie / GameJam / rapid prototype (Core MSV, EventKit, BindableKit, PoolKit, TimeKit, FSMKit, ActionKit, LogKit, SaveKit, SettingsKit, AudioKit, Resources).
- `preset.standard-game`: Commercial single-player & mid/large games (Starter + UIKit, UIAdaptationKit, LocalizationKit, ConfigKit, HttpKit, Addressables).
- `preset.online-hotupdate`: Live-ops & hot-update games (Standard Game + YooAsset content update + HybridCLR code update).

## 5. 2.0 Anti-Hallucination Guardrails

Do **not** generate removed v1 APIs:
- Removed enum-based global event bus → use `GlobalTypeEvent` in `EventKit`.
- Removed heavy visual node `ActionEngine` → use `UniActionChain` in `ActionKit`.
- Removed `ResKit.RegisterCustomLoader` / `RegisterLoaderFactory` → use `ResKit.RegisterLoader` / `ResKit.UnregisterLoader`.
- Removed standalone `HybridCLRKit` → use `ResKit.CodeUpdate.HybridCLR` (`IResCodeUpdateProvider`).
- Removed legacy catalog aliases `uikit.adaptation` / `uikit.adaptation.tools` → use `uiadaptation.core` / `uiadaptation.tools`.

## 6. Bundled Automation Scripts (`scripts/*.py`, Python 3 Stdlib Only)

When Python 3 is available, prefer running these deterministic control scripts instead of hand-writing boilerplate or scanning files manually:

- **Inspect installed Kits & UPM state**:
  `python .agents/skills/stellarframework-core/scripts/inspect_project.py --project-root .`
- **Scaffold compliant 2.0 MSV / Panel / SubView / ConfigTable / Bootstrap**:
  `python .agents/skills/stellarframework-core/scripts/scaffold_module.py --kind msv --name Inventory --namespace MyGame.Inventory --out Assets/_Project/Scripts/Inventory`
  (`--kind` supports `msv`, `panel`, `subview`, `config`, `bootstrap`)
- **Audit business code for MSV leaks, ResKit bypasses, `async void`, and removed v1 APIs**:
  `python .agents/skills/stellarframework-core/scripts/audit_framework_usage.py --project-root .`
