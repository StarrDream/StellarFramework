# PoolKit Guide / 对象池说明文档

## 中文

### 定位与依赖

`PoolKit` 是零框架依赖的对象池模块（命名空间 `StellarFramework.Pool`，程序集 `StellarFramework.PoolKit`），提供三层能力：

1. `PoolKit` 静态泛型池：零配置复用的纯 C# 对象（要求 `new()`，默认上限 `500`）。
2. `FactoryObjectPool<T>`：自定义创建、取出、回收与销毁委托的通用实例级对象池。
3. `GameObjectPool` 与 `PoolKit.Spawn / Despawn`：面向 Unity Prefab / `GameObject` 的对象池。

### IPoolable 生命周期回调

纯 C# 对象或 Prefab 根节点/子节点上的组件实现 `IPoolable` 后，进出对象池时会自动触发回调：

```csharp
using StellarFramework.Pool;

public sealed class BulletData : IPoolable
{
    public int Damage;
    public float Speed;

    public void OnAllocated()
    {
        Damage = 10;
        Speed = 20f;
    }

    public void OnRecycled()
    {
        Damage = 0;
        Speed = 0f;
    }
}
```

### 1. 纯 C# 静态对象池（PoolKit）

```csharp
using StellarFramework.Pool;

// 预热与容量控制
PoolKit.SetMaxCount<BulletData>(256);
PoolKit.Prewarm<BulletData>(32);

// 取出与回收
BulletData data = PoolKit.Allocate<BulletData>();
int cached = PoolKit.GetCachedCount<BulletData>();
PoolKit.Recycle<BulletData>(data);

// 清空空闲缓存
PoolKit.Clear<BulletData>();
```

### 2. 自定义实例池（FactoryObjectPool<T>）

需要传入构造参数、独立控制生命周期或接入非无参类型时，直接实例化 `FactoryObjectPool<T>`：

```csharp
using System.Text;
using StellarFramework.Pool;

var sbPool = new FactoryObjectPool<StringBuilder>(
    factoryMethod: () => new StringBuilder(128),
    allocateMethod: sb => sb.Clear(),
    recycleMethod: sb => sb.Clear(),
    destroyMethod: null,
    maxCount: 64
);

sbPool.Prewarm(8);
StringBuilder sb = sbPool.Allocate();
sb.Append("score=");
bool pooled = sbPool.Recycle(sb); // 超出 maxCount 时执行 destroyMethod 并返回 false
sbPool.SetMaxCount(32);           // 调低上限会立即销毁多余空闲对象
sbPool.Clear();
```

### 3. Prefab / GameObject 对象池

#### 方式 A：PoolKit 全局 Prefab 池（快速接入）

```csharp
using StellarFramework.Pool;
using UnityEngine;

public class BulletSpawner : MonoBehaviour
{
    [SerializeField] private GameObject _bulletPrefab;

    private void Start()
    {
        PoolKit.PrewarmPrefab(_bulletPrefab, count: 20, maxCount: 128);
    }

    public void Fire(Vector3 pos, Quaternion rot)
    {
        GameObject go = PoolKit.Spawn(_bulletPrefab, pos, rot);
        // 或直接获取组件：
        // BulletView view = PoolKit.Spawn<BulletView>(_bulletPrefab, pos, rot);

        PoolKit.Despawn(go);
    }

    private void OnDestroy()
    {
        // 清理单个 Prefab 池；切大场景时可调用 PoolKit.ClearAllPrefabPools()
        PoolKit.ClearPrefabPool(_bulletPrefab);
    }
}
```

#### 方式 B：独立 GameObjectPool 实例（按系统/场景隔离）

```csharp
using StellarFramework.Pool;
using UnityEngine;

public class EffectPoolOwner : MonoBehaviour
{
    [SerializeField] private GameObject _vfxPrefab;
    private GameObjectPool _pool;

    private void Awake()
    {
        _pool = new GameObjectPool(_vfxPrefab, poolRoot: transform, initialCapacity: 10, maxCount: 64);
    }

    public void PlayAt(Vector3 position)
    {
        GameObject vfx = _pool.Allocate(position, Quaternion.identity);
        _pool.Recycle(vfx);
    }

    private void OnDestroy()
    {
        _pool?.Dispose(); // 销毁池内空闲对象以及内部自建的收纳节点
    }
}
```

### 生命周期与注意事项

- **严禁弱类型或父类型回收**：`PoolKit.Recycle<T>(obj)` 会检查 `obj.GetType() == typeof(T)`；`PoolKit.Recycle(object)` 已显式禁用并报错，避免对象进入错误的泛型池。
- **非线程安全**：`FactoryObjectPool<T>` 与 `PoolKit` 均不做锁同步，应在主线程或调用方自行串行化的上下文中使用。
- **双重回收保护**：`FactoryObjectPool<T>` 在 `UNITY_EDITOR || DEVELOPMENT_BUILD` 下通过内部 `HashSet<T>` 触发 Fail-Fast 断言拦截重复回收；`GameObjectPool.Recycle` 在所有构建中都会拦截重复回收并返回 `false`。
- **GameObjectPool 回调范围**：`Allocate` / `Recycle` / `Prewarm` 会通过 `GetComponentsInChildren(includeInactive: true, ...)` 通知根节点及所有子节点上的 `IPoolable`。
- **切场景清理**：`PoolKit.Spawn` 使用的全局池不会自动随场景销毁，切换大场景或释放 Prefab 源资产前应调用 `PoolKit.ClearPrefabPool(prefab)` 或 `PoolKit.ClearAllPrefabPools()`。

