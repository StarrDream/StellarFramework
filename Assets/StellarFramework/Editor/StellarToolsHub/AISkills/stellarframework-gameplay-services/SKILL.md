---
name: stellarframework-gameplay-services
description: Use when integrating or reviewing HttpKit, AudioKit, PoolKit, SaveKit, SettingsKit, ConfigKit, LogKit, EventKit, ActionKit, FSMKit, or TimeKit in a Unity project using StellarFramework 2.0.
---

# StellarFramework 2.0 Commercial Gameplay & Infrastructure Kits

Follow this skill when using the runtime service Kits shipped in StellarFramework 2.0.

## 1. HttpKit 2.0 (Network, Interceptors, Retries & Account Isolation)

- **Base URL & Defaults**: Configure `HttpKit.BaseUrl` and `HttpKit.DefaultHeaders` once at startup so callers can pass relative paths (`/v1/profile`).
- **Interceptors & Retries**:
  - Register cross-cutting auth/logging/signing hooks via `HttpKit.AddInterceptor(IHttpInterceptor)` (`OnBeforeSendAsync` / `OnAfterResponseAsync` with `HttpRequestContext.ResendAsync`).
  - Configure transient failure backoff via `HttpRetryPolicy` (`MaxRetries`, `BaseDelaySeconds`, `MaxDelaySeconds`, `JitterRatio`, `RetryOnStatusCodes`).
  - Inspect `HttpResponse.errorKind` (`HttpErrorKind`: `None`, `ProtocolError`, `ConnectionError`, `Timeout`, `Cancelled`, `SessionChanged`, `InvalidRequest`).
- **Binary & Resumable File Downloads**:
  - Use `HttpKit.SendBytesAsync` for binary payloads (`HttpResponse.responseBytes`).
  - Use `HttpKit.DownloadFileAsync` for atomic `.tmp` streaming downloads with HTTP `Range` (`206`/`200`) resume support.
- **Account Switching & Token Safety (Critical)**:
  - On login or account switch, always call `HttpKit.SetAuthContext("account:" + accountId, token)` — this increments the monotonic session epoch, binds scope + token atomically, and cancels in-flight requests from the previous account by default.
  - On logout, call `HttpKit.Logout()` to clear credentials, reset scope, bump session epoch, and cancel in-flight requests.
  - In a 401 refresh interceptor, **never** blindly overwrite the global token. Always call `HttpKit.TryRefreshAuthToken(context.RequestScope, newToken)` (CAS-guarded against account switches) and check `context.SessionEpoch` so an old Account A refresh can never overwrite Account B's token or replay Account A's request under Account B.
  - `HttpKit.IsValidAuthToken(token)` rejects empty strings and `\r`/`\n` header-injection characters.
- **Image Downloads**: `HttpImageDownload` supports configurable `MaxTextureCacheCount` / `MaxSpriteCacheCount` LRU limits and `BaseUrl` resolution. Base `httpkit` supports `Texture2D`/`Sprite`; select `httpkit.ugui` for `Image`/`RawImage` helpers.

## 2. AudioKit 2.0

- **Quick mixerless init**: Call `AudioKit.Init(IAudioLoader)` (or pass an `AudioMixer` when group routing is needed). Check `AudioManager.HasInstance` before teardown calls.
- **Playback handles & options**:
  - Play methods return an `AudioHandle` supporting `Stop(fadeOutSeconds)`, `Pause()`, `Resume()`, `SetVolume(v)`, and `SetPitch(p)`.
  - Configure 3D spatial blend/min-max distance, looping SFX, per-clip cooldown (`CooldownSeconds`), and max concurrent instances (`MaxConcurrent`) via `AudioPlayOptions` and `AudioChannel`.
  - Use `AudioKit.PauseAll()`, `AudioKit.ResumeAll()`, `AudioKit.StopAllSounds()`, and `AudioKit.PersistSettingsToPlayerPrefs()` for pause menus and settings persistence.

## 3. PoolKit 2.0

