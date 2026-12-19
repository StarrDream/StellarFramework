# BindableKit Guide / 数据绑定说明文档

## 中文

### 定位与依赖

`BindableKit` 提供轻量可观察值与集合（命名空间 `StellarFramework.Bindable`，程序集 `StellarFramework.BindableKit`，依赖 `EventKit` 和 `LogKit`），适合在 MSV 架构中由 `Model` 私有持有可变状态，并向 `View` 暴露只读观察契约。

| 可变实现（Model 内部持有） | 只读接口（对 View 暴露） | 变更回调参数 |
| --- | --- | --- |
| `BindableProperty<T>` | `IReadOnlyBindableProperty<T>` | `Action<T>` |
| `BindableList<T>` | `IReadOnlyBindableList<T>`（继承 `IReadOnlyList<T>`） | `Action<ListEvent<T>>` |
| `BindableDictionary<K, V>` | `IReadOnlyBindableDictionary<K, V>`（继承 `IReadOnlyDictionary<K, V>`） | `Action<DictEvent<K, V>>` |

`BindableExtensions` 还提供 `value.ToBindable()` 与 `enumerable.ToBindableList()` 便捷扩展（`ToBindableList` 复制快照，与源集合独立）。

### 在 MSV 架构中的标准用法

```csharp
using StellarFramework;
using StellarFramework.Bindable;
using StellarFramework.Event;

// 1) View 可见的只读 Model 契约：仅暴露 IReadOnlyBindable*
public interface IPlayerReadOnlyModel : IReadOnlyModel
{
    IReadOnlyBindableProperty<int> Hp { get; }
    IReadOnlyBindableList<string> Buffs { get; }
    IReadOnlyBindableDictionary<int, int> Inventory { get; }
}

// 2) Model 实现：私有持有可变集合，Deinit 时统一断开订阅
public sealed class PlayerModel : IModel, IPlayerReadOnlyModel
{
    public IArchitecture Architecture { get; set; }

    public readonly BindableProperty<int> HpProp = new BindableProperty<int>(100);
    public readonly BindableList<string> BuffList = new BindableList<string>();
    public readonly BindableDictionary<int, int> InventoryDict = new BindableDictionary<int, int>();

    public IReadOnlyBindableProperty<int> Hp => HpProp;
    public IReadOnlyBindableList<string> Buffs => BuffList;
    public IReadOnlyBindableDictionary<int, int> Inventory => InventoryDict;

    public void Init() { }

    public void Deinit()
    {
        HpProp.UnRegisterAll();
        BuffList.UnRegisterAll();
        InventoryDict.UnRegisterAll();
    }
}
```

### 订阅、初始化回调与清理

```csharp
using StellarFramework.Bindable;
using StellarFramework.Event;
using UnityEngine;

public class PlayerHud : MonoBehaviour
{
    private IUnRegister _buffHandle;
    private IUnRegister _invHandle;

    public void Bind(IPlayerReadOnlyModel model)
    {
        // RegisterWithInitValue：先完成注册，再立刻用当前值执行一次回调
        model.Hp
            .RegisterWithInitValue(OnHpChanged)
            .UnRegisterWhenGameObjectDestroyed(this);

        // BindableList 增量订阅
        _buffHandle = model.Buffs.Register(OnBuffChanged);

        // BindableDictionary 增量订阅
        _invHandle = model.Inventory.Register(OnInventoryChanged);
    }

    private void OnDestroy()
    {
        _buffHandle?.UnRegister();
        _invHandle?.UnRegister();
    }

    private void OnHpChanged(int hp) => Debug.Log($"HP = {hp}");

    private void OnBuffChanged(ListEvent<string> e)
    {
        // e.Type: Add / Remove / Clear / Replace
        // 注意：NotifyRefresh() 会发送 Type=Replace 且 Index=-1，应视为整体刷新
        if (e.Type == ListEventType.Replace && e.Index < 0)
        {
            RebuildBuffUI();
            return;
        }
    }

    private void OnInventoryChanged(DictEvent<int, int> e)
    {
        // e.Type: Add / Remove / Clear / Update（e.Key / e.Value / e.OldValue）
    }

    private void RebuildBuffUI() { }
}
```

