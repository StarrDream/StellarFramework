# LogKit & PerformanceUtil Guide / 日志与性能诊断说明文档

## 中文

### 定位与依赖

`LogKit`、`RollingFileLogSink`、`LogViewer` 和 `PerformanceUtil` 位于命名空间 `StellarFramework`（程序集 `StellarFramework.LogKit`，零框架依赖），提供分级日志、按模块 Channel 过滤、滚动文件落盘、开发期断言、实机浮窗日志和轻量性能辅助。

### 日志级别与编译裁剪规则

| API | 编译条件 | 运行期过滤 |
| --- | --- | --- |
| `LogKit.Log(...)` / `LogKit.LogWarning(...)` | `[Conditional("ENABLE_LOG")]`（未定义宏时调用被移除） | 受 `MinimumLevel` / Channel 级别控制 |
| `LogKit.LogChannel(LogLevel, channel, msg)` | 始终编译 | 受 `MinimumLevel` / Channel 级别控制（`Error` 另受 `LogErrorEnabled` 控制） |
| `LogKit.LogError(...)` | 始终编译 | 受 `LogErrorEnabled` + `MinimumLevel` / Channel 级别控制 |
| `LogKit.LogException(Exception)` | 始终编译 | 始终输出并派发至所有 `ILogSink` |
| `LogKit.Assert` / `LogKit.AssertNotNull` | `UNITY_EDITOR` 或 `DEVELOPMENT_BUILD` | 仅开发期诊断；`UNITY_EDITOR` 下失败抛 `InvalidOperationException` |

`LogLevel` 枚举值：`Verbose` < `Info` < `Warning` < `Error` < `None`。

### 分级过滤、Channel 与文件落盘

```csharp
using StellarFramework;

public class LoggingSetup
{
    public void InitLogging()
    {
        // 1) 全局与按模块 Channel 过滤（Channel 规则优先于 MinimumLevel，大小写不敏感）
        LogKit.MinimumLevel = LogLevel.Warning;
        LogKit.SetChannelLevel("Network", LogLevel.Info);
        LogKit.SetChannelLevel("Combat", LogLevel.Verbose);

        // 2) 开启真机滚动文件日志（默认目录 Application.persistentDataPath/Logs）
        RollingFileLogSink sink = LogKit.EnableFileLogging(
            directory: null,
            baseFileName: "stellar-runtime.log",
            maxFileBytes: 2 * 1024 * 1024,
            maxRetainedFiles: 5,
            autoFlushAll: false
        );

        // 3) 输出结构化 Channel 日志（不依赖 ENABLE_LOG 宏，适合真机动态诊断）
        LogKit.LogChannel(LogLevel.Info, "Network", "Session established.");

        // 4) 常规日志（需启用 ENABLE_LOG 宏）；传 this 时自动以类名作为 Channel
        LogKit.Log(this, "Initialized");
        LogKit.LogWarning("Cache near limit");
        LogKit.LogError("Unexpected response");

        // 5) 安全读取当前正在写入的日志（内部使用 FileShare.ReadWrite）
        string latestContent = sink.ReadLogFile();
        string[] allFiles = sink.GetLogFiles();
    }

    public void ShutdownLogging()
    {
        LogKit.ClearChannelLevels();
        LogKit.DisableFileLogging();
    }
}
```

### 自定义 ILogger 与 ILogSink

- `LogKit.SetLogger(ILogger logger)`：替换底层默认 `UnityLogger`（如接入第三方日志管线或单元测试拦截）。
- `LogKit.AddSink(ILogSink sink)` / `LogKit.RemoveSink(sink)` / `LogKit.ClearSinks()`：挂载额外的输出槽（文件、远端上报、环形缓冲等）。单个 Sink 抛异常会被隔离，不会反向击穿业务主流程。
- 运行期防错辅助：`LogKit.AssertAndLog(condition, msg)` 在 Release 下仍会记录 `LogError` 并返回 `false`；`LogKit.ErrorAndReturnFalse(msg)` 用于简化 `Try*` 返回路径。

