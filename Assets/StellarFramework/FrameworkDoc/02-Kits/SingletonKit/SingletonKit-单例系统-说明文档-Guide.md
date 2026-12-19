# SingletonKit Guide / 单例系统说明文档

## 中文

### 定位与依赖

`SingletonKit` 是零框架依赖、运行时零反射的单例基础设施（命名空间 `StellarFramework`，运行时程序集 `StellarFramework.SingletonKit`，编辑器生成器程序集 `StellarFramework.Singleton.Editor`）。

- **架构分工**：常规业务 `Model` / `Service` 应注册在 MSV `Architecture<T>` 中；`SingletonKit` 仅用于引擎级或硬件桥接等真正全局唯一的系统（如 `AudioManager`）。
- **零反射设计**：`SingletonFactory` 在运行时不反射读取 `[Singleton]`，也不反射 `Activator.CreateInstance`。编辑器工具 `SingletonGenerator` 会在脚本重载后与构建前（`IPreprocessBuildWithReport`）扫描所有带 `[Singleton]` 的类型，生成 `Assets/Generated/StellarFramework/SingletonRegister/SingletonRegister.cs`，在 `SubsystemRegistration` 阶段静态注入 `SingletonMetadata` 与纯 C# 创建器。

### 核心类型与生命周期模式

| 类型 / 特性 | 说明 |
| --- | --- |
| `ISingleton` | 单例接口，定义 `void OnSingletonInit()`（首次成功注册时调用一次） |
| `Singleton<T>` | 纯 C# 单例基类（`where T : Singleton<T>, new()`），通过 `T.Instance` 访问 |
| `MonoSingleton<T>` | `MonoBehaviour` 单例基类，`Awake()` 自动 `Register`，`OnDestroy()` 自动 `Unregister`，提供 `protected bool IsInitialized` |
| `[Singleton(...)]` | 声明 `resourcePath`（Resources 下 Prefab 路径，不含扩展名）、`lifeCycle`（`Global` / `Scene`）、`useContainer`（是否挂到 `[SingletonContainer]`） |
| `SingletonFactory` | 静态工厂：`GetSingleton<T>()`、`TryGetRegisteredSingleton<T>(out T)`、`Register`、`Unregister`、`RegisterMetadata`、`RegisterPureSingletonCreator`、`ClearAll()` |

#### `SingletonLifeCycle` 区别

- **`SingletonLifeCycle.Global`**：首次访问 `Instance` 时自动懒创建；`MonoSingleton` 会自动 `DontDestroyOnLoad`（`useContainer = true` 时统一挂载在 `[SingletonContainer]` 下）；若指定了 `resourcePath`，则通过 `Resources.Load<GameObject>` 实例化。
- **`SingletonLifeCycle.Scene`**：禁止自动创建，也绝不执行 `FindObjectOfType` 兜底；必须提前放置在场景中由 `Awake()` 注册；访问时若未注册直接报错并返回 `null`；随场景卸载销毁。

### 定义与使用示例

```csharp
using StellarFramework;
using UnityEngine;

// 1) 纯 C# 全局单例（必须标注 [Singleton] 并保留公共无参构造函数）
[Singleton(lifeCycle: SingletonLifeCycle.Global)]
public sealed class DeviceBridge : Singleton<DeviceBridge>
{
    public override void OnSingletonInit()
    {
        Debug.Log("[DeviceBridge] Initialized");
    }
}

// 2) 全局 MonoSingleton（可从 Resources 预制体自动创建）
[Singleton(resourcePath: "Prefabs/InputRouter", lifeCycle: SingletonLifeCycle.Global, useContainer: true)]
public sealed class InputRouter : MonoSingleton<InputRouter>
{
    public override void OnSingletonInit()
    {
        base.OnSingletonInit();
        Debug.Log("[InputRouter] Ready");
    }
}

// 3) 场景级 MonoSingleton（必须预先挂载在场景中）
[Singleton(lifeCycle: SingletonLifeCycle.Scene)]
public sealed class BattleSceneAnchor : MonoSingleton<BattleSceneAnchor>
{
    protected override void Awake()
    {
        base.Awake(); // 必须保留 base.Awake() 以完成注册
    }

    protected override void OnDestroy()
    {
        base.OnDestroy(); // 必须保留 base.OnDestroy() 以完成反注册
    }
}

// 4) 安全访问与销毁期检查
public class SingletonCaller : MonoBehaviour
{
    private void Start()
    {
        DeviceBridge bridge = DeviceBridge.Instance;
        BattleSceneAnchor anchor = BattleSceneAnchor.Instance;
    }

    private void OnDestroy()
    {
        // 销毁期切勿直接访问 Global 单例的 .Instance，避免误触发懒创建
        if (SingletonFactory.TryGetRegisteredSingleton<InputRouter>(out InputRouter router))
        {
            Debug.Log($"Cleaning up against {router.name}");
        }
    }
}
```