> 在 `StellarUIPanel` 中可直接用 `RegisterCleanup(model.Hp.RegisterWithInitValue(OnHpChanged).UnRegister);`，面板关闭或销毁时会自动注销。

### 常用控制方法速查

- **`BindableProperty<T>`**：
  - `Value`：按 `EqualityComparer<T>.Default` 比较，新旧值相等时不通知。
  - `SetValueWithoutNotify(T)`：静默写入（适合反序列化或批量初始化）。
  - `SetValueForceNotify(T)`：即使值相等也强制通知。
  - `Notify()`：不改值，按当前值通知所有订阅者。
  - `UnRegisterAll()`：注销全部订阅者。
- **`BindableList<T>`**：`Add`、`Remove`、`RemoveAt`、`this[index] = value`、`Clear`、`Contains`、`IndexOf`、`NotifyRefresh()`、`UnRegisterAll()`。
- **`BindableDictionary<K, V>`**：`Add(k, v)`（键已存在时报错且不覆盖）、`this[k] = v`（存在发 `Update`，不存在等价于 `Add`）、`Remove(k)`、`Clear()`、`TryGetValue`、`ContainsKey`、`NotifyRefresh()`、`UnRegisterAll()`。

### 生命周期与注意事项

- **同步单线程 + 严格禁止回调内重入修改**：在 `BindableProperty` / `BindableList` / `BindableDictionary` 的通知回调中再次修改同一对象或递归 `Notify()` 会被阻断并输出 `LogKit.LogError`。如需连锁变更，请延迟到本轮通知结束后执行。
- **遍历期间注销安全**：在回调内部调用 `IUnRegister.UnRegister()` 或 `UnRegisterAll()` 会先打标，待当前通知遍历结束后统一摘除并回池。
- **零临时列表分配**：内部使用双向链表 + 池化 `ObserverNode` 派发通知，派发阶段不产生 `ToArray()` 拷贝 GC。
- **`NotifyRefresh()` 语义**：`BindableList.NotifyRefresh()` 发送 `Replace` + `Index = -1`；`BindableDictionary.NotifyRefresh()` 发送 `Update` + `default(K)`。消费端不要把它们当作普通单项修改。
- **只读边界**：切勿在 `IReadOnlyModel` 接口中直接暴露 `BindableProperty<T>`、`BindableList<T>` 或 `BindableDictionary<K, V>`。

---

## English

### Overview & Dependencies

`BindableKit` provides lightweight observable values and collections (namespace `StellarFramework.Bindable`, assembly `StellarFramework.BindableKit`, depends on `EventKit` and `LogKit`). In MSV architecture, Models own the mutable bindables privately and expose only the read-only contracts to Views.

| Mutable Type (Model internal) | Read-Only Contract (View-facing) | Callback Signature |
| --- | --- | --- |
| `BindableProperty<T>` | `IReadOnlyBindableProperty<T>` | `Action<T>` |
| `BindableList<T>` | `IReadOnlyBindableList<T>` (`: IReadOnlyList<T>`) | `Action<ListEvent<T>>` |
| `BindableDictionary<K, V>` | `IReadOnlyBindableDictionary<K, V>` (`: IReadOnlyDictionary<K, V>`) | `Action<DictEvent<K, V>>` |

`BindableExtensions` adds `value.ToBindable()` and `enumerable.ToBindableList()` (`ToBindableList` copies items into an independent list).

### MSV Pattern

```csharp
using StellarFramework;
using StellarFramework.Bindable;

// 1) Read-only contract visible to Views
public interface IPlayerReadOnlyModel : IReadOnlyModel
{
    IReadOnlyBindableProperty<int> Hp { get; }
    IReadOnlyBindableList<string> Buffs { get; }
    IReadOnlyBindableDictionary<int, int> Inventory { get; }
}

// 2) Model owns mutable bindables and clears observers in Deinit
public sealed class PlayerModel : IModel, IPlayerReadOnlyModel
{
    public IArchitecture Architecture { get; set; }

    public readonly BindableProperty<int> HpProp = new BindableProperty<int>(100);
    public readonly BindableList<string> BuffList = new BindableList<string>();
    public readonly BindableDictionary<int, int> InventoryDict = new BindableDictionary<int, int>();

    public IReadOnlyBindableProperty<int> Hp => HpProp;
    public IReadOnlyBindableList<string> Buffs => BuffList;
    public IReadOnlyBindableDictionary<int, int> Inventory => InventoryDict;

    public void Init() { }

    public void Deinit()
    {
        HpProp.UnRegisterAll();
        BuffList.UnRegisterAll();
        InventoryDict.UnRegisterAll();
    }
}
```

