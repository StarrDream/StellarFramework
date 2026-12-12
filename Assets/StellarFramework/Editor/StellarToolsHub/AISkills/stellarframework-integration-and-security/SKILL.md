---
name: stellarframework-integration-and-security
description: Use when orchestrating multiple StellarFramework Kits together (UIKit+ResKit, SettingsKit+AudioKit/LocalizationKit, Account Switch teardown, HotUpdate+Config reload) or auditing commercial security risks (tokens, TLS, SHA256, PII logs, save paths, asmdef boundaries).
---

# StellarFramework 2.0 Cross-Kit Integration & Commercial Security

Follow this skill whenever connecting multiple Kits together or reviewing a project for production security and lifecycle safety.

## 1. Official Cross-Kit Linkage Matrix (Strict Directionality)

Never create direct cross-Kit references inside Kit cores. Always connect Kits via **official Adapter packages** or **Application-level Services / Bootstrap**:

| Linkage | Official Adapter / Wiring Pattern | Forbidden Shortcut |
| --- | --- | --- |
| **UIKit ↔ ResKit** | `uikit.reskit`: `UIKit.Instance.Configure(new ResKitUILoadStrategy(UIKitSettings.LoadOrCreateDefault()))` before `InitAsync()` | Calling `Resources.Load` inside panel scripts |
| **UIKit ↔ MSV / BindableKit / EventKit** | Inherit `StellarUIPanel`; read `IReadOnly*Model` in `OnBind()`; wrap every `IUnRegister.UnRegister` & `ResScope` in `RegisterCleanup(...)` | Calling mutable `GetModel<T>()` or leaving subscriptions unbound on close |
| **UIKit ↔ UIAdaptationKit** | Place interactive HUDs under `UIRoot`'s `SafeAreaRoot` (`PanelLayoutRegion.SafeArea`); configure `UIAdaptationProfile` | Hardcoding `Screen.width` or `SystemInfo.deviceModel` pixel offsets |
| **AudioKit ↔ ResKit** | `audiokit.reskit`: inject ResKit `IAudioLoader` into `AudioKit.Init(loader)` | Loading `AudioClip` via raw `Resources.Load` when using YooAsset/AB |
| **SettingsKit ↔ AudioKit** | `settingskit.audiokit`: install audio settings page provider so sliders drive `AudioKit` channels & persist cleanly | Writing volume directly to `PlayerPrefs` outside `SettingsKit` |
| **SettingsKit ↔ LocalizationKit** | `localizationkit.settings`: persist selected locale through `SettingsKit` | Hardcoding fallback language in individual UI scripts |
| **LocalizationKit (Images) ↔ ResKit** | Offline: `LocalizedImageView` + `LocalizationSpriteCatalogAsset`; Hot-updatable (`localizationkit.reskit`): `ResKitLocalizedImageView` (text-table asset path or `{locale}/{key}` template with automatic `ResScope` swap/release) | Loading localized sprites via raw `Resources.Load` without releasing old locale handles |
| **SaveKit ↔ MSV Model** | Register `SaveKit.RegisterSimple` / `SaveSection<T>` in `Bootstrap` / `PersistenceService`, reading & restoring via Service methods | Calling `SaveKit.SaveAsync` directly inside `MonoBehaviour` UI buttons without Service validation |
| **ConfigKit ↔ ResKit / HotUpdate** | `configkit.reskit`: call `ResKitConfigTextSource.InstallAsDefault(customLoaderKey, pathResolver, preferPersistentOverride)` → `JsonConfigTableLoader` → `ConfigTables.ReloadAllAsync()` after content hot update | Hardcoding absolute paths or leaving stale tables cached across hot-update reload |
| **HotUpdate (YooAsset) ↔ CodeUpdate (HybridCLR)** | 1) `IResContentUpdateProvider.UpdateAsync` → 2) `ResKit.CreateCustomScope` → 3) `IResCodeUpdateProvider` → 4) `ConfigTables.ReloadAllAsync()` → 5) Init Gameplay `Architecture<T>` | Loading HybridCLR DLL from a different content version than `HotUpdateManifest.json` & AOT metadata |

## 2. Account Switch / Logout Deterministic Teardown Order

When a player logs out or switches accounts (Account A → Account B), execute teardown in **exact order** to prevent cross-account token leakage, dirty save overwrites, or ghost UI callbacks:

1. **Network First**: `HttpKit.Logout()` — cancels all in-flight Account A requests, clears token/scope, and bumps `_sessionEpoch` so any late Account A 401 refresh interceptor is CAS-rejected by `TryRefreshAuthToken`.
2. **Persistence**: Flush/close Account A's `SaveKit` slot (never write Account A memory state into Account B's slot; use per-account slot IDs like `acc_<hash>_main`).
3. **UI & Pools**: `UIKit.ClearStack()` + close active panels + `PoolKit.ClearAllPrefabPools()` + `AudioKit.StopAllSounds()`.
4. **Architecture & Events**: Dispose Gameplay `Architecture<T>` (`app.Dispose()`) and clear stale global listeners (`GlobalTypeEvent.ClearAll()`).
5. **Re-Enter for Account B**: Call `HttpKit.SetAuthContext("account:" + accountB, tokenB)` → re-init `Architecture<T>` → load Account B save/profile → open Lobby panel.

## 3. Commercial Security Guardrails

1. **Credential & Header Injection Protection**:
   - Never hardcode API keys, Bearer tokens, or signing secrets in C# source or `Resources/` assets.
   - Always validate runtime tokens via `HttpKit.IsValidAuthToken(token)` (blocks `\r`/`\n` header injection).
   - Never log raw `Authorization` headers, tokens, passwords, or PII via `LogKit` / `Debug.Log` (especially when `RollingFileLogSink` writes logs to device disk!).
2. **Transport Security (TLS / HTTPS)**:
   - Production endpoints must use `https://`. Plain `http://` and `file:///` are strictly restricted to localhost/Editor smoke tests.
3. **Hot-Update Integrity**:
   - Never disable `HotUpdateManifest` DLL SHA256 verification in Release builds.
   - Always publish `HotUpdateManifest.json`, `HotUpdate.dll.bytes`, and all AOT metadata together in one atomic content version.
4. **Save Integrity & Path Traversal**:
   - Never pass unsanitized user/network strings into `SaveKit` slot IDs or file paths (reject `..`, `/`, `\`). Rely on `SaveKit` atomic write + backup + checksum recovery.
5. **Assembly & Build Boundary Hygiene**:
   - Runtime `.asmdef` must NEVER reference Editor or Test assemblies.
   - Keep `com.besty.unity-skills` and `com.unity.test-framework` out of consumer shipping `Packages/manifest.json`.
   - Pin all Git UPM dependencies to immutable tags or commit hashes (never floating `#main`).

## 4. Automated Security & Integration Auditor (`scripts/security_and_integration_audit.py`)

Run before committing or releasing:
`python .agents/skills/stellarframework-integration-and-security/scripts/security_and_integration_audit.py --project-root .`
