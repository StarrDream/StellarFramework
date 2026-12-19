# RuntimeTools — 轻量运行时工具集指南 / Runtime Tools Guide

## 中文

### 定位与依赖边界

`RuntimeTools`（程序集 `StellarFramework.Runtime.Tools`）是一组零跨 Kit 依赖、面向低分配与可测试性的轻量运行时工具，包含两个命名空间：

- `StellarFramework.RuntimeTools`：数学/随机、帧率采样、Transform、Physics 与 Rendering 辅助工具
- `StellarFramework`：`CoroutineRunner`（非 `MonoBehaviour` 协程宿主兼容工具）

依赖边界：

- 仅依赖 `UnityEngine`，`references = []`，不依赖 `TimeKit`、`PoolKit`、`UIKit`、`ResKit`、`SingletonKit`、`URP` 或 `UniTask`，可单独导入任意 Unity 项目。
- 不重复造已有 Kit 的轮子：对象池用 `PoolKit`，计时/延迟用 `TimeKit`，资源生命周期用 `ResKit`，页面系统用 `UIKit`，单例用 `SingletonKit`。

### 能力清单（按模块）

#### 1. Core（`StellarFramework.RuntimeTools`）

| 类型 | 说明 | 核心 API |
| --- | --- | --- |
| `WeightedRandom` / `WeightedValue<T>` | 无临时集合、无 LINQ 的带权随机抽取；支持外部传入确定采样值便于回放与单元测试 | `TryChoose<T>(candidates, out value)`、`TryChoose<T>(candidates, sample01, out value)` |
| `TransformSnapshot` | 捕获并恢复 Transform 本地空间变换（`LocalPosition` / `LocalRotation` / `LocalScale`） | `TransformSnapshot.Capture(transform)`、`snapshot.Restore(transform)` |
| `TransformUtil` | Transform 扩展方法，消除重复拆装 `Vector3` | `ResetLocal()`、`SetParentAndResetLocal(parent)`、`SetPositionX/Y/Z(...)`、`SetLocalPositionX/Y/Z(...)` |
| `RandomPointUtil` | 常用空间区域随机偏移点 | `InsideCircleXZ(radius)`、`OnCircleXZ(radius)`、`InsideSphere(radius)`、`InsideBounds(bounds)` |
| `FrameRateSampler` / `FrameRateMonitor` / `FrameRateSnapshot` | 固定环形数组帧率采样器与组件；仅输出数值与 `Updated` 事件，不包含任何 UI 绘制 | `PushFrame(dt)`、`Reset()`、`Tick(dt)`、`ResetStatistics()`、`Snapshot`（`CurrentFps` / `AverageFps` / `MinFps` / `MaxFps` / `SampleCount`） |

#### 2. Transform（`StellarFramework.RuntimeTools`）

| 类型 | 说明 | 核心 API |
| --- | --- | --- |
| `FollowTarget` | 独立控制位置/旋转/缩放跟随，支持捕获初始相对偏移与帧率无关指数平滑（$1 - e^{-s \cdot \Delta t}$） | `SetTarget(target, captureOffset)`、`CaptureCurrentOffset()`、`Tick(dt)` |
| `Rotator` | 按固定欧拉角速度在本地或世界空间持续旋转 | `SetSpeed(degreesPerSecond)`、`Tick(dt)` |
| `UniversalBillboard` / `BillboardAxisMode` | 完整朝向（`Full`）或仅绕 Y 轴朝向相机（`YAxisOnly`），支持平滑旋转与反面翻转；首次需要时缓存 `Camera.main` | `SetCamera(cam)`、`RefreshCameraReference()`、`Tick(dt)` |
| `TransformShake` | 基于固定 `seed` 与 Perlin Noise 的轻量 Trauma 位置/旋转抖动；禁用或衰减至 0 自动恢复基线 | `Trauma`、`AddTrauma(amount)`、`SetTrauma(value)`、`Tick(dt)`、`Stop()`、`RecaptureBaseTransform()` |

#### 3. Physics（`StellarFramework.RuntimeTools`）