### 实机日志浮窗（LogViewer）

`LogViewer` 仅在定义了 `ENABLE_LOG` 宏时编译，场景加载后自动创建 `[Stellar_LogViewer]`（`DontDestroyOnLoad`），提供：

- 日志滚动查看、关键字搜索、普通/警告/错误开关过滤（最多保留 500 条）。
- 设备硬件信息与 Unity Reserved / Allocated / Mono 托管堆实时监控页签。
- 未定义 `ENABLE_LOG` 时整个类被剔除，Release 包零开销。

### 性能辅助（PerformanceUtil）

`PerformanceUtil` 用于开发期快速排查，不替代 Unity Profiler：

```csharp
using StellarFramework;

// 1) 同步耗时测量（仅 UNITY_EDITOR / DEVELOPMENT_BUILD 生效，不会吞掉 action 异常）
PerformanceUtil.MeasureExecutionTime(() => BuildNavCache(), "BuildNavCache");

// 2) 输出内存快照（通过 LogKit.Log 打印，需 ENABLE_LOG）
PerformanceUtil.LogMemoryUsage();

// 3) 强制完整 GC + Resources.UnloadUnusedAssets（会造成主线程停顿，仅在 Loading / 切场景调用）
PerformanceUtil.ForceGarbageCollection();
```

### 生命周期与注意事项

- `LogKit.EnableFileLogging` 启动的默认 `RollingFileLogSink` 会在 `Application.quitting` 时自动调用 `DisableFileLogging()` 刷盘并释放；自定义 `AddSink` 的输出槽需由调用方自行 `RemoveSink` 并 `Dispose()`。
- `RollingFileLogSink` 对 `Warning`、`Error` 和 `Exception` 默认立即 `Flush()`，降低崩溃前丢失关键日志的概率；超过 `MaxFileBytes` 时滚动为 `.1`、`.2`... 并清理超出 `MaxRetainedFiles` 的旧文件。
- 不要把 `LogKit.Assert` 当作 Release 业务守卫；生产环境请使用显式 `if` + `LogKit.LogError` + `return`（或 `LogKit.AssertAndLog`）。
- 切勿在日志消息中打印用户 Token、密钥或敏感 PII 数据，尤其是开启文件落盘时。

---

## English

### Overview & Dependencies

`LogKit`, `RollingFileLogSink`, `LogViewer`, and `PerformanceUtil` live in namespace `StellarFramework` (assembly `StellarFramework.LogKit`, zero framework dependencies). They provide leveled logging, per-channel filtering, rolling file output, dev assertions, an in-app log overlay, and lightweight profiling helpers.

### Levels & Compilation Rules

| API | Conditional Compilation | Runtime Filtering |
| --- | --- | --- |
| `LogKit.Log(...)` / `LogKit.LogWarning(...)` | `[Conditional("ENABLE_LOG")]` (stripped when undefined) | Filtered by `MinimumLevel` / channel level |
| `LogKit.LogChannel(LogLevel, channel, msg)` | Always compiled | Filtered by `MinimumLevel` / channel level (`Error` also checks `LogErrorEnabled`) |
| `LogKit.LogError(...)` | Always compiled | Filtered by `LogErrorEnabled` + `MinimumLevel` / channel level |
| `LogKit.LogException(Exception)` | Always compiled | Always logged and dispatched to all `ILogSink`s |
| `LogKit.Assert` / `LogKit.AssertNotNull` | `UNITY_EDITOR` or `DEVELOPMENT_BUILD` | Dev diagnostics only; throws `InvalidOperationException` in `UNITY_EDITOR` |

`LogLevel` order: `Verbose` < `Info` < `Warning` < `Error` < `None`.

### Filtering, Channels & Rolling File Logging

