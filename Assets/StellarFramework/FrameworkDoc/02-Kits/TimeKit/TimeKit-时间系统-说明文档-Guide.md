# TimeKit Guide / 时间系统说明文档

## 中文

### 定位与依赖

`TimeKit` 是游戏世界统一时钟与高性能定时调度器（命名空间 `StellarFramework`，程序集 `StellarFramework.TimeKit`，仅依赖 `StellarFramework.LogKit`）。

- **唯一时间真值**：`long TimeKit.Tick`（`1 Tick = 1 游戏毫秒`）。`GameDateTime` 仅是由 `Tick` 与 `GameCalendarSettings` 换算出的视图。
- **独立于 `Time.timeScale`**：内部由 `TimeKitDriver`（场景加载前自动创建 `DontDestroyOnLoad`）基于 `Time.unscaledDeltaTime` 驱动，受 `TimeKit.TimeScale` 与 `TimeKit.Pause()` / `Resume()` 控制。
- **高性能调度**：底层使用 Slot Pool + Indexed MinHeap，句柄 `TimerHandle` 包含 `Id + Version`，彻底防止旧句柄误取消复用槽位；支持 `ITimeEventReceiver` 零闭包调度。

### 配置与时钟控制

```csharp
using StellarFramework;

public class WorldClockSetup
{
    public void Setup()
    {
        // Configure 仅允许在 ActiveTimerCount == 0 时调用，并会将时钟重置到 Tick 0
        var settings = new TimeKitSettings
        {
            InitialTimerCapacity = 512,
            MaxCallbacksPerUpdate = 4096,
            DefaultTimeScale = 1.0,
            Calendar = new GameCalendarSettings(daysPerWeek: 7, daysPerMonth: 30, monthsPerYear: 12)
        };
        TimeKit.Configure(settings);

        // 大规模模拟前可预留 Slot 容量
        TimeKit.Reserve(2048);

        // 暂停、恢复与倍速控制
        TimeKit.TimeScale = 2.0;
        TimeKit.Pause();
        TimeKit.Resume();

        // 读取当前 Tick 与日期视图
        long tick = TimeKit.Tick;
        GameDateTime now = TimeKit.Now; // Y1 M01 D01 00:00:00.000
    }
}
```

### 定时调度与取消

`TimeKit` 提供三类调度 API，均返回 `TimerHandle`：

1. **相对延迟单次**：`ScheduleAfter(GameDuration delay, Action | Action<TimeTriggerContext> | (ITimeEventReceiver, int eventId))`。
2. **绝对时刻单次**：`ScheduleAt(long triggerTick, Action | Action<TimeTriggerContext>)`、`ScheduleAt(GameDateTime dateTime, Action)`。
3. **固定周期重复**：`ScheduleEvery(GameDuration interval, Action | Action<TimeTriggerContext> | (ITimeEventReceiver, int eventId), TimerCatchUpPolicy catchUpPolicy = TimerCatchUpPolicy.Latest, int repeatCount = -1)`（`repeatCount = -1` 表示无限循环，`> 0` 表示有限次数）。

```csharp
using StellarFramework;
using UnityEngine;

public class CropSystem : ITimeEventReceiver
{
    private const int EventHarvestReady = 1;
    private TimerHandle _weatherHandle;
    private TimerHandle _cropHandle;

    public void StartTimers()
    {
        // 1) 相对延迟回调
        TimeKit.ScheduleAfter(GameDuration.Seconds(10), () => Debug.Log("Buff expired"));

        // 2) 绝对日期回调
        TimeKit.ScheduleAt(new GameDateTime(1, 1, 2, hour: 6), () => Debug.Log("Day 2 sunrise"));

        // 3) 周期回调（带上下文与追赶策略）
        _weatherHandle = TimeKit.ScheduleEvery(
            GameDuration.Minutes(30),
            ctx => Debug.Log($"Tick={ctx.CurrentTick}, Elapsed={ctx.ElapsedCount}, CatchUp={ctx.IsCatchUp}"),
            catchUpPolicy: TimerCatchUpPolicy.Latest,
            repeatCount: -1
        );

        // 4) 高规模零闭包 Receiver 调度
        _cropHandle = TimeKit.ScheduleAfter(GameDuration.Hours(4), this, EventHarvestReady);
    }

    public void OnTimeEvent(int eventId, in TimeTriggerContext context)
    {
        if (eventId == EventHarvestReady)
        {
            Debug.Log($"Crop ready at tick {context.CurrentTick}");
        }
    }

    public void StopTimers()
    {
        _weatherHandle.Cancel();
        TimeKit.Cancel(_cropHandle);
    }
}
```

