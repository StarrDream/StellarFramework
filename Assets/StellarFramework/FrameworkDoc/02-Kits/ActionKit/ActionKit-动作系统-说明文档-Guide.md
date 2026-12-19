# ActionKit Guide / 动作系统说明文档

## 中文

### 定位与依赖

`ActionKit` 是基于 `UniTask` 与 `PoolKit` 的轻量链式异步流程与补间工具（命名空间 `StellarFramework`，程序集 `StellarFramework.ActionKit`），适合 UI 进出场动效、技能演出、短延时串联和异步步骤编排。

- 运行时依赖：`StellarFramework.LogKit`、`StellarFramework.PoolKit`、`com.cysharp.unitask`（`>= 2.0.0`）。
- 与 `TimeKit` 的分工：`ActionKit` 面向挂靠在 `GameObject` 上的短流程动画/延时；游戏世界时钟与大规模定时调度请使用 `TimeKit`。

### 动作链（ActionKit / UniActionChain）

每条 `UniActionChain` 必须绑定宿主 `GameObject`（或 `Component`），宿主销毁时会自动取消运行中的链并回收到 `PoolKit`。

```csharp
using System;
using Cysharp.Threading.Tasks;
using StellarFramework;
using UnityEngine;

public class PopupAnimator : MonoBehaviour
{
    [SerializeField] private CanvasGroup _canvasGroup;
    private bool _ready;

    // 1) Fire-and-forget 链式启动
    public void PlayIntro()
    {
        ActionKit.Sequence(this)
            .SetUpdate(ignoreTimeScale: true) // 后续 Delay 和 Tween 使用 unscaledDeltaTime
            .Callback(() => transform.localScale = Vector3.zero)
            .ScaleTo(transform, 1f, 0.25f, Ease.OutBack)
            .FadeTo(_canvasGroup, 1f, 0.2f, Ease.OutQuad)
            .Delay(0.5f)
            .DelayFrame(1)
            .Until(() => _ready)
            .OnComplete(() => Debug.Log("Intro done"))
            .OnCancel(() => Debug.Log("Intro cancelled"))
            .OnError(ex => Debug.LogException(ex))
            .Start();
    }

    // 2) async/await 等待与 Parallel 并行步骤
    public async UniTask PlayOutroAsync()
    {
        await ActionKit.Sequence(gameObject)
            .Parallel(
                token => TweenKit.To(_canvasGroup.alpha, 0f, 0.2f, a => _canvasGroup.alpha = a, Ease.Linear, token, true),
                token => TweenKit.To(transform.localScale, Vector3.one * 0.8f, 0.2f, s => transform.localScale = s, Ease.InQuad, token, true)
            )
            .AppendTask(async token => await UniTask.Delay(TimeSpan.FromSeconds(0.1f), cancellationToken: token))
            .Await();
    }

    // 3) 快捷单次延时（target 必填，立即启动）
    public void ScheduleTip()
    {
        ActionKit.Delay(1.5f, () => Debug.Log("Tip triggered"), gameObject);
    }
}
```

### 内置补间（TweenKit / TweenExtensions）

`TweenExtensions` 直接扩展 `UniActionChain`，并自动继承链上的 `IsIgnoreTimeScale` 设置：

- **Transform**：`MoveTo`、`LocalMoveTo`、`ScaleTo(Vector3 / float)`、`RotateTo(Vector3 endEuler)`（内部使用 `Quaternion.SlerpUnclamped`）。
- **UI & Graphic**：`FadeTo(CanvasGroup)`、`FadeTo(Graphic)`、`ColorTo(Graphic)`。
- **通用数值**：`ValueTo(float start, float end, float duration, Action<float> onUpdate, Ease ease = Ease.OutQuad)`。
- **底层插值器 `TweenKit`**：`TweenKit.To(float / Vector3 / Color, ...)`、`TweenKit.ToRotation(Quaternion, ...)`，支持 `IProgress<float>` 回调与 Editor 非 Play 模式预览增量时间。
- **缓动曲线 `Ease`**：`Linear`、`InQuad`/`OutQuad`/`InOutQuad`、`InCubic`/`OutCubic`/`InOutCubic`、`InSine`/`OutSine`/`InOutSine`、`InBack`/`OutBack`/`InOutBack`、`InBounce`/`OutBounce`/`InOutBounce`（`Easing.Evaluate(ease, t)`）。

### 生命周期与注意事项

- **一次性池化实例（最常见坑点）**：`UniActionChain` 实现 `IPoolable`，在 `Start()` 或 `Await()` 结束（完成、取消或异常）后会自动回收到 `PoolKit`。**严禁**缓存并在结束后再次调用 `Start()`、`Await()`、`Cancel()` 或继续追加步骤。
- **如何安全提前取消**：若业务需要主动打断运行中的链，需在 `OnComplete` / `OnCancel` / `OnError` 中将本地引用置为 `null`，避免对已回池的实例误调用 `Cancel()`。
- **必须按顺序配置**：`SetUpdate(ignoreTimeScale)`、步骤构建及 `OnComplete`/`OnCancel`/`OnError` 只能在 `Idle` 状态（`Start`/`Await` 之前）调用；空步骤链无法启动。
- **异常不被吞掉**：步骤抛出异常时先触发 `OnError`，记录 `LogKit.LogError`，随后原样上抛（`OperationCanceledException` 会进入 `OnCancel`）。
- **性能注意**：`Parallel(...)` 会分配一个 `UniTask[]`，`Until(...)` 会在 PlayerLoop 中逐帧轮询，避免在每帧高频路径构造 `Parallel` 或放重计算条件。

