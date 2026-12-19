# EventKit Guide / 事件系统说明文档

## 中文

### 定位与依赖

`EventKit` 是零框架依赖的强类型全局事件总线（命名空间 `StellarFramework.Event`，程序集 `StellarFramework.EventKit`）。

- v2.1.1 仅提供强类型事件总线 `GlobalTypeEvent` 与 `ITypeEvent` 标记接口，不提供字符串 Key 事件，避免拼写错误和装箱开销。
- 事件体优先使用 `readonly struct` / `struct` 实现 `ITypeEvent`，派发与订阅令牌（内部池化）均保持极低 GC。

### 定义与收发事件

```csharp
using StellarFramework.Event;
using UnityEngine;

// 1) 定义强类型值类型事件
public readonly struct EnemyKilledEvent : ITypeEvent
{
    public readonly int EnemyId;
    public readonly int ScoreDelta;

    public EnemyKilledEvent(int enemyId, int scoreDelta)
    {
        EnemyId = enemyId;
        ScoreDelta = scoreDelta;
    }
}

public struct WaveClearedEvent : ITypeEvent { }

// 2) 在 MonoBehaviour 中订阅并绑定生命周期
public class HudScoreView : MonoBehaviour
{
    private void Awake()
    {
        GlobalTypeEvent
            .Register<EnemyKilledEvent>(OnEnemyKilled)
            .UnRegisterWhenGameObjectDestroyed(this);
    }

    private void OnEnable()
    {
        // 适合对象池复用或频繁显隐的节点：SetActive(false) 触发 OnDisable 时自动注销
        GlobalTypeEvent
            .Register<WaveClearedEvent>(OnWaveCleared)
            .UnRegisterWhenDisabled(this);
    }

    private void OnEnemyKilled(EnemyKilledEvent e)
    {
        Debug.Log($"Enemy {e.EnemyId} killed, +{e.ScoreDelta}");
    }

    private void OnWaveCleared(WaveClearedEvent e)
    {
        Debug.Log("Wave cleared");
    }
}

// 3) 同步广播
public static class CombatNotifier
{
    public static void NotifyKill(int enemyId, int score)
    {
        GlobalTypeEvent.Broadcast(new EnemyKilledEvent(enemyId, score));
        GlobalTypeEvent.Broadcast<WaveClearedEvent>(); // 无参版本要求 T : ITypeEvent, new()
    }
}
```

### 注销与清理方式（IUnRegister / RegisterCleanup）

`GlobalTypeEvent.Register<T>` 返回 `IUnRegister`，支持以下收口方式：

1. **手动保存并注销**（纯 C# Service / `StellarView.OnBind` + `OnUnbind`）：
   ```csharp
   private IUnRegister _killHandle;
   _killHandle = GlobalTypeEvent.Register<EnemyKilledEvent>(OnEnemyKilled);
   // 清理时（幂等，可重复调用）：
   _killHandle?.UnRegister();
   _killHandle = null;
   ```
2. **绑定 Unity 生命周期**：
   - `.UnRegisterWhenGameObjectDestroyed(GameObject)` / `.UnRegisterWhenGameObjectDestroyed(MonoBehaviour)`：挂载隐藏组件 `EventUnregisterTrigger`，`OnDestroy` 时自动注销。
   - `.UnRegisterWhenDisabled(MonoBehaviour)`：挂载隐藏组件 `EventUnregisterOnDisableTrigger`，`OnDisable`（`gameObject.SetActive(false)`）时自动注销。
3. **在 `StellarUIPanel` 中配合 `RegisterCleanup`**：
   ```csharp
   public override void OnBind()
   {
       RegisterCleanup(GlobalTypeEvent.Register<EnemyKilledEvent>(OnEnemyKilled).UnRegister);
   }
   ```
4. **自定义注销包装**：纯 C# 模块可返回 `new CustomUnRegister(action)`，同样复用 `IUnRegister` 的生命周期绑定能力。
5. **全局重置**：`GlobalTypeEvent.ClearAll()` 清空所有类型通道的监听（域重载 `SubsystemRegistration` 时自动执行，也适用于单元测试隔离和账号切换大清理）。

### 生命周期与注意事项

- **同步单线程派发**：`Register` 与 `Broadcast` 均不做线程锁同步，请在主线程使用。
- **重复注册拦截**：同一个委托实例重复注册到同一事件类型会被拦截并打印警告，返回空句柄。
- **生命周期绑定仅支持有效场景对象**：对未实例化的 Prefab 资产调用 `UnRegisterWhenGameObjectDestroyed` / `UnRegisterWhenDisabled` 会因 `!gameObject.scene.IsValid()` 失败并立即注销该次订阅。
- **池化对象请用 `UnRegisterWhenDisabled` 或手动注销**：不要在 `OnEnable` 中绑定 `UnRegisterWhenGameObjectDestroyed`，否则每次复用都会重复注册。
- **防止悬空复用**：内部池化 `EventToken` 在 `UnRegister()` 回收前会反向从已绑定的 Trigger 移除自身，不会发生旧宿主销毁误伤新订阅的 use-after-free。