### 追赶策略（TimerCatchUpPolicy）

当调用 `AddTime` / `SetTime` 或长帧跨越多个周期时，周期 Timer 按策略执行：

| 策略 | 行为 |
| --- | --- |
| `All` | 逐次执行全部遗漏周期（受每帧 `MaxCallbacksPerUpdate` 预算限制） |
| `Once` | 仅执行一次，并从当前时间重新起算下一周期 |
| `Latest`（默认） | 将遗漏周期合并为一次回调（`TimeTriggerContext.ElapsedCount` 记录跨越次数），并保持原周期网格对齐 |
| `Skip` | 跳过遗漏周期，直接推进到当前时间之后的下一周期 |

### 快进、读档重置与诊断

```csharp
// 快进时间（立即在当前调用内按 MaxCallbacksPerUpdate 预算处理到期 Timer）
TimeKit.AddTime(GameDuration.Hours(2));

// 仅允许向前设置到未来日期；若时间早于当前 Tick 会报错返回 false
TimeKit.SetTime(new GameDateTime(1, 1, 3, hour: 8));

// 读档或回退时间：重置时钟并清空所有活动 Timer（现有 TimerHandle 全部失效）
TimeKit.Reset(new GameDateTime(1, 1, 1, hour: 6));

// 显式排空到期积压（如离线结算或单元测试）
int executed = TimeKit.ProcessDueNow(maxCallbacks: 1024);

// 低成本诊断快照与换算
TimeKitDiagnosticsSnapshot diag = TimeKit.GetDiagnostics();
long targetTick = TimeKit.ToTick(new GameDateTime(1, 2, 1));
GameDateTime date = TimeKit.ToDateTime(targetTick);
```

### 生命周期与注意事项

- **与 `ActionKit` 区分职责**：UI 缓动、短演出请用 `ActionKit`；需要暂停/倍速/快进/存档一致性的玩法与模拟逻辑使用 `TimeKit`。
- **不会同步执行已过期任务**：向 `ScheduleAt` 传入过去或当前 Tick 时，任务会在下一次调度推进/处理周期触发，不会在 `ScheduleAt` 调用栈内同步回调。
- **句柄及时取消**：宿主对象销毁或系统 `Deinit` 时必须取消其持有的 `TimerHandle`；切场景/换账号整盘重置可调用 `TimeKit.ClearAllTimers()` 或 `TimeKit.Reset(...)`。
- **`Configure` 调用时机**：存在任意活动 Timer 时 `TimeKit.Configure` 会拒绝执行并返回 `false`，应在启动初期或 `ClearAllTimers()` 之后配置。

---

## English

### Overview & Dependencies

`TimeKit` is the unified game-world clock and high-performance timer scheduler (namespace `StellarFramework`, assembly `StellarFramework.TimeKit`, depends only on `StellarFramework.LogKit`).

- **Single source of truth**: `long TimeKit.Tick` (`1 Tick = 1 game millisecond`). `GameDateTime` is a calendar view derived from `Tick` and `GameCalendarSettings`.
- **Decoupled from `Time.timeScale`**: driven by `TimeKitDriver` (auto-created `DontDestroyOnLoad` before scene load) using `Time.unscaledDeltaTime`, controlled via `TimeKit.TimeScale` and `TimeKit.Pause()` / `Resume()`.
- **High-scale scheduling**: backed by a slot pool + indexed min-heap. `TimerHandle` combines `Id + Version` to prevent stale-handle cancellation bugs, and `ITimeEventReceiver` supports zero-closure dispatch.

### Configuration & Clock Control

```csharp
using StellarFramework;

public class WorldClockSetup
{
    public void Setup()
    {
        // Configure is only allowed when ActiveTimerCount == 0; resets clock to Tick 0
        var settings = new TimeKitSettings
        {
            InitialTimerCapacity = 512,
            MaxCallbacksPerUpdate = 4096,
            DefaultTimeScale = 1.0,
            Calendar = new GameCalendarSettings(daysPerWeek: 7, daysPerMonth: 30, monthsPerYear: 12)
        };
        TimeKit.Configure(settings);

        // Pre-allocate timer slots before large simulations
        TimeKit.Reserve(2048);

        // Scale, pause, and resume
        TimeKit.TimeScale = 2.0;
        TimeKit.Pause();
        TimeKit.Resume();

        // Inspect clock state
        long tick = TimeKit.Tick;
        GameDateTime now = TimeKit.Now; // Y1 M01 D01 00:00:00.000
    }
}
```

### Scheduling & Cancellation

