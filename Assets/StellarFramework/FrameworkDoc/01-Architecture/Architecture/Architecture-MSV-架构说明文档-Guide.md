# MSV 架构与启动管线 / MSV Architecture & Bootstrap

## 中文

StellarFramework 的核心层采用 **MSV（Model - Service - View）** 单向数据流，核心容器 `Architecture<T>` 位于 `Assets/StellarFramework/Runtime/Core/Architecture/StellarFramework.cs`，零外部包依赖，可单独导出使用。

### 1. 三层职责与访问边界

| 角色 | 基类 / 接口 | 允许做的事 | 禁止做的事 |
| --- | --- | --- | --- |
| **Model** | `AbstractModel` + `IReadOnlyModel` | 持有运行时状态、校验并更新自身字段 | 直接操作 UI / 场景对象、访问 Service |
| **Service** | `AbstractService` | 读写 Model、封装玩法规则、调用外部 Kit（网络/存档/音频等） | 持有场景 MonoBehaviour 引用 |
| **View** | `StellarView` / `StellarUIPanel` | 通过 `this.GetReadOnlyModel<T>()` 读状态、通过 `this.GetService<T>()` 触发行为 | 获取可写 `Model`、在 View 里写业务状态变更逻辑 |

View 只能拿到 `IReadOnlyArchitecture`，从编译期就阻止 View 调用 `GetModel<T>()` 直接改数据。

### 2. 架构生命周期状态机

`Architecture<T>` 显式维护 `ArchitectureState`：

`Uninitialized` → `Initializing` → `Initialized` → `Disposing` → `Disposed`

- **初始化顺序**：先调用 `InitModules()` 注册所有 Model 与 Service；先全部初始化 Model，再全部初始化 Service。
- **失败回滚**：任一模块的 `Init()` 抛异常时，已初始化模块会按逆序调用 `Deinit()` 回滚，状态恢复到 `Uninitialized`，不会留下半残实例。
- **销毁与重建**：调用 `Dispose()` 后按逆序反初始化所有模块并清空静态实例；再次访问 `MyApp.Interface` 会创建全新实例。进入 Play Mode（即使关闭了 Domain Reload）也会通过 `ArchitectureRuntimeReset` 自动重置静态缓存。

### 3. 两种 Model 写法（原生 C# vs BindableKit）

`BindableKit` 是可选的。你可以按团队习惯任选其一：

#### 方式 A：零额外 Kit，原生 C# 属性 + 事件

```csharp
using System;
using StellarFramework;

public interface IReadOnlyWalletModel : IReadOnlyModel
{
    int Gold { get; }
    event Action<int> OnGoldChanged;
}

public sealed class WalletModel : AbstractModel, IReadOnlyWalletModel
{
    public int Gold { get; private set; }
    public event Action<int> OnGoldChanged;

    public void SetGold(int value)
    {
        if (Gold == value) return;
        Gold = value;
        OnGoldChanged?.Invoke(Gold);
    }

    protected override void OnDeinit()
    {
        OnGoldChanged = null;
    }
}
```

#### 方式 B：搭配 `BindableKit`（推荐用于高频 UI 绑定）

```csharp
using StellarFramework;
using StellarFramework.Bindable;

public interface IReadOnlyBagModel : IReadOnlyModel
{
    IReadOnlyBindableProperty<int> Capacity { get; }
    IReadOnlyBindableList<string> Items { get; }
}

public sealed class BagModel : AbstractModel, IReadOnlyBagModel
{
    private readonly BindableProperty<int> _capacity = new BindableProperty<int>(20);
    private readonly BindableList<string> _items = new BindableList<string>();

    public IReadOnlyBindableProperty<int> Capacity => _capacity;
    public IReadOnlyBindableList<string> Items => _items;

    public void AddItem(string itemId) => _items.Add(itemId);
}
```

### 4. 五阶段启动基类（`StellarBootstrapBase`）

`StellarBootstrapBase` 把游戏启动拆成五个串行阶段，任一阶段抛出异常会进入 `StellarBootstrapState.Failed` 并回调 `OnBootstrapFailed(stageName, exception)`：

1. `OnConfigureLogging()` — 配置 `LogKit` 级别、模块 Channel 与文件落盘。
2. `OnConfigureServices()` — 配置 `SettingsKit`、`SaveKit`、`HttpKit`、`LocalizationKit` 等基础服务。
3. `OnInitializeResources()` — 协程阶段；初始化 `ResKit` 后端，热更项目在此先更新内容再加载代码。
4. `OnCreateAndInitArchitecture()` — 创建并 `Init()` 业务 `Architecture<T>`，返回其 `IDisposable` 句柄交由基类在退出时统一 `Dispose()`。
5. `OnGameReady()` — 协程阶段；打开首界面或加载主场景。

退出应用、销毁宿主或手动调用 `Shutdown()` 时，会先执行 `OnShutdown()`，再释放架构实例（幂等，重复调用安全）。

### 5. 常见坑位