---

## English

### Overview & Dependencies

`EventKit` is a zero-dependency, strongly-typed global event bus (namespace `StellarFramework.Event`, assembly `StellarFramework.EventKit`).

- In v2.1.1, EventKit exposes `GlobalTypeEvent` with the `ITypeEvent` marker interface (no string-keyed events or weak object payloads).
- Prefer `readonly struct` / `struct` event payloads implementing `ITypeEvent` for allocation-free broadcasts; internal registration tokens are pooled.

### Defining, Subscribing & Broadcasting

```csharp
using StellarFramework.Event;
using UnityEngine;

// 1) Define strongly-typed struct events
public readonly struct EnemyKilledEvent : ITypeEvent
{
    public readonly int EnemyId;
    public readonly int ScoreDelta;

    public EnemyKilledEvent(int enemyId, int scoreDelta)
    {
        EnemyId = enemyId;
        ScoreDelta = scoreDelta;
    }
}

public struct WaveClearedEvent : ITypeEvent { }

// 2) Subscribe and bind Unity lifecycle
public class HudScoreView : MonoBehaviour
{
    private void Awake()
    {
        GlobalTypeEvent
            .Register<EnemyKilledEvent>(OnEnemyKilled)
            .UnRegisterWhenGameObjectDestroyed(this);
    }

    private void OnEnable()
    {
        // Ideal for pooled or toggled objects: auto-unregisters on OnDisable / SetActive(false)
        GlobalTypeEvent
            .Register<WaveClearedEvent>(OnWaveCleared)
            .UnRegisterWhenDisabled(this);
    }

    private void OnEnemyKilled(EnemyKilledEvent e)
    {
        Debug.Log($"Enemy {e.EnemyId} killed, +{e.ScoreDelta}");
    }

    private void OnWaveCleared(WaveClearedEvent e)
    {
        Debug.Log("Wave cleared");
    }
}

// 3) Broadcast synchronously
public static class CombatNotifier
{
    public static void NotifyKill(int enemyId, int score)
    {
        GlobalTypeEvent.Broadcast(new EnemyKilledEvent(enemyId, score));
        GlobalTypeEvent.Broadcast<WaveClearedEvent>(); // Parameterless overload requires T : ITypeEvent, new()
    }
}
```

### Unregister & Cleanup Patterns (`IUnRegister` / `RegisterCleanup`)

`GlobalTypeEvent.Register<T>` returns an `IUnRegister` handle:

1. **Manual handle tracking** (pure C# Services or `StellarView.OnBind` / `OnUnbind`):
   ```csharp
   private IUnRegister _killHandle;
   _killHandle = GlobalTypeEvent.Register<EnemyKilledEvent>(OnEnemyKilled);
   // Idempotent cleanup:
   _killHandle?.UnRegister();
   _killHandle = null;
   ```
2. **Unity lifecycle triggers**:
   - `.UnRegisterWhenGameObjectDestroyed(GameObject)` / `.UnRegisterWhenGameObjectDestroyed(MonoBehaviour)` attaches a hidden `EventUnregisterTrigger` for `OnDestroy`.
   - `.UnRegisterWhenDisabled(MonoBehaviour)` attaches a hidden `EventUnregisterOnDisableTrigger` for `OnDisable` (`gameObject.SetActive(false)`).
3. **Inside `StellarUIPanel` with `RegisterCleanup`**:
   ```csharp
   public override void OnBind()
   {
       RegisterCleanup(GlobalTypeEvent.Register<EnemyKilledEvent>(OnEnemyKilled).UnRegister);
   }
   ```
4. **Custom cleanup handles**: wrap any teardown callback in `new CustomUnRegister(action)` to reuse the same `IUnRegister` lifecycle helpers.
5. **Global reset**: `GlobalTypeEvent.ClearAll()` clears all event channels (automatically runs on `SubsystemRegistration`; also call in test teardown or account-switch resets).

### Lifecycle & Pitfalls

- **Synchronous & single-threaded**: `Register` and `Broadcast` have no thread locks; use on the main thread.
- **Duplicate delegate guard**: registering the exact same delegate twice for the same event type is blocked with a warning and returns a no-op handle.
- **Scene objects only for triggers**: binding `UnRegisterWhenGameObjectDestroyed` or `UnRegisterWhenDisabled` to an uninstantiated Prefab asset fails (`!gameObject.scene.IsValid()`) and immediately unregisters the subscription.
- **Pooled objects**: pair `OnEnable` registrations with `UnRegisterWhenDisabled(this)` (or manual `OnDisable` cleanup), never `UnRegisterWhenGameObjectDestroyed`.
- **Safe token pooling**: pooled `EventToken` instances detach from all attached triggers before recycling, preventing stale triggers from cancelling reused registrations.