All scheduling APIs return a `TimerHandle`:

1. **Relative one-shot**: `ScheduleAfter(GameDuration delay, Action | Action<TimeTriggerContext> | (ITimeEventReceiver, int eventId))`.
2. **Absolute one-shot**: `ScheduleAt(long triggerTick, Action | Action<TimeTriggerContext>)`, `ScheduleAt(GameDateTime dateTime, Action)`.
3. **Recurring**: `ScheduleEvery(GameDuration interval, Action | Action<TimeTriggerContext> | (ITimeEventReceiver, int eventId), TimerCatchUpPolicy catchUpPolicy = TimerCatchUpPolicy.Latest, int repeatCount = -1)` (`-1` = infinite, `> 0` = finite count).

```csharp
using StellarFramework;
using UnityEngine;

public class CropSystem : ITimeEventReceiver
{
    private const int EventHarvestReady = 1;
    private TimerHandle _weatherHandle;
    private TimerHandle _cropHandle;

    public void StartTimers()
    {
        // 1) Relative one-shot
        TimeKit.ScheduleAfter(GameDuration.Seconds(10), () => Debug.Log("Buff expired"));

        // 2) Absolute calendar one-shot
        TimeKit.ScheduleAt(new GameDateTime(1, 1, 2, hour: 6), () => Debug.Log("Day 2 sunrise"));

        // 3) Recurring timer with context & catch-up policy
        _weatherHandle = TimeKit.ScheduleEvery(
            GameDuration.Minutes(30),
            ctx => Debug.Log($"Tick={ctx.CurrentTick}, Elapsed={ctx.ElapsedCount}, CatchUp={ctx.IsCatchUp}"),
            catchUpPolicy: TimerCatchUpPolicy.Latest,
            repeatCount: -1
        );

        // 4) Zero-closure high-scale receiver
        _cropHandle = TimeKit.ScheduleAfter(GameDuration.Hours(4), this, EventHarvestReady);
    }

    public void OnTimeEvent(int eventId, in TimeTriggerContext context)
    {
        if (eventId == EventHarvestReady)
        {
            Debug.Log($"Crop ready at tick {context.CurrentTick}");
        }
    }

    public void StopTimers()
    {
        _weatherHandle.Cancel();
        TimeKit.Cancel(_cropHandle);
    }
}
```

### Catch-Up Policies (`TimerCatchUpPolicy`)

Controls recurring timers when `AddTime`, `SetTime`, or long frames skip across multiple intervals:

| Policy | Behavior |
| --- | --- |
| `All` | Fires every missed interval sequentially (bounded by `MaxCallbacksPerUpdate` per update) |
| `Once` | Fires once and reschedules the next interval from the current tick |
| `Latest` (default) | Coalesces missed intervals into one callback (`TimeTriggerContext.ElapsedCount` reports count) while keeping grid alignment |
| `Skip` | Skips missed intervals and advances directly to the next future interval |

### Fast-Forward, Save Restore & Diagnostics

```csharp
// Advance time forward and process due timers up to MaxCallbacksPerUpdate
TimeKit.AddTime(GameDuration.Hours(2));

// Forward-only date jump; logs error and returns false if earlier than current Tick
TimeKit.SetTime(new GameDateTime(1, 1, 3, hour: 8));

// Load save / rewind time: resets clock and clears all active timers (invalidates existing handles)
TimeKit.Reset(new GameDateTime(1, 1, 1, hour: 6));

// Drain due backlog explicitly (offline settlement or tests)
int executed = TimeKit.ProcessDueNow(maxCallbacks: 1024);

// Lightweight diagnostics and conversions
TimeKitDiagnosticsSnapshot diag = TimeKit.GetDiagnostics();
long targetTick = TimeKit.ToTick(new GameDateTime(1, 2, 1));
GameDateTime date = TimeKit.ToDateTime(targetTick);
```

### Lifecycle & Pitfalls

- **Boundary with `ActionKit`**: use `ActionKit` for short UI/VFX flows; use `TimeKit` for gameplay/simulation timers that need pause, world time scale, fast-forward, or save restoration.
- **No synchronous trigger inside `ScheduleAt`**: scheduling a past or current tick will fire on the next processing step, never inline during `ScheduleAt`.
- **Cancel handles on owner teardown**: always cancel owned `TimerHandle`s when objects destroy or services `Deinit()`; call `TimeKit.ClearAllTimers()` or `TimeKit.Reset(...)` on full session resets.
- **When to call `Configure`**: `TimeKit.Configure` fails and returns `false` if any active timer exists; configure at startup or after `ClearAllTimers()`.