| 类型 | 说明 | 核心 API |
| --- | --- | --- |
| `PhysicsProbe` / `PhysicsProbeRequest` / `PhysicsProbeHit` / `PhysicsProbeShape` | 统一 `Ray` / `Sphere` / `Box` / `Capsule` Cast 请求与命中封装，不分配集合 | `PhysicsProbe.TryCast(in request, out hit)`、`PhysicsProbeRequest.Ray(...)` |
| `PhysicsOverlap` / `PhysicsOverlapRequest` / `PhysicsOverlapShape` | 统一 `Sphere` / `Box` / `Capsule` 的 `Overlap*NonAlloc` 查询，写入调用方持有的 `Collider[]` | `PhysicsOverlap.QueryNonAlloc(in request, results)`、`PhysicsOverlapRequest.Sphere/Box/Capsule(...)` |
| `GroundChecker` | 基于 `PhysicsProbe` 的低分配地面检测组件，支持连续稳定帧过滤抖动并触发 `Grounded` / `Airborne` 事件 | `IsGrounded`、`LastHit`、`ConfigureProbe(...)`、`ConfigureFilter(...)`、`Evaluate()`、`Probe(out hit)` |
| `BoundsUtility` | 计算所有子 `Renderer` 或 `Collider` 的合并世界 `Bounds`；提供传入可复用 `List<T>` 的低分配重载 | `TryCalculateRendererBounds(root, includeInactive, scratch, out bounds)`、`TryCalculateColliderBounds(...)` |
| `TriggerRelay` / `CollisionRelay` / `PhysicsRelayFilter` | 将 `OnTrigger*` / `OnCollision*` 经由 `LayerMask` + 可选 `Tag` 过滤后转发为 UnityEvent 与 C# event（`Entered` / `Stayed` / `Exited`） | `SetFilter(filter)`、`PhysicsRelayFilter.All`、`filter.Configure(mask, requireTag, tag)` |

#### 4. Rendering（`StellarFramework.RuntimeTools`）

| 类型 | 说明 | 核心 API |
| --- | --- | --- |
| `RendererPropertyBlockController` | 复用单个 `MaterialPropertyBlock` 覆盖单实例材质属性，避免访问 `renderer.material` 触发材质实例化；通过可复用 `List<Material>` 校验材质槽，避免分配 `sharedMaterials` 数组 | `SetRenderer(r)`、`SetMaterialIndex(idx)`、`SetFloat/Int/Color/Vector/Texture(propertyId, value)`、`ClearAll()` |

#### 5. Compatibility（`StellarFramework`）

| 类型 | 说明 | 核心 API |
| --- | --- | --- |
| `CoroutineRunner` | 为非 `MonoBehaviour` 代码提供最小 `DontDestroyOnLoad` 协程宿主（仅用于兼容老协程逻辑，新异步代码优先使用 UniTask） | `CoroutineRunner.Instance`、`CoroutineRunner.Run(routine)`、`CoroutineRunner.Stop(coroutine)` |

### 最小可运行示例

#### 1. 无分配物理检测与带权掉落

```csharp
using StellarFramework.RuntimeTools;
using UnityEngine;

public sealed class CombatHelper : MonoBehaviour
{
    private static readonly WeightedValue<string>[] LootTable =
    {
        new WeightedValue<string>("Common", 70f),
        new WeightedValue<string>("Rare", 25f),
        new WeightedValue<string>("Epic", 5f)
    };

    private readonly Collider[] _overlapBuffer = new Collider[16];
    [SerializeField] private LayerMask enemyLayer;

    public int FindNearbyEnemies(float radius)
    {
        var req = PhysicsOverlapRequest.Sphere(transform.position, radius, enemyLayer);
        int count = PhysicsOverlap.QueryNonAlloc(in req, _overlapBuffer);
        for (int i = 0; i < count; i++)
        {
            // 处理 _overlapBuffer[i]
        }
        return count;
    }

    public bool TryRollLoot(out string dropId)
    {
        return WeightedRandom.TryChoose(LootTable, out dropId);
    }
}
```

