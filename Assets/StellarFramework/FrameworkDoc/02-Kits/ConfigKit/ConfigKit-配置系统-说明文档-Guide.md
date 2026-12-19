# ConfigKit 配置系统说明文档 / ConfigKit Guide

## 中文

### 模块定位与分包层级

`ConfigKit`（命名空间 `StellarFramework`）提供两类配置能力：

1. **强类型配置表体系（推荐用于游戏数值表）**：`ConfigTable<TKey, TRow>`、`IConfigTableLoader`、`ConfigTableRegistry`、`ConfigTables`、`JsonConfigTableLoader`。
2. **键值与网络环境配置**：`ConfigKit`、`NormalConfig`、`NetConfig`、`ConfigCore`。

分包边界：

| 模块 | 包含内容 | 依赖 |
| --- | --- | --- |
| `ConfigKit.Core` | `IConfigTextSource`、`ConfigTextSources`、`StreamingAssetsConfigTextSource`、`ConfigPathUtility`、`IConfigTable`、`ConfigTable<TKey, TRow>`、`IConfigTableLoader`、`ConfigTableRegistry`、`ConfigTables` | 仅 UniTask，不依赖 `Newtonsoft.Json` |
| `ConfigKit.NewtonsoftJson` | `JsonConfigTableLoader`、`ConfigKit`、`ConfigCore`、`NormalConfig`、`NetConfig` | `ConfigKit.Core` + `Newtonsoft.Json` |
| `ResKit` 文本源适配 | `ResKitConfigTextSource` | `ConfigKit.Core` + `ResKit` |

### 强类型配置表（`ConfigTable<TKey, TRow>` / `JsonConfigTableLoader`）

- `ConfigTable<TKey, TRow>` 实现 `IConfigTable`，构建时一次性建立主键索引：
  - 遇到 `null` 行或重复主键时立即抛出 `InvalidOperationException`（Fail-Fast）。
  - 对外只暴露只读视图：`TableId`、`Count`、`Rows`（`IReadOnlyList<TRow>`）、`Map`（`IReadOnlyDictionary<TKey, TRow>`），查询方法为 `TryGet(TKey, out TRow)`、`GetRequired(TKey)`、`ContainsKey(TKey)`。
- `JsonConfigTableLoader` 实现 `IConfigTableLoader`，把 JSON 数组文件（兼容常规 JSON 数组与 Luban JSON 导出）反序列化为 `ConfigTable<TKey, TRow>`：
  - 通过链式 `RegisterTable<TKey, TRow>(tableId, relativePath, keySelector, comparer = null)` 注册表映射。
  - 底层文本读取委托给构造时传入的 `IConfigTextSource`（传 `null` 则使用 `ConfigTextSources.Default`）。
- `ConfigTables` 是全局静态门面，内部委托给默认 `ConfigTableRegistry`（需要测试隔离或多套隔离配置时可直接实例化 `ConfigTableRegistry`）：
  - `ConfigureLoader(IConfigTableLoader)`、`Register<TTable>(TTable)`、`LoadAsync<TTable>(tableId, ct)`、`ReloadAsync<TTable>(tableId, ct)`、`ReloadAllAsync(ct)`、`TryGet<TTable>(tableId, out TTable)`、`GetRequired<TTable>(tableId)`、`Clear()`、`event TableReloaded`。

### 文本来源与 `ResKitConfigTextSource`

1. **默认文本源（`StreamingAssetsConfigTextSource`）**：优先用 `File.ReadAllText` 读取 `Application.persistentDataPath/{relativePath}` 覆盖文件（兼容 WebGL，不走 `file://`），不存在时通过 `UnityWebRequest` 读取 `StreamingAssets` 并自动剥离 UTF-8 BOM。
2. **接入 ResKit / YooAsset / Addressables（`ResKitConfigTextSource`）**：
   - 构造参数：`(string customLoaderKey = null, Func<string, string> pathResolver = null, bool preferPersistentOverride = false, string ownerName = "ConfigKit.ResKit")`。
   - 一行替换为全局默认源：`ResKitConfigTextSource.InstallAsDefault(...)`。
   - 每次加载使用独立的短生命周期 `ResScope` 读取 `TextAsset`，读取文本后立即 `Dispose()` 释放句柄，既不让原始文本资产常驻内存，也确保热更后重载能拿到最新包内数据。

### 热重载模式（Hot Reload）

当资源热更新（如 YooAsset 切换新资源包）或后台将热修 JSON 写入 `Application.persistentDataPath` 后：