### 静态注册表生成

- 新增或修改 `[Singleton]` 类型后，`SingletonGenerator` 会在域重载及构建前自动更新 `Assets/Generated/StellarFramework/SingletonRegister/SingletonRegister.cs`；也可通过 ToolsHub 或代码调用 `StellarFramework.Editor.SingletonGenerator.Generate()` 手动生成。
- 单元测试或脱离生成器的特殊运行时环境，可手动调用 `SingletonFactory.RegisterMetadata(...)` 与 `SingletonFactory.RegisterPureSingletonCreator(...)`。

### 生命周期与注意事项

- **缺少元数据直接阻断**：未标注 `[Singleton]` 或未生成 `SingletonRegister.cs` 时，访问 `Instance` 在 Editor / Development Build 会触发断言失败，在 Release 会报错并阻断创建（无隐式默认兜底）。
- **严格主线程约束**：在非主线程访问 `GetSingleton<T>()` 会直接抛出 `InvalidOperationException`；非主线程 `Register` 会报错并被拒绝。
- **退出期保护**：`Application.quitting` 触发后，`GetSingleton<T>()` 统一返回 `null`，防止退出时产生幽灵对象。但在普通 `OnDestroy` 期间仍应使用 `SingletonFactory.TryGetRegisteredSingleton<T>(out var inst)`。
- **重复 `MonoSingleton` 处理**：场景中若出现重复的 `MonoSingleton` 实例，`SingletonFactory.Register` 会保留首个已注册实例并自动销毁新对象的 `GameObject`。
- **子类重写 `Awake` / `OnDestroy`**：继承 `MonoSingleton<T>` 时若重写 `Awake()` 或 `OnDestroy()`，务必调用 `base.Awake()` 与 `base.OnDestroy()`。

---

## English

### Overview & Dependencies

`SingletonKit` is a zero-dependency, zero-reflection-at-runtime singleton system (namespace `StellarFramework`, runtime assembly `StellarFramework.SingletonKit`, editor generator assembly `StellarFramework.Singleton.Editor`).

- **Architectural boundary**: put regular gameplay Models and Services inside MSV `Architecture<T>`; reserve `SingletonKit` for true engine/infrastructure singletons (such as `AudioManager`).
- **Zero-reflection runtime**: `SingletonFactory` never inspects `[Singleton]` or calls `Activator.CreateInstance` at runtime. In the Editor, `SingletonGenerator` (`IPreprocessBuildWithReport`) scans `[Singleton]` types on script reload and pre-build, generating `Assets/Generated/StellarFramework/SingletonRegister/SingletonRegister.cs` to statically register `SingletonMetadata` and pure C# factories during `SubsystemRegistration`.

### Core Types & Lifecycle Modes

| Type / Attribute | Description |
| --- | --- |
| `ISingleton` | Interface declaring `void OnSingletonInit()` (invoked once on first successful registration) |
| `Singleton<T>` | Pure C# singleton base (`where T : Singleton<T>, new()`), accessed via `T.Instance` |
| `MonoSingleton<T>` | `MonoBehaviour` singleton base; registers in `Awake()`, unregisters in `OnDestroy()`, exposes `protected bool IsInitialized` |
| `[Singleton(...)]` | Declares `resourcePath` (Resources prefab path without extension), `lifeCycle` (`Global` / `Scene`), and `useContainer` (parent under `[SingletonContainer]`) |
| `SingletonFactory` | Static factory: `GetSingleton<T>()`, `TryGetRegisteredSingleton<T>(out T)`, `Register`, `Unregister`, `RegisterMetadata`, `RegisterPureSingletonCreator`, `ClearAll()` |