### Subscribing, Initial Value & Cleanup

```csharp
using StellarFramework.Bindable;
using StellarFramework.Event;
using UnityEngine;

public class PlayerHud : MonoBehaviour
{
    private IUnRegister _buffHandle;
    private IUnRegister _invHandle;

    public void Bind(IPlayerReadOnlyModel model)
    {
        // RegisterWithInitValue registers first, then invokes the callback once with the current value
        model.Hp
            .RegisterWithInitValue(OnHpChanged)
            .UnRegisterWhenGameObjectDestroyed(this);

        // Incremental collection subscriptions
        _buffHandle = model.Buffs.Register(OnBuffChanged);
        _invHandle = model.Inventory.Register(OnInventoryChanged);
    }

    private void OnDestroy()
    {
        _buffHandle?.UnRegister();
        _invHandle?.UnRegister();
    }

    private void OnHpChanged(int hp) => Debug.Log($"HP = {hp}");

    private void OnBuffChanged(ListEvent<string> e)
    {
        // e.Type: Add / Remove / Clear / Replace
        // NotifyRefresh() emits Type=Replace with Index=-1 for full-view refresh
        if (e.Type == ListEventType.Replace && e.Index < 0)
        {
            RebuildBuffUI();
            return;
        }
    }

    private void OnInventoryChanged(DictEvent<int, int> e)
    {
        // e.Type: Add / Remove / Clear / Update (e.Key / e.Value / e.OldValue)
    }

    private void RebuildBuffUI() { }
}
```

> Inside `StellarUIPanel`, pass cleanup directly via `RegisterCleanup(model.Hp.RegisterWithInitValue(OnHpChanged).UnRegister);` so subscriptions detach on `OnClose` / `OnDestroy`.

### Control API Summary

- **`BindableProperty<T>`**:
  - `Value`: skips notification if `EqualityComparer<T>.Default.Equals(oldVal, newVal)` is true.
  - `SetValueWithoutNotify(T)`: updates silently (deserialization / batch init).
  - `SetValueForceNotify(T)`: updates and notifies even when equal.
  - `Notify()` / `UnRegisterAll()`.
- **`BindableList<T>`**: `Add`, `Remove`, `RemoveAt`, `this[index] = value`, `Clear`, `Contains`, `IndexOf`, `NotifyRefresh()`, `UnRegisterAll()`.
- **`BindableDictionary<K, V>`**: `Add(k, v)` (logs error without overwriting existing key), `this[k] = v` (`Update` if key exists, `Add` otherwise), `Remove(k)`, `Clear()`, `TryGetValue`, `ContainsKey`, `NotifyRefresh()`, `UnRegisterAll()`.

### Lifecycle & Pitfalls

- **Synchronous & no re-entrant mutation**: mutating or calling `Notify()` on the same bindable inside its own callback is blocked with `LogKit.LogError`. Defer chained mutations until after the current notification completes.
- **Safe unregister during iteration**: calling `UnRegister()` or `UnRegisterAll()` inside a callback marks nodes for deferred deletion and recycles them once traversal ends.
- **Zero snapshot allocation**: observers are stored in a pooled doubly-linked list (`ObserverNode`), avoiding temporary array allocations during dispatch.
- **`NotifyRefresh()` sentinel values**: `BindableList.NotifyRefresh()` sends `Replace` with `Index = -1`; `BindableDictionary.NotifyRefresh()` sends `Update` with `default(K)`. Handle these as full refreshes rather than single-item edits.
- **Keep Views read-only**: never expose mutable `BindableProperty<T>`, `BindableList<T>`, or `BindableDictionary<K, V>` on an `IReadOnlyModel` interface.