1. 调用 `await ConfigTables.ReloadAllAsync(ct)` 或单表 `await ConfigTables.ReloadAsync<ConfigTable<int, ItemRow>>("ItemTable", ct)`。
2. **原子替换**：若新表读取失败或返回 `null`，旧缓存表保持不变，不会破坏运行中状态。
3. 订阅 `ConfigTables.TableReloaded` 事件（参数 `(string tableId, IConfigTable newTable)`），通知持有派生索引或缓存的 Service 重建内部缓存。
4. 若同时使用了 `NormalConfig` / `NetConfig`，需先调用 `ConfigKit.ClearAll()` 再重新 `LoadNormalConfigAsync` / `LoadNetConfigAsync`。

### 可运行示例：强类型配表 + ResKit + 热重载

假设配置文件 `Configs/items.json` 内容为：

```json
[
  { "Id": 1001, "Name": "HealthPotion", "Price": 50 },
  { "Id": 1002, "Name": "ManaPotion", "Price": 80 }
]
```

C# 接入代码：

```csharp
using System.Threading;
using Cysharp.Threading.Tasks;
using StellarFramework;

public sealed class ItemRow
{
    public int Id;
    public string Name;
    public int Price;
}

public sealed class GameConfigBootstrap
{
    public async UniTask InitAsync(CancellationToken ct = default)
    {
        // 1. 接入 ResKit（例如 YooAsset 后端），并允许 persistentDataPath 覆盖
        ResKitConfigTextSource.InstallAsDefault(
            customLoaderKey: "YooAsset",
            pathResolver: relPath => $"Assets/GameRes/{relPath}",
            preferPersistentOverride: true);

        // 2. 注册 JSON 配表加载器
        var loader = new JsonConfigTableLoader()
            .RegisterTable<int, ItemRow>("ItemTable", "Configs/items.json", row => row.Id);
        ConfigTables.ConfigureLoader(loader);

        // 3. 监听热重载通知
        ConfigTables.TableReloaded += OnTableReloaded;

        // 4. 加载配置表
        var items = await ConfigTables.LoadAsync<ConfigTable<int, ItemRow>>("ItemTable", ct);
        ItemRow potion = items.GetRequired(1001);
        LogKit.Log($"Loaded item: {potion.Name}, Price={potion.Price}");
    }

    // 热更新完成后调用
    public async UniTask RefreshAfterHotUpdateAsync(CancellationToken ct = default)
    {
        int reloaded = await ConfigTables.ReloadAllAsync(ct);
        LogKit.Log($"Reloaded {reloaded} config tables.");
    }

    private void OnTableReloaded(string tableId, IConfigTable table)
    {
        if (tableId == "ItemTable" && table is ConfigTable<int, ItemRow> items)
        {
            LogKit.Log($"ItemTable updated, Count={items.Count}");
        }
    }
}
```

### 普通配置与网络环境配置（`ConfigKit` / `NormalConfig` / `NetConfig`）

适用于轻量键值配置和多环境 URL 路由（位于 `ConfigKit.NewtonsoftJson`）：

```csharp
// NormalConfig：按路径加载并缓存，支持 JSONPath 查询与写入 persistentDataPath 覆盖
NormalConfig gameplay = await ConfigKit.LoadNormalConfigAsync("Gameplay", "Config/gameplay.json");
float dropRate = gameplay.GetFloat("Drop.Rate", 1.0f);
gameplay.Set("LastTutorialStep", 3);
gameplay.Save(); // 主线程快照后异步落盘至 persistentDataPath

// NetConfig：按 Dev/Release 环境解析服务端点与占位符参数
NetConfig net = await ConfigKit.LoadNetConfigAsync("Net", "Config/net.json");
string url = net.GetUrl("GetUser", ("id", 1001));
```

### 常见坑与使用约束

- **重复主键直接抛异常**：`ConfigTable<TKey, TRow>` 构造时若表数据存在重复主键或 `null` 行会抛 `InvalidOperationException`，导表阶段应保证主键唯一。
- **未调用 `ConfigureLoader` 或 `RegisterTable`**：`ConfigTables.LoadAsync` 会抛出 `InvalidOperationException` / `KeyNotFoundException`。
- **同名配置不可映射不同路径**：`ConfigKit.LoadNormalConfigAsync` / `LoadNetConfigAsync` 绑定 `configName -> relativePath`；切换路径前必须先调用 `ConfigKit.ClearAll()`。
- **`Get*` 不会隐式加载**：`ConfigTables.GetRequired`、`ConfigKit.GetNormalConfig`、`ConfigKit.GetNetConfig` 仅查询已加载缓存。
- **手动注册的表不参与 `ReloadAllAsync`**：通过 `ConfigTables.Register(table)` 手动注入的表没有关联 Loader，`ReloadAllAsync()` 只重载通过 `LoadAsync` 加载过的表。