#### 2. PropertyBlock 材质闪白与 Transform 抖动

```csharp
using StellarFramework.RuntimeTools;
using UnityEngine;

public sealed class HitFeedback : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    [SerializeField] private RendererPropertyBlockController propertyBlock;
    [SerializeField] private TransformShake visualPivotShake;

    public void PlayHit(Color flashColor)
    {
        propertyBlock.SetColor(BaseColorId, flashColor);
        visualPivotShake.AddTrauma(0.6f);
    }

    public void ResetColor()
    {
        propertyBlock.ClearAll();
    }
}
```

### 性能要点与常见坑

1. **`BoundsUtility` 高频调用必须传 `scratch` List**：不传 `List<Renderer>` / `List<Collider>` 的便利重载每次调用都会 `new List`；放到循环或运行时高频逻辑中时，应复用成员变量 List。
2. **`TransformShake` 所有权冲突**：`TransformShake` 会在 `LateUpdate` 覆写 `localPosition` 与 `localRotation`。如果物体本身受动画、物理或 `FollowTarget` 驱动，应把 `TransformShake` 挂在专用的视觉子 Pivot 节点上，不要挂在逻辑根节点。
3. **`RendererPropertyBlockController.ClearAll()` 作用范围**：`ClearAll()` 会把对应 Renderer（或指定 `materialIndex`）的整个 `MaterialPropertyBlock` 置空，同时清除其他系统写在同一层级的属性。
4. **`PhysicsOverlap.QueryNonAlloc` 数组截断**：当范围内碰撞体数量超过 `results.Length` 时，Unity 只写入数组容量上限的命中项，应根据业务场景预估足够大小的调用方数组。
5. **`FrameRateMonitor` 统计与时间缩放**：默认 `useUnscaledTime = true`，避免 `Time.timeScale == 0` 暂停时帧率采样停滞；组件本身不绘制屏幕文字，UI 显示层应订阅 `monitor.Updated` 或读取 `monitor.Snapshot`。
6. **ToolsHub 辅助**：安装 `RuntimeTools.Tools` 后，可在 `Tools Hub -> Runtime Tools` 中执行 Transform 快照捕获/恢复、快速挂载组件、查看 PlayMode 帧率统计与检查常见配置风险（如 `FollowTarget` 缺 Target、`TriggerRelay` 缺 Trigger Collider、材质槽越界）。

---

## English

### Scope & Dependency Boundary

`RuntimeTools` (assembly `StellarFramework.Runtime.Tools`) provides lightweight, low-allocation, testable runtime utilities across two namespaces:

- `StellarFramework.RuntimeTools`: core math/random, frame-rate sampling, transform helpers, physics wrappers, and rendering helpers
- `StellarFramework`: `CoroutineRunner` (minimal coroutine host for non-`MonoBehaviour` compatibility)

Dependency boundary:

- References only `UnityEngine` (`references = []`). Zero dependencies on `TimeKit`, `PoolKit`, `UIKit`, `ResKit`, `SingletonKit`, `URP`, or `UniTask`; safe to import standalone into any Unity project.
- Does not duplicate dedicated Kits: use `PoolKit` for pooling, `TimeKit` for timers/scheduling, `ResKit` for asset lifetimes, `UIKit` for UI panels, and `SingletonKit` for singletons.

### Capabilities by Module

#### 1. Core (`StellarFramework.RuntimeTools`)

