# FSMKit Guide / 状态机说明文档

## 中文

### 定位与依赖

`FSMKit` 是零框架依赖的纯 C# 有限状态机模块（命名空间 `StellarFramework.FSM`，程序集 `StellarFramework.FSMKit`），适合角色行为、AI 状态、对局流程或工具模式切换。

- 状态实例注册后缓存复用，每次切换不重复 `new`。
- 支持 `IPayloadState<TPayload>` 强类型带参切换，避免 `object` 装箱。
- 不自动挂接 Unity PlayerLoop，由宿主按需转发 `OnUpdate()`、`OnFixedUpdate()`、`OnGUI()`。

### 核心类型

- `FSM<T>`：状态机主体，`T` 为持有者类型。
  - 属性：`Owner`、`CurrentState`、`PreviousState`、`CurrentStateName`（未进入状态时为 `"None"`）。
  - 注册：`AddState(FSMState<T> state)`、`AddState<TState>() where TState : FSMState<T>, new()`。
  - 切换：`ChangeState<TState>()`、`ChangeState<TState, TPayload>(TPayload payload)`、`RevertToPreviousState()`。
  - 驱动与销毁：`OnUpdate()`、`OnFixedUpdate()`、`OnGUI()`、`Clear()`。
- `FSMState<T>`：状态基类，提供受保护字段 `FSM`、`Owner`、`StateStartTime`，公共属性 `Duration`（`Time.time - StateStartTime`，受 `Time.timeScale` 影响），以及虚方法 `OnInit`、`OnEnter`、`OnUpdate`、`OnFixedUpdate`、`OnExit`、`OnGUI`。
- `IPayloadState<TPayload>`：强类型载荷入口 `void OnEnter(TPayload payload)`。

### 完整示例

```csharp
using StellarFramework.FSM;
using UnityEngine;

public readonly struct ChasePayload
{
    public readonly Transform Target;
    public ChasePayload(Transform target) => Target = target;
}

public class EnemyController : MonoBehaviour
{
    private FSM<EnemyController> _fsm;

    private void Awake()
    {
        _fsm = new FSM<EnemyController>(this);
        _fsm.AddState<PatrolState>();
        _fsm.AddState<ChaseState>();
        _fsm.ChangeState<PatrolState>();
    }

    private void Update() => _fsm?.OnUpdate();
    private void FixedUpdate() => _fsm?.OnFixedUpdate();

    public void Alert(Transform target)
    {
        _fsm.ChangeState<ChaseState, ChasePayload>(new ChasePayload(target));
    }

    public void ResumePrevious()
    {
        _fsm.RevertToPreviousState();
    }

    private void OnDestroy()
    {
        _fsm?.CurrentState?.OnExit(); // Clear() 不会自动调用 OnExit，按需先退出
        _fsm?.Clear();
        _fsm = null;
    }
}

public sealed class PatrolState : FSMState<EnemyController>
{
    public override void OnEnter() => Debug.Log("Enter Patrol");

    public override void OnUpdate()
    {
        if (Duration > 5f)
        {
            // 按业务逻辑触发切换
        }
    }

    public override void OnExit() => Debug.Log("Exit Patrol");
}

public sealed class ChaseState : FSMState<EnemyController>, IPayloadState<ChasePayload>
{
    private Transform _target;

    public void OnEnter(ChasePayload payload)
    {
        _target = payload.Target;
    }

    public override void OnUpdate()
    {
        if (_target == null)
        {
            FSM.ChangeState<PatrolState>();
        }
    }

    public override void OnExit()
    {
        _target = null;
    }
}
```

### 生命周期与注意事项

- **切换顺序**：`oldState.OnExit()` → 更新 `PreviousState` / `CurrentState` → 记录 `StateStartTime` → `newState.OnEnter(...)`。
- **禁止切换重入**：在 `OnEnter` 或 `OnExit` 内部再次调用 `ChangeState` / `RevertToPreviousState` 会被拦截并记录错误。若进入某状态后需立即跳转，请在首帧 `OnUpdate()` 中处理。
- **切换到当前同类型状态**：会被静默忽略，不会重新触发 `OnExit` / `OnEnter`。
- **`RevertToPreviousState()` 细节**：调用的是目标状态的无参 `OnEnter()`（而非 `IPayloadState<TPayload>.OnEnter`），且这是一次真实切换，原来的 `CurrentState` 会成为新的 `PreviousState`。
- **`Clear()` 不可复用**：调用 `Clear()` 会清空状态缓存与 `Owner` 并永久标记为已清理，之后必须丢弃实例、不可再次 `AddState` 或 `OnUpdate`。同时 `Clear()` 不会自动触发当前状态的 `OnExit()`，如需清理当前状态副作用请先显式退出。