- **C# objects**: `PoolKit.Prewarm<T>(count)`, `PoolKit.SetMaxCount<T>(max)`, `PoolKit.GetCachedCount<T>()`, `PoolKit.Clear<T>()`.
- **Unity Prefabs (2-line workflow)**:
  - `GameObject obj = PoolKit.Spawn(prefab, position, rotation, parent);`
  - `PoolKit.Despawn(obj);`
  - Prewarm / cleanup: `PoolKit.PrewarmPrefab(prefab, count)`, `PoolKit.ClearPrefabPool(prefab)`, `PoolKit.ClearAllPrefabPools()`, or instantiate `GameObjectPool` directly for dedicated pools.

## 4. SaveKit & SettingsKit Ergonomics

- **SaveKit quick start**: Use `SaveKit.RegisterSimple<TData>(sectionId, capture, restore, schemaVersion, serializerId)` for zero-boilerplate save sections; use full `ISaveSection` + `SaveMigration` when multi-version schema migrations are needed.
- **SettingsKit quick start**: Use `SettingsKit.QuickStart(options)` to initialize default player settings storage in one line.

## 5. ConfigKit 2.0

- **Typed tables**: Define rows and index them with `ConfigTable<TKey, TRow>` (Fail-Fast duplicate key checks) registered in `ConfigTableRegistry` / `ConfigTables` with atomic hot-reload support.
- **JSON adapter**: Use `JsonConfigTableLoader` (in `ConfigKit.Json` / Newtonsoft adapter) to keep `ConfigKit.Core` dependency-free.

## 6. LogKit 2.0

- Control verbosity globally with `LogKit.MinimumLevel` (`LogLevel`) and per-module with `LogKit.SetChannelLevel(channel, level)` / `LogKit.LogChannel(LogLevel, channel, message)`.
- Enable persistent rolling device logs via `LogKit.EnableFileLogging(...)` (`RollingFileLogSink` with size rotation, retention cap, and safe concurrent `ReadLogFile()`). Disable cleanly with `LogKit.DisableFileLogging()`.

## 7. EventKit, ActionKit, FSMKit & TimeKit

- **EventKit**: Strongly-typed `GlobalTypeEvent` only (zero asmdef dependencies). Always unsubscribe via returned `IUnRegister` handles; `GlobalTypeEvent.ClearAll()` resets static listeners on full session teardown.
- **ActionKit**: Use `UniActionChain` for lightweight composable sequences/delays/conditions.
- **FSMKit & TimeKit**: Always call `fsm.Clear()` on owner destroy/deinit; prefer `TimeKit` pause/scale-aware timers for gameplay logic.

## 8. Bundled Kit Automation Scripts (`scripts/*.py`, Python 3 Stdlib Only)

- **HttpKit 2.0 inspect / auth-safety audit / 401 interceptor scaffold**:
  `python .agents/skills/stellarframework-gameplay-services/scripts/httpkit_helper.py audit --project-root .`
  `python .agents/skills/stellarframework-gameplay-services/scripts/httpkit_helper.py scaffold --name Game --namespace MyGame.Net --out Assets/_Project/Scripts/Net`
- **SaveKit / SettingsKit / ConfigKit / LogKit inspect / audit / scaffold**:
  `python .agents/skills/stellarframework-gameplay-services/scripts/data_kits_helper.py audit --project-root .`
  `python .agents/skills/stellarframework-gameplay-services/scripts/data_kits_helper.py scaffold --kind config-table --name Item --namespace MyGame.Config --out Assets/_Project/Scripts/Config`
- **AudioKit / PoolKit / FSMKit / TimeKit / ActionKit / EventKit / BindableKit / SingletonKit inspect / audit / scaffold**:
  `python .agents/skills/stellarframework-gameplay-services/scripts/runtime_kits_helper.py audit --project-root .`
  `python .agents/skills/stellarframework-gameplay-services/scripts/runtime_kits_helper.py scaffold --kind fsm --name Enemy --namespace MyGame.AI --out Assets/_Project/Scripts/AI`