---

## English

### Overview & Package Layers

`ConfigKit` (namespace `StellarFramework`) provides two configuration tracks:

1. **Strongly-typed config tables (recommended for game balance tables)**: `ConfigTable<TKey, TRow>`, `IConfigTableLoader`, `ConfigTableRegistry`, `ConfigTables`, and `JsonConfigTableLoader`.
2. **Key-value & environment endpoint configs**: `ConfigKit`, `NormalConfig`, `NetConfig`, and `ConfigCore`.

Package boundaries:

| Module | Contents | Dependencies |
| --- | --- | --- |
| `ConfigKit.Core` | `IConfigTextSource`, `ConfigTextSources`, `StreamingAssetsConfigTextSource`, `ConfigPathUtility`, `IConfigTable`, `ConfigTable<TKey, TRow>`, `IConfigTableLoader`, `ConfigTableRegistry`, `ConfigTables` | UniTask only (no `Newtonsoft.Json`) |
| `ConfigKit.NewtonsoftJson` | `JsonConfigTableLoader`, `ConfigKit`, `ConfigCore`, `NormalConfig`, `NetConfig` | `ConfigKit.Core` + `Newtonsoft.Json` |
| `ResKit` text adapter | `ResKitConfigTextSource` | `ConfigKit.Core` + `ResKit` |

### Typed Config Tables (`ConfigTable<TKey, TRow>` / `JsonConfigTableLoader`)

- `ConfigTable<TKey, TRow>` implements `IConfigTable` and builds a read-only primary-key index at construction:
  - Fails fast with `InvalidOperationException` on duplicate keys or `null` rows.
  - Exposes `TableId`, `Count`, `Rows` (`IReadOnlyList<TRow>`), `Map` (`IReadOnlyDictionary<TKey, TRow>`), `TryGet(TKey, out TRow)`, `GetRequired(TKey)`, and `ContainsKey(TKey)`.
- `JsonConfigTableLoader` implements `IConfigTableLoader` and deserializes JSON array files (compatible with standard arrays and Luban JSON exports) into `ConfigTable<TKey, TRow>`:
  - Register mappings fluently with `RegisterTable<TKey, TRow>(tableId, relativePath, keySelector, comparer = null)`.
  - Reads raw text from the constructor's `IConfigTextSource` (falls back to `ConfigTextSources.Default` when `null`).
- `ConfigTables` is the global static facade backed by a default `ConfigTableRegistry` (instantiate `ConfigTableRegistry` directly for isolated tests or multi-domain registries):
  - `ConfigureLoader(IConfigTableLoader)`, `Register<TTable>(TTable)`, `LoadAsync<TTable>(tableId, ct)`, `ReloadAsync<TTable>(tableId, ct)`, `ReloadAllAsync(ct)`, `TryGet<TTable>(tableId, out TTable)`, `GetRequired<TTable>(tableId)`, `Clear()`, `event TableReloaded`.

### Text Sources & `ResKitConfigTextSource`

1. **Default (`StreamingAssetsConfigTextSource`)**: Reads user overrides from `Application.persistentDataPath/{relativePath}` via `File.ReadAllText` first (WebGL-safe, avoids `file://` UWR), then falls back to `StreamingAssets` via `UnityWebRequest` with automatic UTF-8 BOM stripping.
2. **ResKit / YooAsset / Addressables (`ResKitConfigTextSource`)**:
   - Constructor: `(string customLoaderKey = null, Func<string, string> pathResolver = null, bool preferPersistentOverride = false, string ownerName = "ConfigKit.ResKit")`.
   - Install as default in one line: `ResKitConfigTextSource.InstallAsDefault(...)`.
   - Each load creates a short-lived `ResScope`, loads `TextAsset`, extracts text, and immediately disposes the scope so raw text assets do not stay pinned in memory and hot-updated packages are picked up on reload.

### Hot-Reload Pattern

After a content hot update (e.g., YooAsset package update) or downloading patched JSON files into `Application.persistentDataPath`:

1. Call `await ConfigTables.ReloadAllAsync(ct)` or per-table `await ConfigTables.ReloadAsync<ConfigTable<int, ItemRow>>("ItemTable", ct)`.
2. **Atomic swap**: If loading fails or returns `null`, the existing cached table remains untouched.
3. Subscribe to `ConfigTables.TableReloaded` (`Action<string, IConfigTable>`) to rebuild derived runtime caches in services.
4. For `NormalConfig` / `NetConfig`, call `ConfigKit.ClearAll()` before re-calling `LoadNormalConfigAsync` / `LoadNetConfigAsync`.

### Runnable Example: Typed Table + ResKit + Hot Reload

Given `Configs/items.json`:

```json
[
  { "Id": 1001, "Name": "HealthPotion", "Price": 50 },
  { "Id": 1002, "Name": "ManaPotion", "Price": 80 }
]
```

C# setup:

```csharp
using System.Threading;
using Cysharp.Threading.Tasks;
using StellarFramework;

public sealed class ItemRow
{
    public int Id;
    public string Name;
    public int Price;
}

public sealed class GameConfigBootstrap
{
    public async UniTask InitAsync(CancellationToken ct = default)
    {
        // 1. Route config text reads through ResKit (e.g. YooAsset) with persistentDataPath override
        ResKitConfigTextSource.InstallAsDefault(
            customLoaderKey: "YooAsset",
            pathResolver: relPath => $"Assets/GameRes/{relPath}",
            preferPersistentOverride: true);

        // 2. Register JSON table mappings
        var loader = new JsonConfigTableLoader()
            .RegisterTable<int, ItemRow>("ItemTable", "Configs/items.json", row => row.Id);
        ConfigTables.ConfigureLoader(loader);

        // 3. Observe hot reloads
        ConfigTables.TableReloaded += OnTableReloaded;

        // 4. Load and query
        var items = await ConfigTables.LoadAsync<ConfigTable<int, ItemRow>>("ItemTable", ct);
        ItemRow potion = items.GetRequired(1001);
        LogKit.Log($"Loaded item: {potion.Name}, Price={potion.Price}");
    }

    public async UniTask RefreshAfterHotUpdateAsync(CancellationToken ct = default)
    {
        int reloaded = await ConfigTables.ReloadAllAsync(ct);
        LogKit.Log($"Reloaded {reloaded} config tables.");
    }

    private void OnTableReloaded(string tableId, IConfigTable table)
    {
        if (tableId == "ItemTable" && table is ConfigTable<int, ItemRow> items)
        {
            LogKit.Log($"ItemTable updated, Count={items.Count}");
        }
    }
}
```

### Key-Value & Environment Configs (`ConfigKit` / `NormalConfig` / `NetConfig`)

Provided by `ConfigKit.NewtonsoftJson`:

```csharp
// NormalConfig: cached JObject config with JSONPath lookup and persistentDataPath save override
NormalConfig gameplay = await ConfigKit.LoadNormalConfigAsync("Gameplay", "Config/gameplay.json");
float dropRate = gameplay.GetFloat("Drop.Rate", 1.0f);
gameplay.Set("LastTutorialStep", 3);
gameplay.Save(); // snapshots on main thread, writes asynchronously to persistentDataPath

// NetConfig: resolves Dev/Release service roots and parameterized routes
NetConfig net = await ConfigKit.LoadNetConfigAsync("Net", "Config/net.json");
string url = net.GetUrl("GetUser", ("id", 1001));
```

### Common Pitfalls

- **Duplicate keys throw immediately**: `ConfigTable<TKey, TRow>` throws `InvalidOperationException` on duplicate primary keys or `null` rows; enforce uniqueness in your export pipeline.
- **Missing loader/table registration**: Calling `ConfigTables.LoadAsync` without `ConfigureLoader` or `RegisterTable` throws `InvalidOperationException` / `KeyNotFoundException`.
- **Single path per config name**: `ConfigKit.LoadNormalConfigAsync` / `LoadNetConfigAsync` lock `configName -> relativePath`. Call `ConfigKit.ClearAll()` before rebinding a name to a different path.
- **No implicit loading on `Get*`**: `ConfigTables.GetRequired`, `ConfigKit.GetNormalConfig`, and `ConfigKit.GetNetConfig` only read already-loaded entries.
- **`Register()` tables are skipped by `ReloadAllAsync()`**: Only tables loaded through `IConfigTableLoader` via `LoadAsync` have reloaders registered.