- **切换账号/登出**：不要只清空个别字段。依次执行 `HttpKit.Logout()` → 关闭业务面板 → `GameApp.Interface.Dispose()` → 切换存档槽 → 重新 `GameApp.Interface.Init()`。
- **View 订阅泄漏**：继承 `StellarView` 时在 `OnBind` 订阅、`OnUnbind` 反注册；继承 `StellarUIPanel` 时统一用 `RegisterCleanup(...)` 托管。
- **循环依赖**：Service A 和 Service B 互相在 `OnInit()` 里拉取并调用对方容易造成状态未就绪，建议在 `OnInit()` 只缓存引用，真正交互放到业务方法调用期。

---

## English

StellarFramework uses a unidirectional **MSV (Model - Service - View)** architecture. The core container `Architecture<T>` lives in `Assets/StellarFramework/Runtime/Core/Architecture/StellarFramework.cs` with zero external package dependencies.

### 1. Layer Boundaries

| Layer | Base / Interface | Allowed | Disallowed |
| --- | --- | --- | --- |
| **Model** | `AbstractModel` + `IReadOnlyModel` | Hold runtime state and validate field mutations | Touch UI/scene objects or call Services |
| **Service** | `AbstractService` | Read/write Models, implement gameplay rules, call Kits | Hold scene `MonoBehaviour` references |
| **View** | `StellarView` / `StellarUIPanel` | Read via `this.GetReadOnlyModel<T>()`, trigger actions via `this.GetService<T>()` | Access writable `Model` types directly |

Views only see `IReadOnlyArchitecture`, enforcing read-only Model access at compile time.

### 2. Architecture State Machine

`Architecture<T>` tracks `ArchitectureState` explicitly:

`Uninitialized` → `Initializing` → `Initialized` → `Disposing` → `Disposed`

- **Initialization order**: `InitModules()` registers all Models and Services; all Models initialize first, followed by all Services.
- **Rollback on failure**: If any module throws during `Init()`, previously initialized modules roll back via `Deinit()` in reverse order and the state resets to `Uninitialized`.
- **Disposal & reset**: `Dispose()` deinitializes modules in reverse order and clears the static instance; the next `MyApp.Interface` access creates a fresh container. Domain-reload-disabled Play Mode is handled automatically via `ArchitectureRuntimeReset`.

### 3. Plain C# vs `BindableKit` Models

`BindableKit` is optional. Either style works cleanly with `IReadOnlyModel`:

#### Option A: Plain C# property + event (zero extra Kits)

```csharp
using System;
using StellarFramework;

public interface IReadOnlyWalletModel : IReadOnlyModel
{
    int Gold { get; }
    event Action<int> OnGoldChanged;
}

public sealed class WalletModel : AbstractModel, IReadOnlyWalletModel
{
    public int Gold { get; private set; }
    public event Action<int> OnGoldChanged;

    public void SetGold(int value)
    {
        if (Gold == value) return;
        Gold = value;
        OnGoldChanged?.Invoke(Gold);
    }

    protected override void OnDeinit()
    {
        OnGoldChanged = null;
    }
}
```

#### Option B: Reactive `BindableKit` (convenient for UI binding)

```csharp
using StellarFramework;
using StellarFramework.Bindable;

public interface IReadOnlyBagModel : IReadOnlyModel
{
    IReadOnlyBindableProperty<int> Capacity { get; }
    IReadOnlyBindableList<string> Items { get; }
}

public sealed class BagModel : AbstractModel, IReadOnlyBagModel
{
    private readonly BindableProperty<int> _capacity = new BindableProperty<int>(20);
    private readonly BindableList<string> _items = new BindableList<string>();

    public IReadOnlyBindableProperty<int> Capacity => _capacity;
    public IReadOnlyBindableList<string> Items => _items;

    public void AddItem(string itemId) => _items.Add(itemId);
}
```

### 4. Five-Stage Startup (`StellarBootstrapBase`)

`StellarBootstrapBase` runs five ordered stages and reports any unhandled exception to `OnBootstrapFailed(stageName, exception)` (setting `State = StellarBootstrapState.Failed`):

1. `OnConfigureLogging()` — Configure `LogKit` levels, channels, and optional file logging.
2. `OnConfigureServices()` — Configure `SettingsKit`, `SaveKit`, `HttpKit`, `LocalizationKit`, etc.
3. `OnInitializeResources()` — Coroutine stage; set up `ResKit` backends and optional YooAsset/HybridCLR updates.
4. `OnCreateAndInitArchitecture()` — Initialize your `Architecture<T>` and return its `IDisposable` so the base class disposes it on shutdown.
5. `OnGameReady()` — Coroutine stage; open the home panel or load the first gameplay scene.

On quit, destroy, or explicit `Shutdown()`, `OnShutdown()` runs first and then the architecture is disposed (idempotent).

### 5. Common Pitfalls

- **Account switch / logout**: Do not patch fields one by one. Run `HttpKit.Logout()`, close gameplay panels, call `GameApp.Interface.Dispose()`, switch save slot, and re-initialize `GameApp.Interface.Init()`.
- **Leaked View listeners**: Unsubscribe in `OnUnbind()` on `StellarView`, or register teardown callbacks with `RegisterCleanup(...)` on `StellarUIPanel`.
- **Service init cycles**: Cache sibling Service references in `OnInit()` if needed, but defer cross-service calls until runtime actions.