```csharp
using StellarFramework;

public class LoggingSetup
{
    public void InitLogging()
    {
        // 1) Global and per-channel filtering (channel overrides MinimumLevel, case-insensitive)
        LogKit.MinimumLevel = LogLevel.Warning;
        LogKit.SetChannelLevel("Network", LogLevel.Info);
        LogKit.SetChannelLevel("Combat", LogLevel.Verbose);

        // 2) Enable rolling device file logs (defaults to Application.persistentDataPath/Logs)
        RollingFileLogSink sink = LogKit.EnableFileLogging(
            directory: null,
            baseFileName: "stellar-runtime.log",
            maxFileBytes: 2 * 1024 * 1024,
            maxRetainedFiles: 5,
            autoFlushAll: false
        );

        // 3) Structured channel logging (not stripped by ENABLE_LOG; ideal for device diagnostics)
        LogKit.LogChannel(LogLevel.Info, "Network", "Session established.");

        // 4) Standard logs (requires ENABLE_LOG); passing `this` uses the type name as channel
        LogKit.Log(this, "Initialized");
        LogKit.LogWarning("Cache near limit");
        LogKit.LogError("Unexpected response");

        // 5) Safely read active log files (uses FileShare.ReadWrite)
        string latestContent = sink.ReadLogFile();
        string[] allFiles = sink.GetLogFiles();
    }

    public void ShutdownLogging()
    {
        LogKit.ClearChannelLevels();
        LogKit.DisableFileLogging();
    }
}
```

### Custom ILogger & ILogSink

- `LogKit.SetLogger(ILogger logger)`: replaces the default `UnityLogger` (useful for custom pipelines or unit test capture).
- `LogKit.AddSink(ILogSink sink)` / `LogKit.RemoveSink(sink)` / `LogKit.ClearSinks()`: attach extra sinks (file, remote telemetry, ring buffer). Exceptions thrown inside a sink are caught so they never break gameplay code.
- Guard helpers: `LogKit.AssertAndLog(condition, msg)` always logs an error and returns `false` in Release (plus asserts in Editor/Dev); `LogKit.ErrorAndReturnFalse(msg)` streamlines `Try*` error branches.

### In-App Overlay (`LogViewer`)

Compiled only when `ENABLE_LOG` is defined. Automatically spawns `[Stellar_LogViewer]` (`DontDestroyOnLoad`) after scene load, providing:

- Scrollable log view with keyword search and Info/Warning/Error toggles (keeps last 500 entries).
- Live memory (Unity Reserved / Allocated / Mono Heap) and hardware specs tab.
- Zero runtime overhead in Release builds without `ENABLE_LOG`.

### Performance Helpers (`PerformanceUtil`)

Lightweight helpers for development diagnostics (not a replacement for Unity Profiler):

```csharp
using StellarFramework;

// 1) Synchronous timing (UNITY_EDITOR / DEVELOPMENT_BUILD only; does not swallow exceptions)
PerformanceUtil.MeasureExecutionTime(() => BuildNavCache(), "BuildNavCache");

// 2) Print memory snapshot (uses LogKit.Log; requires ENABLE_LOG)
PerformanceUtil.LogMemoryUsage();

// 3) Full GC + Resources.UnloadUnusedAssets (causes main-thread hitch; use on loading screens only)
PerformanceUtil.ForceGarbageCollection();
```

### Lifecycle & Pitfalls

- The default `RollingFileLogSink` created by `EnableFileLogging` is automatically flushed and disposed on `Application.quitting`. Sinks added manually via `AddSink` must be removed and disposed by the caller.
- `RollingFileLogSink` flushes immediately on `Warning`, `Error`, and `Exception` to reduce data loss before crashes, rotating `.1`, `.2`, ... once `MaxFileBytes` is reached and pruning beyond `MaxRetainedFiles`.
- Never rely on `LogKit.Assert` as a Release runtime guard; use explicit `if` + `LogKit.LogError` + `return` (or `LogKit.AssertAndLog`).
- Never log auth tokens, secrets, or sensitive PII, especially when file logging is enabled.