#### `SingletonLifeCycle` Modes

- **`SingletonLifeCycle.Global`**: lazily created on first `Instance` access; `MonoSingleton` receives `DontDestroyOnLoad` (optionally parented under `[SingletonContainer]` when `useContainer = true`); instantiates from `Resources.Load<GameObject>(resourcePath)` if `resourcePath` is set.
- **`SingletonLifeCycle.Scene`**: never auto-created and never falls back to `FindObjectOfType`; must exist in the scene and register in `Awake()`; logs an error and returns `null` if accessed while absent; destroyed on scene unload.

### Minimal Example

```csharp
using StellarFramework;
using UnityEngine;

// 1) Pure C# Global singleton (requires [Singleton] and public parameterless constructor)
[Singleton(lifeCycle: SingletonLifeCycle.Global)]
public sealed class DeviceBridge : Singleton<DeviceBridge>
{
    public override void OnSingletonInit()
    {
        Debug.Log("[DeviceBridge] Initialized");
    }
}

// 2) Global MonoSingleton loaded from a Resources prefab
[Singleton(resourcePath: "Prefabs/InputRouter", lifeCycle: SingletonLifeCycle.Global, useContainer: true)]
public sealed class InputRouter : MonoSingleton<InputRouter>
{
    public override void OnSingletonInit()
    {
        base.OnSingletonInit();
        Debug.Log("[InputRouter] Ready");
    }
}

// 3) Scene-bound MonoSingleton (must be placed in the scene)
[Singleton(lifeCycle: SingletonLifeCycle.Scene)]
public sealed class BattleSceneAnchor : MonoSingleton<BattleSceneAnchor>
{
    protected override void Awake()
    {
        base.Awake(); // Required to register with SingletonFactory
    }

    protected override void OnDestroy()
    {
        base.OnDestroy(); // Required to unregister from SingletonFactory
    }
}

// 4) Safe access & teardown check
public class SingletonCaller : MonoBehaviour
{
    private void Start()
    {
        DeviceBridge bridge = DeviceBridge.Instance;
        BattleSceneAnchor anchor = BattleSceneAnchor.Instance;
    }

    private void OnDestroy()
    {
        // Avoid triggering lazy creation during teardown
        if (SingletonFactory.TryGetRegisteredSingleton<InputRouter>(out InputRouter router))
        {
            Debug.Log($"Cleaning up against {router.name}");
        }
    }
}
```

### Static Registry Generation

- After adding or modifying `[Singleton]` attributes, `SingletonGenerator` automatically updates `Assets/Generated/StellarFramework/SingletonRegister/SingletonRegister.cs` on script reload and pre-build. You can also run it manually via ToolsHub or `StellarFramework.Editor.SingletonGenerator.Generate()`.
- For isolated unit tests, inject entries directly using `SingletonFactory.RegisterMetadata(...)` and `SingletonFactory.RegisterPureSingletonCreator(...)`.

### Lifecycle & Pitfalls

- **Missing metadata fails fast**: accessing `Instance` without generated metadata asserts in Editor / Development builds and logs an error + returns `null` in Release (no implicit fallback).
- **Main-thread only**: calling `GetSingleton<T>()` off the main thread throws `InvalidOperationException`; off-thread `Register` logs an error and aborts.
- **Shutdown safety**: `GetSingleton<T>()` returns `null` once `Application.quitting` fires. In `OnDestroy` of other objects, prefer `SingletonFactory.TryGetRegisteredSingleton<T>(out var inst)` to avoid accidental lazy creation.
- **Duplicate `MonoSingleton`s**: `SingletonFactory.Register` keeps the first registered instance and destroys the duplicate component's `GameObject`.
- **Always call `base`**: any `MonoSingleton<T>` subclass overriding `Awake()` or `OnDestroy()` must call `base.Awake()` and `base.OnDestroy()`.