---

## English

### Overview & Dependencies

`FSMKit` is a zero-dependency, pure C# finite state machine (namespace `StellarFramework.FSM`, assembly `StellarFramework.FSMKit`) suited for character/AI states, match flows, and tool modes.

- State instances are cached per concrete type and reused across transitions with no per-transition allocation.
- Supports strongly-typed transition payloads via `IPayloadState<TPayload>` with zero boxing.
- Does not hook Unity's PlayerLoop automatically; the owner forwards `OnUpdate()`, `OnFixedUpdate()`, and `OnGUI()`.

### Core API

- `FSM<T>`: finite state machine owned by `T`.
  - Properties: `Owner`, `CurrentState`, `PreviousState`, `CurrentStateName` (`"None"` if unset).
  - Registration: `AddState(FSMState<T> state)`, `AddState<TState>() where TState : FSMState<T>, new()`.
  - Transitions: `ChangeState<TState>()`, `ChangeState<TState, TPayload>(TPayload payload)`, `RevertToPreviousState()`.
  - Driving & teardown: `OnUpdate()`, `OnFixedUpdate()`, `OnGUI()`, `Clear()`.
- `FSMState<T>`: abstract base state exposing protected `FSM`, `Owner`, `StateStartTime`, public `Duration` (`Time.time - StateStartTime`, scaled time), and virtual hooks `OnInit`, `OnEnter`, `OnUpdate`, `OnFixedUpdate`, `OnExit`, `OnGUI`.
- `IPayloadState<TPayload>`: strongly-typed entry point `void OnEnter(TPayload payload)`.

### Minimal Example

```csharp
using StellarFramework.FSM;
using UnityEngine;

public readonly struct ChasePayload
{
    public readonly Transform Target;
    public ChasePayload(Transform target) => Target = target;
}

public class EnemyController : MonoBehaviour
{
    private FSM<EnemyController> _fsm;

    private void Awake()
    {
        _fsm = new FSM<EnemyController>(this);
        _fsm.AddState<PatrolState>();
        _fsm.AddState<ChaseState>();
        _fsm.ChangeState<PatrolState>();
    }

    private void Update() => _fsm?.OnUpdate();
    private void FixedUpdate() => _fsm?.OnFixedUpdate();

    public void Alert(Transform target)
    {
        _fsm.ChangeState<ChaseState, ChasePayload>(new ChasePayload(target));
    }

    public void ResumePrevious()
    {
        _fsm.RevertToPreviousState();
    }

    private void OnDestroy()
    {
        _fsm?.CurrentState?.OnExit(); // Clear() does not invoke OnExit automatically
        _fsm?.Clear();
        _fsm = null;
    }
}

public sealed class PatrolState : FSMState<EnemyController>
{
    public override void OnEnter() => Debug.Log("Enter Patrol");

    public override void OnUpdate()
    {
        if (Duration > 5f)
        {
            // Trigger state transition when ready
        }
    }

    public override void OnExit() => Debug.Log("Exit Patrol");
}

public sealed class ChaseState : FSMState<EnemyController>, IPayloadState<ChasePayload>
{
    private Transform _target;

    public void OnEnter(ChasePayload payload)
    {
        _target = payload.Target;
    }

    public override void OnUpdate()
    {
        if (_target == null)
        {
            FSM.ChangeState<PatrolState>();
        }
    }

    public override void OnExit()
    {
        _target = null;
    }
}
```

### Lifecycle & Pitfalls

- **Transition order**: `oldState.OnExit()` → update `PreviousState` / `CurrentState` → record `StateStartTime` → `newState.OnEnter(...)`.
- **Re-entrancy blocked**: calling `ChangeState` or `RevertToPreviousState` inside `OnEnter` or `OnExit` logs an error and aborts. Defer chained transitions to `OnUpdate()`.
- **Self-transition no-op**: switching to the already active state type is silently ignored.
- **`RevertToPreviousState()` caveat**: invokes parameterless `OnEnter()` (not `IPayloadState<TPayload>.OnEnter`), and swaps `CurrentState` into `PreviousState`.
- **`Clear()` is permanent**: `Clear()` wipes state cache and `Owner` and permanently disables the FSM instance; do not reuse it afterward. Call `CurrentState?.OnExit()` before `Clear()` if exit cleanup is required.