---

## English

### Overview & Dependencies

`PoolKit` is a zero-dependency object pooling module (namespace `StellarFramework.Pool`, assembly `StellarFramework.PoolKit`) offering three tiers:

1. `PoolKit` static generic pools: zero-config pools for pure C# types (`where T : new()`, default `maxCount = 500`).
2. `FactoryObjectPool<T>`: configurable instance-level pool with custom create/allocate/recycle/destroy delegates.
3. `GameObjectPool` and `PoolKit.Spawn / Despawn`: Unity Prefab / `GameObject` pools.

### IPoolable Callbacks

Implement `IPoolable` on pooled C# classes or components on a Prefab hierarchy to receive automatic lifecycle hooks:

```csharp
using StellarFramework.Pool;

public sealed class BulletData : IPoolable
{
    public int Damage;
    public float Speed;

    public void OnAllocated()
    {
        Damage = 10;
        Speed = 20f;
    }

    public void OnRecycled()
    {
        Damage = 0;
        Speed = 0f;
    }
}
```

### 1. Pure C# Static Pool (`PoolKit`)

```csharp
using StellarFramework.Pool;

// Capacity and prewarming
PoolKit.SetMaxCount<BulletData>(256);
PoolKit.Prewarm<BulletData>(32);

// Allocate and recycle
BulletData data = PoolKit.Allocate<BulletData>();
int cached = PoolKit.GetCachedCount<BulletData>();
PoolKit.Recycle<BulletData>(data);

// Clear idle cache
PoolKit.Clear<BulletData>();
```

### 2. Custom Instance Pool (`FactoryObjectPool<T>`)

Use `FactoryObjectPool<T>` when objects require constructor arguments, explicit destruction logic, or isolated pool lifetimes:

```csharp
using System.Text;
using StellarFramework.Pool;

var sbPool = new FactoryObjectPool<StringBuilder>(
    factoryMethod: () => new StringBuilder(128),
    allocateMethod: sb => sb.Clear(),
    recycleMethod: sb => sb.Clear(),
    destroyMethod: null,
    maxCount: 64
);

sbPool.Prewarm(8);
StringBuilder sb = sbPool.Allocate();
sb.Append("score=");
bool pooled = sbPool.Recycle(sb); // Runs destroyMethod and returns false if at MaxCount
sbPool.SetMaxCount(32);           // Lowering MaxCount immediately destroys excess idle items
sbPool.Clear();
```

### 3. Prefab / GameObject Pooling

#### Option A: Global Prefab Pool via `PoolKit`

```csharp
using StellarFramework.Pool;
using UnityEngine;

public class BulletSpawner : MonoBehaviour
{
    [SerializeField] private GameObject _bulletPrefab;

    private void Start()
    {
        PoolKit.PrewarmPrefab(_bulletPrefab, count: 20, maxCount: 128);
    }

    public void Fire(Vector3 pos, Quaternion rot)
    {
        GameObject go = PoolKit.Spawn(_bulletPrefab, pos, rot);
        // Or fetch a component directly:
        // BulletView view = PoolKit.Spawn<BulletView>(_bulletPrefab, pos, rot);

        PoolKit.Despawn(go);
    }

    private void OnDestroy()
    {
        // Clear a single prefab pool, or call PoolKit.ClearAllPrefabPools() on scene unload
        PoolKit.ClearPrefabPool(_bulletPrefab);
    }
}
```

#### Option B: Dedicated `GameObjectPool` Instance

```csharp
using StellarFramework.Pool;
using UnityEngine;

public class EffectPoolOwner : MonoBehaviour
{
    [SerializeField] private GameObject _vfxPrefab;
    private GameObjectPool _pool;

    private void Awake()
    {
        _pool = new GameObjectPool(_vfxPrefab, poolRoot: transform, initialCapacity: 10, maxCount: 64);
    }

    public void PlayAt(Vector3 position)
    {
        GameObject vfx = _pool.Allocate(position, Quaternion.identity);
        _pool.Recycle(vfx);
    }

    private void OnDestroy()
    {
        _pool?.Dispose(); // Destroys cached idle instances and any auto-created pool root
    }
}
```

### Lifecycle & Pitfalls

- **Exact generic type required**: `PoolKit.Recycle<T>(obj)` enforces `obj.GetType() == typeof(T)`. Calling `PoolKit.Recycle(object)` is explicitly disabled and logs an error.
- **Single-threaded**: `FactoryObjectPool<T>` and `PoolKit` are not thread-safe; keep calls on the main thread or synchronize externally.
- **Double-recycle detection**: `FactoryObjectPool<T>` asserts on double recycle in `UNITY_EDITOR || DEVELOPMENT_BUILD`. `GameObjectPool.Recycle` rejects double recycles in all builds and returns `false`.
- **Hierarchy notification**: `GameObjectPool` invokes `IPoolable` across all active and inactive child components (`GetComponentsInChildren(includeInactive: true, ...)`).
- **Scene cleanup**: Global prefab pools in `PoolKit` outlive scene objects. Call `PoolKit.ClearPrefabPool(prefab)` or `PoolKit.ClearAllPrefabPools()` during major scene transitions or before unloading source prefab assets.