| Type | Summary | Key APIs |
| --- | --- | --- |
| `WeightedRandom` / `WeightedValue<T>` | Allocation-free weighted selection without LINQ; supports deterministic `[0, 1]` samples for replays and tests | `TryChoose<T>(candidates, out value)`, `TryChoose<T>(candidates, sample01, out value)` |
| `TransformSnapshot` | Captures and restores local transform state (`LocalPosition`, `LocalRotation`, `LocalScale`) | `TransformSnapshot.Capture(transform)`, `snapshot.Restore(transform)` |
| `TransformUtil` | Extension methods avoiding boilerplate `Vector3` decomposition | `ResetLocal()`, `SetParentAndResetLocal(parent)`, `SetPositionX/Y/Z(...)`, `SetLocalPositionX/Y/Z(...)` |
| `RandomPointUtil` | Spatial random point helpers returning local offsets | `InsideCircleXZ(radius)`, `OnCircleXZ(radius)`, `InsideSphere(radius)`, `InsideBounds(bounds)` |
| `FrameRateSampler` / `FrameRateMonitor` / `FrameRateSnapshot` | Fixed ring-buffer FPS sampler and MonoBehaviour driver; data/events only with no GUI layer | `PushFrame(dt)`, `Reset()`, `Tick(dt)`, `ResetStatistics()`, `Snapshot` (`CurrentFps`, `AverageFps`, `MinFps`, `MaxFps`, `SampleCount`) |

#### 2. Transform (`StellarFramework.RuntimeTools`)

| Type | Summary | Key APIs |
| --- | --- | --- |
| `FollowTarget` | Independent position/rotation/scale following with optional initial offset capture and frame-rate-independent exponential smoothing ($1 - e^{-s \cdot \Delta t}$) | `SetTarget(target, captureOffset)`, `CaptureCurrentOffset()`, `Tick(dt)` |
| `Rotator` | Continuous rotation at a fixed Euler angular velocity in local or world space | `SetSpeed(degreesPerSecond)`, `Tick(dt)` |
| `UniversalBillboard` / `BillboardAxisMode` | Faces camera (`Full`) or rotates around world Y only (`YAxisOnly`) with optional smoothing and reverse facing; caches `Camera.main` on demand | `SetCamera(cam)`, `RefreshCameraReference()`, `Tick(dt)` |
| `TransformShake` | Seeded Perlin-noise trauma shake for local position and rotation; automatically restores baseline on disable or when trauma reaches 0 | `Trauma`, `AddTrauma(amount)`, `SetTrauma(value)`, `Tick(dt)`, `Stop()`, `RecaptureBaseTransform()` |

#### 3. Physics (`StellarFramework.RuntimeTools`)

| Type | Summary | Key APIs |
| --- | --- | --- |
| `PhysicsProbe` / `PhysicsProbeRequest` / `PhysicsProbeHit` / `PhysicsProbeShape` | Unified allocation-free wrapper for `Ray`, `Sphere`, `Box`, and `Capsule` casts | `PhysicsProbe.TryCast(in request, out hit)`, `PhysicsProbeRequest.Ray(...)` |
| `PhysicsOverlap` / `PhysicsOverlapRequest` / `PhysicsOverlapShape` | Unified `Overlap*NonAlloc` wrapper for `Sphere`, `Box`, and `Capsule` writing into a caller-owned `Collider[]` | `PhysicsOverlap.QueryNonAlloc(in request, results)`, `PhysicsOverlapRequest.Sphere/Box/Capsule(...)` |
| `GroundChecker` | Low-allocation ground detector built on `PhysicsProbe` with configurable stable-frame hysteresis and `Grounded` / `Airborne` events | `IsGrounded`, `LastHit`, `ConfigureProbe(...)`, `ConfigureFilter(...)`, `Evaluate()`, `Probe(out hit)` |
| `BoundsUtility` | Computes combined world `Bounds` across child `Renderer` or `Collider` components, with caller-supplied scratch `List<T>` overloads | `TryCalculateRendererBounds(root, includeInactive, scratch, out bounds)`, `TryCalculateColliderBounds(...)` |
| `TriggerRelay` / `CollisionRelay` / `PhysicsRelayFilter` | Relays `OnTrigger*` / `OnCollision*` callbacks through a shared `LayerMask` + optional `Tag` filter into UnityEvents and C# events (`Entered`, `Stayed`, `Exited`) | `SetFilter(filter)`, `PhysicsRelayFilter.All`, `filter.Configure(mask, requireTag, tag)` |

#### 4. Rendering (`StellarFramework.RuntimeTools`)