---

## English

### Overview & Dependencies

`ActionKit` is a lightweight fluent async sequence and tweening kit built on `UniTask` and `PoolKit` (namespace `StellarFramework`, assembly `StellarFramework.ActionKit`). Use it for UI transitions, short delays, ability choreography, and composable async steps.

- Runtime dependencies: `StellarFramework.LogKit`, `StellarFramework.PoolKit`, and `com.cysharp.unitask` (`>= 2.0.0`).
- Boundary with `TimeKit`: use `ActionKit` for `GameObject`-bound visual/flow sequences; use `TimeKit` for game-world clocks and large-scale simulation timers.

### Action Chains (`ActionKit` / `UniActionChain`)

Every `UniActionChain` requires a host `GameObject` (or `Component`). Destroying the host cancels the chain automatically, and the chain recycles back into `PoolKit` when done.

```csharp
using System;
using Cysharp.Threading.Tasks;
using StellarFramework;
using UnityEngine;

public class PopupAnimator : MonoBehaviour
{
    [SerializeField] private CanvasGroup _canvasGroup;
    private bool _ready;

    // 1) Fire-and-forget chain
    public void PlayIntro()
    {
        ActionKit.Sequence(this)
            .SetUpdate(ignoreTimeScale: true) // Subsequent Delay & Tween steps use unscaled time
            .Callback(() => transform.localScale = Vector3.zero)
            .ScaleTo(transform, 1f, 0.25f, Ease.OutBack)
            .FadeTo(_canvasGroup, 1f, 0.2f, Ease.OutQuad)
            .Delay(0.5f)
            .DelayFrame(1)
            .Until(() => _ready)
            .OnComplete(() => Debug.Log("Intro done"))
            .OnCancel(() => Debug.Log("Intro cancelled"))
            .OnError(ex => Debug.LogException(ex))
            .Start();
    }

    // 2) Awaitable chain with Parallel & AppendTask
    public async UniTask PlayOutroAsync()
    {
        await ActionKit.Sequence(gameObject)
            .Parallel(
                token => TweenKit.To(_canvasGroup.alpha, 0f, 0.2f, a => _canvasGroup.alpha = a, Ease.Linear, token, true),
                token => TweenKit.To(transform.localScale, Vector3.one * 0.8f, 0.2f, s => transform.localScale = s, Ease.InQuad, token, true)
            )
            .AppendTask(async token => await UniTask.Delay(TimeSpan.FromSeconds(0.1f), cancellationToken: token))
            .Await();
    }

    // 3) Quick one-shot delay (target is required; starts immediately)
    public void ScheduleTip()
    {
        ActionKit.Delay(1.5f, () => Debug.Log("Tip triggered"), gameObject);
    }
}
```

### Built-In Tweening (`TweenKit` / `TweenExtensions`)

`TweenExtensions` extends `UniActionChain` and automatically respects `chain.IsIgnoreTimeScale`:

- **Transform**: `MoveTo`, `LocalMoveTo`, `ScaleTo(Vector3 / float)`, `RotateTo(Vector3 endEuler)` (uses `Quaternion.SlerpUnclamped`).
- **UI & Graphic**: `FadeTo(CanvasGroup)`, `FadeTo(Graphic)`, `ColorTo(Graphic)`.
- **Generic**: `ValueTo(float start, float end, float duration, Action<float> onUpdate, Ease ease = Ease.OutQuad)`.
- **Low-level `TweenKit`**: `TweenKit.To(float / Vector3 / Color, ...)` and `TweenKit.ToRotation(Quaternion, ...)` with optional `IProgress<float>` and Editor non-Play preview support.
- **Easing (`Ease`)**: `Linear`, `In/Out/InOut` variants of `Quad`, `Cubic`, `Sine`, `Back`, `Bounce` (`Easing.Evaluate(ease, t)`).

### Lifecycle & Pitfalls

- **One-shot pooled instance (critical)**: `UniActionChain` implements `IPoolable` and automatically recycles into `PoolKit` after `Start()` or `Await()` finishes (complete, cancel, or fault). Never reuse, restart, or append to a finished chain.
- **Safe manual `Cancel()`**: if you store a running chain reference to cancel it early, clear that reference inside `OnComplete`, `OnCancel`, and `OnError` so you never call `Cancel()` on a recycled instance.
- **Build before run**: `SetUpdate`, step builders, and lifecycle callbacks are only valid in the `Idle` state before `Start()` / `Await()`. Empty chains cannot be started.
- **Exceptions are not swallowed**: unhandled step exceptions invoke `OnError`, log via `LogKit.LogError`, and rethrow (`OperationCanceledException` routes to `OnCancel`).
- **Allocation notes**: `Parallel(...)` allocates a `UniTask[]`, and `Until(...)` polls each frame; avoid building `Parallel` every frame on hot paths.