| Type | Summary | Key APIs |
| --- | --- | --- |
| `RendererPropertyBlockController` | Reuses a single `MaterialPropertyBlock` for per-instance shader overrides without instantiating `renderer.material`; validates material slots via a reusable `List<Material>` instead of allocating `sharedMaterials` | `SetRenderer(r)`, `SetMaterialIndex(idx)`, `SetFloat/Int/Color/Vector/Texture(propertyId, value)`, `ClearAll()` |

#### 5. Compatibility (`StellarFramework`)

| Type | Summary | Key APIs |
| --- | --- | --- |
| `CoroutineRunner` | Minimal `DontDestroyOnLoad` coroutine host for non-`MonoBehaviour` legacy code (prefer UniTask for new async logic) | `CoroutineRunner.Instance`, `CoroutineRunner.Run(routine)`, `CoroutineRunner.Stop(coroutine)` |

### Minimal Runnable Examples

#### 1. Allocation-Free Overlap Query & Weighted Loot Roll

```csharp
using StellarFramework.RuntimeTools;
using UnityEngine;

public sealed class CombatHelper : MonoBehaviour
{
    private static readonly WeightedValue<string>[] LootTable =
    {
        new WeightedValue<string>("Common", 70f),
        new WeightedValue<string>("Rare", 25f),
        new WeightedValue<string>("Epic", 5f)
    };

    private readonly Collider[] _overlapBuffer = new Collider[16];
    [SerializeField] private LayerMask enemyLayer;

    public int FindNearbyEnemies(float radius)
    {
        var req = PhysicsOverlapRequest.Sphere(transform.position, radius, enemyLayer);
        int count = PhysicsOverlap.QueryNonAlloc(in req, _overlapBuffer);
        for (int i = 0; i < count; i++)
        {
            // Process _overlapBuffer[i]
        }
        return count;
    }

    public bool TryRollLoot(out string dropId)
    {
        return WeightedRandom.TryChoose(LootTable, out dropId);
    }
}
```

#### 2. MaterialPropertyBlock Hit Flash & Pivot Shake

```csharp
using StellarFramework.RuntimeTools;
using UnityEngine;

public sealed class HitFeedback : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    [SerializeField] private RendererPropertyBlockController propertyBlock;
    [SerializeField] private TransformShake visualPivotShake;

    public void PlayHit(Color flashColor)
    {
        propertyBlock.SetColor(BaseColorId, flashColor);
        visualPivotShake.AddTrauma(0.6f);
    }

    public void ResetColor()
    {
        propertyBlock.ClearAll();
    }
}
```

### Performance Notes & Common Pitfalls

1. **Pass a scratch `List<T>` to `BoundsUtility` in hot paths**: The convenience overloads without a `scratch` parameter allocate a new `List` per call. Reuse a field `List<Renderer>` or `List<Collider>` when computing bounds repeatedly.
2. **Isolate `TransformShake` on a child pivot**: `TransformShake` writes `localPosition` and `localRotation` in `LateUpdate`. Attach it to a dedicated visual child pivot rather than a transform also driven by animation, physics, or `FollowTarget`.
3. **`RendererPropertyBlockController.ClearAll()` scope**: `ClearAll()` clears the entire `MaterialPropertyBlock` on the target Renderer (or `materialIndex`), including properties written by other systems on the same slot.
4. **`PhysicsOverlap.QueryNonAlloc` buffer capacity**: Like Unity's `Overlap*NonAlloc`, hits beyond `results.Length` are silently truncated; size the caller-owned array for the worst-case overlap count.
5. **`FrameRateMonitor` & time scale**: `useUnscaledTime` defaults to `true` so pausing (`Time.timeScale == 0`) does not stall sampling. Subscribe to `monitor.Updated` or read `monitor.Snapshot` from your own debug UI.
6. **ToolsHub integration**: With `RuntimeTools.Tools` installed, `Tools Hub -> Runtime Tools` provides Transform snapshot capture/restore, quick component attachment, PlayMode FPS inspection, and configuration risk checks (such as missing `FollowTarget` target, missing Trigger collider on `TriggerRelay`, or out-of-range material slot index).
