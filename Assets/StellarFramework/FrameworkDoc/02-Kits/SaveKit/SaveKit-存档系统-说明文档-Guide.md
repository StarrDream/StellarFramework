# SaveKit 存档系统说明文档 / SaveKit Guide

## 中文

### 定位与核心模型

`SaveKit`（命名空间 `StellarFramework`）是按业务域分区的本地存档系统：

- 一个存档槽位（Slot）由多个带稳定 ID 的分区（`ISaveSection`）组成。
- 框架负责二进制容器打包、校验和、`.tmp` -> 校验 -> `.sav` / `.bak` 事务轮转、损坏自动回退备份、版本迁移链与拓扑恢复顺序（`RestoreAfter`）。
- 业务只负责纯数据 DTO 的 `Capture`、`Validate`、`Restore` 与迁移步骤；**严禁直接序列化 `GameObject`、`Component`、`ScriptableObject`、`Delegate` 或 `TimerHandle`**。
- 内置操作闸门（Operation Gate）：并发调用 `SaveAsync` / `LoadAsync` / `DeleteAsync` 时，后者直接返回 `SaveErrorCode.Busy`，不会破坏现有存档。

### 初始化与存储 / 序列化器配置

```csharp
using StellarFramework;
using StellarFramework.SaveKitAdapters.NewtonsoftJson; // 可选：导入 SaveKit.NewtonsoftJson 时使用

SaveKit.Initialize(builder => builder
    .UseStorage(new FileSystemSaveStorage()) // 可换为 PlayerPrefsSaveStorage 或 InMemorySaveStorage
    .UseSerializer(new NewtonsoftJsonSaveSerializer())
    .SetDefaultSerializer("newtonsoft-json") // 默认自带 "unity-json" 与 "raw-bytes"
    .SetApplicationVersion("2.1.1")
    .Configure(options =>
    {
        options.MissingSectionPolicy = MissingSectionPolicy.UseDefault;
        options.UnknownSectionPolicy = UnknownSectionPolicy.Preserve;
        options.AutoRecoverBackup = true;
        options.ValidateAfterCapture = true;
    }));
```

#### 内置存储后端（`ISaveStorage`）

| 存储类 | 适用场景 | 机制说明 |
| --- | --- | --- |
| `FileSystemSaveStorage(string rootPath = null)` | 桌面/移动端（默认） | 根目录默认 `Application.persistentDataPath/Saves`。使用 `.tmp`（`FileOptions.WriteThrough`）写完再校验，随后通过 `File.Replace`（不支持时回退安全复制）将旧 `.sav` 轮转为 `.bak`、`.tmp` 提升为 `.sav`。 |
| `PlayerPrefsSaveStorage(string keyPrefix = "StellarSave_")` | WebGL / 小游戏 / 无文件系统沙箱 | 以 Base64 存入 `PlayerPrefs`，维护槽位索引键，完整保留 `.tmp` / `.sav` / `.bak` 轮转与备份恢复语义。 |
| `InMemorySaveStorage` | EditMode 单元测试 / 故障注入 | 内存字典存储，提供 `FailWrite`、`FailCommit`、`FailRead`、`GetBytes`、`SetBytes` 方便模拟断写与坏档。 |

#### 内置序列化器（`ISaveSerializer`）

- `UnityJsonSaveSerializer`（ID: `"unity-json"`，默认内置）：基于 `JsonUtility`，零外部依赖，`SaveSerializerCapabilities.None`（主线程执行）。
- `RawBytesSaveSerializer`（ID: `"raw-bytes"`，默认内置）：直接读写 `byte[]`，声明 `BackgroundExecution | ThreadSafe`。
- `NewtonsoftJsonSaveSerializer`（ID: `"newtonsoft-json"`，命名空间 `StellarFramework.SaveKitAdapters.NewtonsoftJson`）：可选 Adapter，固定 `TypeNameHandling.None`、`MetadataPropertyHandling.Ignore`、`MaxDepth = 64`，安全防 `$type` 反序列化攻击。

### 注册分区：快捷委托 vs 自定义 `ISaveSection`

#### 1. 零样板快捷注册（`SaveKit.RegisterSimple`）

适合无需自定义校验、默认值或恢复依赖的简单 DTO：

```csharp
[System.Serializable]
public sealed class ProgressDto
{
    public int Chapter;
    public long Gold;
}

int currentChapter = 1;
long currentGold = 500;

SaveKit.RegisterSimple<ProgressDto>(
    sectionId: "progress",
    capture: () => new ProgressDto { Chapter = currentChapter, Gold = currentGold },
    restore: data =>
    {
        currentChapter = data?.Chapter ?? 1;
        currentGold = data?.Gold ?? 0;
    },
    schemaVersion: 1);
```

#### 2. 自定义 `SaveSection<TData>`（实现 `ISaveSection<TData>` / `ISaveSection`）

适合需要数据校验（`Validate`）、缺失回退（`MissingPolicy` + `CreateDefault`）或依赖顺序（`RestoreAfter`）的核心业务域：

```csharp
using System.Collections.Generic;
using StellarFramework;

[System.Serializable]
public sealed class PlayerDataV2
{
    public long Money;
    public int Level;
}

public sealed class PlayerSaveSection : SaveSection<PlayerDataV2>
{
    public override SaveSectionId Id => SaveSectionId.From("player");
    public override int SchemaVersion => 2;
    public override MissingSectionPolicy MissingPolicy => MissingSectionPolicy.UseDefault;
    public override IReadOnlyList<SaveSectionId> RestoreAfter => new[] { SaveSectionId.From("world") };

    public long Money { get; private set; }
    public int Level { get; private set; } = 1;

    public override PlayerDataV2 Capture(SaveCaptureContext context)
        => new PlayerDataV2 { Money = Money, Level = Level };

    public override PlayerDataV2 CreateDefault(SaveRestoreContext context)
        => new PlayerDataV2 { Money = 0, Level = 1 };

    public override SaveValidationResult Validate(PlayerDataV2 data, SaveValidationContext context)
    {
        if (data == null) return SaveValidationResult.Invalid("NullData", "Player data is null.");
        if (data.Money < 0) return SaveValidationResult.Invalid("Money", "Money cannot be negative.");
        if (data.Level < 1) return SaveValidationResult.Invalid("Level", "Level must be >= 1.");
        return SaveValidationResult.Valid();
    }

    public override void Restore(PlayerDataV2 data, SaveRestoreContext context)
    {
        Money = data.Money;
        Level = data.Level;
    }
}
```

### 保存、加载、列表与删除

```csharp
using Cysharp.Threading.Tasks;
using StellarFramework;

public async UniTask SaveAndLoadExampleAsync()
{
    if (!SaveKit.IsInitialized) SaveKit.Initialize();

    SaveResult saveResult = await SaveKit.SaveAsync("slot-01");
    if (!saveResult.IsSuccess)
    {
        LogKit.LogError($"Save failed: {saveResult.ErrorCode} - {saveResult.ErrorMessage}");
        return;
    }

    // 仅读取元数据索引，不反序列化各 Section Payload
    var slots = await SaveKit.GetSlotsAsync();

    SaveResult loadResult = await SaveKit.LoadAsync("slot-01");
    if (loadResult.Status == SaveOperationStatus.SuccessWithBackupRecovery)
    {
        LogKit.LogWarning("Main save was corrupted; recovered from .bak.");
    }
    else if (!loadResult.IsSuccess)
    {
        LogKit.LogError($"Load failed: {loadResult.ErrorCode} - {loadResult.ErrorMessage}");
    }

    // 删除槽位（同时移除 .sav / .bak / .tmp）
    await SaveKit.DeleteAsync("slot-01");
}
```

> 排查坏档或性能瓶颈可读取 `saveResult.Diagnostics` 或 `SaveKit.GetDiagnostics()`；验证旧档迁移而不改动运行时状态可使用 `SaveKit.RunMigrationDryRunAsync(snapshot)`。

### 版本迁移（Schema Migration）

每个 Section 维护独立的 `SchemaVersion`（与 `ApplicationVersion` 解耦）。读档时若 `StoredVersion < CurrentVersion`，SaveKit 会：

1. 使用存档中记录的旧 `SerializerId` 和迁移链首步的 `FromType` 反序列化旧 Payload；
2. 依次执行版本与类型连续的迁移步骤（`Step[i].ToVersion == Step[i+1].FromVersion` 且 `ToType == FromType`）；
3. 确认最终类型等于当前 `section.DataType` 并通过 `Validate` 后，才进入 `Restore` 阶段（任一步失败均不会修改运行时状态）。

```csharp
[System.Serializable]
public sealed class PlayerDataV1
{
    public long Money;
}

public sealed class PlayerV1ToV2Migration : SaveMigration<PlayerDataV1, PlayerDataV2>
{
    public override int FromVersion => 1;
    public override int ToVersion => 2;

    public override PlayerDataV2 Migrate(PlayerDataV1 data, SaveMigrationContext context)
    {
        return new PlayerDataV2
        {
            Money = data?.Money ?? 0,
            Level = 1
        };
    }
}

// 启动初始化后注册 Section 与迁移链
SaveKit.Register(new PlayerSaveSection());
SaveKit.RegisterMigration(SaveSectionId.From("player"), new PlayerV1ToV2Migration());
```

### 安全存档槽位命名规范

`SaveSlotId`（与 `SaveSectionId`）在入口处强校验：

- **强制规则**：非空白、去除首尾空白后长度 `<= 64`（SectionId `<= 128`），仅允许字母、数字、`_`、`-`、`.`；任何 `/`、`\`、空格或非法字符都会返回 `SaveErrorCode.InvalidSlotId`。
- **工程建议**：
  - 使用固定可控的 ASCII 命名模式，例如 `slot-01`、`autosave`、`u_<accountHash>_slot1`。
  - **不要**使用 `..`、`.` 开头或直接把玩家输入的昵称、邮箱、原始路径拼进 `slotId`（避免跨平台文件名边界与 PII 泄漏）。

### 常见坑提醒

- **不要在业务操作中反复 `Initialize()`**：重复 `Initialize()` 会清空已注册的 Section 和 Migration 注册表，仅应在应用启动时初始化一次（或在测试隔离中显式重建）。
- **不要为每个物体注册一个 Section**：10 万个实体应合并为一个 Domain Section 内的紧凑 `struct[]` / `byte[]`，避免目录与 GC 膨胀。
- **切勿忽略 `SaveErrorCode.Busy`**：UI 触发存档/读档时应禁用按钮或做防重入保护，也不要在 `Restore` 回调里再次调用 `SaveKit.SaveAsync`。
- **新增 Section 记得设 `MissingPolicy`**：老版本存档不包含新 Section；默认 `MissingSectionPolicy.Fail` 会导致老档加载失败，新增非必需分区请覆盖 `MissingPolicy => MissingSectionPolicy.UseDefault`（或全局配置）。

---

## English

### Overview & Core Model

`SaveKit` (namespace `StellarFramework`) is a domain-sectioned local persistence system:

- Each save slot bundles multiple stably identified sections (`ISaveSection`).
- The core handles binary container framing, checksums, `.tmp` -> verify -> `.sav` / `.bak` rotation, automatic backup fallback, schema migration chains, and topological restore ordering (`RestoreAfter`).
- Game code owns pure-data DTOs plus `Capture`, `Validate`, `Restore`, and migration steps. **Never serialize `GameObject`, `Component`, `ScriptableObject`, delegates, or `TimerHandle` directly.**
- Built-in Operation Gate: concurrent `SaveAsync` / `LoadAsync` / `DeleteAsync` calls fail fast with `SaveErrorCode.Busy` without corrupting existing data.

### Initialization, Storage & Serializers

```csharp
using StellarFramework;
using StellarFramework.SaveKitAdapters.NewtonsoftJson; // Optional: SaveKit.NewtonsoftJson adapter

SaveKit.Initialize(builder => builder
    .UseStorage(new FileSystemSaveStorage()) // Or PlayerPrefsSaveStorage / InMemorySaveStorage
    .UseSerializer(new NewtonsoftJsonSaveSerializer())
    .SetDefaultSerializer("newtonsoft-json") // Built-ins: "unity-json" (default) and "raw-bytes"
    .SetApplicationVersion("2.1.1")
    .Configure(options =>
    {
        options.MissingSectionPolicy = MissingSectionPolicy.UseDefault;
        options.UnknownSectionPolicy = UnknownSectionPolicy.Preserve;
        options.AutoRecoverBackup = true;
        options.ValidateAfterCapture = true;
    }));
```

#### Built-in Storage Backends (`ISaveStorage`)

| Storage Class | Target Use | Behavior |
| --- | --- | --- |
| `FileSystemSaveStorage(string rootPath = null)` | Desktop / Mobile (default) | Defaults to `Application.persistentDataPath/Saves`. Writes `.tmp` with `FileOptions.WriteThrough`, re-reads and verifies it, then promotes via `File.Replace` (with safe fallback) rotating old `.sav` to `.bak`. |
| `PlayerPrefsSaveStorage(string keyPrefix = "StellarSave_")` | WebGL / Mini-games / Sandboxes | Stores Base64 payloads in `PlayerPrefs` with an internal slot index while preserving `.tmp` / `.sav` / `.bak` semantics. |
| `InMemorySaveStorage` | EditMode tests / Fault injection | Dictionary-backed storage with `FailWrite`, `FailCommit`, `FailRead`, `GetBytes`, and `SetBytes`. |

#### Built-in Serializers (`ISaveSerializer`)

- `UnityJsonSaveSerializer` (ID: `"unity-json"`, built-in default): Uses `JsonUtility`, zero external dependencies, `SaveSerializerCapabilities.None` (runs on calling thread).
- `RawBytesSaveSerializer` (ID: `"raw-bytes"`, built-in): Persists raw `byte[]`, declares `BackgroundExecution | ThreadSafe`.
- `NewtonsoftJsonSaveSerializer` (ID: `"newtonsoft-json"`, namespace `StellarFramework.SaveKitAdapters.NewtonsoftJson`): Optional adapter pinned to `TypeNameHandling.None`, `MetadataPropertyHandling.Ignore`, and `MaxDepth = 64`.

### Registering Sections: `RegisterSimple` vs Custom `ISaveSection`

#### 1. Zero-Boilerplate Registration (`SaveKit.RegisterSimple`)

For simple DTOs that do not need custom validation or `RestoreAfter` edges:

```csharp
[System.Serializable]
public sealed class ProgressDto
{
    public int Chapter;
    public long Gold;
}

int currentChapter = 1;
long currentGold = 500;

SaveKit.RegisterSimple<ProgressDto>(
    sectionId: "progress",
    capture: () => new ProgressDto { Chapter = currentChapter, Gold = currentGold },
    restore: data =>
    {
        currentChapter = data?.Chapter ?? 1;
        currentGold = data?.Gold ?? 0;
    },
    schemaVersion: 1);
```

#### 2. Custom `SaveSection<TData>` (implements `ISaveSection<TData>` / `ISaveSection`)

For core domains requiring `Validate`, `CreateDefault`, `MissingPolicy`, or `RestoreAfter` ordering:

```csharp
using System.Collections.Generic;
using StellarFramework;

[System.Serializable]
public sealed class PlayerDataV2
{
    public long Money;
    public int Level;
}

public sealed class PlayerSaveSection : SaveSection<PlayerDataV2>
{
    public override SaveSectionId Id => SaveSectionId.From("player");
    public override int SchemaVersion => 2;
    public override MissingSectionPolicy MissingPolicy => MissingSectionPolicy.UseDefault;
    public override IReadOnlyList<SaveSectionId> RestoreAfter => new[] { SaveSectionId.From("world") };

    public long Money { get; private set; }
    public int Level { get; private set; } = 1;

    public override PlayerDataV2 Capture(SaveCaptureContext context)
        => new PlayerDataV2 { Money = Money, Level = Level };

    public override PlayerDataV2 CreateDefault(SaveRestoreContext context)
        => new PlayerDataV2 { Money = 0, Level = 1 };

    public override SaveValidationResult Validate(PlayerDataV2 data, SaveValidationContext context)
    {
        if (data == null) return SaveValidationResult.Invalid("NullData", "Player data is null.");
        if (data.Money < 0) return SaveValidationResult.Invalid("Money", "Money cannot be negative.");
        if (data.Level < 1) return SaveValidationResult.Invalid("Level", "Level must be >= 1.");
        return SaveValidationResult.Valid();
    }

    public override void Restore(PlayerDataV2 data, SaveRestoreContext context)
    {
        Money = data.Money;
        Level = data.Level;
    }
}
```

### Save, Load, List & Delete

```csharp
using Cysharp.Threading.Tasks;
using StellarFramework;

public async UniTask SaveAndLoadExampleAsync()
{
    if (!SaveKit.IsInitialized) SaveKit.Initialize();

    SaveResult saveResult = await SaveKit.SaveAsync("slot-01");
    if (!saveResult.IsSuccess)
    {
        LogKit.LogError($"Save failed: {saveResult.ErrorCode} - {saveResult.ErrorMessage}");
        return;
    }

    // Metadata-only scan; does not deserialize section payloads
    var slots = await SaveKit.GetSlotsAsync();

    SaveResult loadResult = await SaveKit.LoadAsync("slot-01");
    if (loadResult.Status == SaveOperationStatus.SuccessWithBackupRecovery)
    {
        LogKit.LogWarning("Main save was corrupted; recovered from .bak.");
    }
    else if (!loadResult.IsSuccess)
    {
        LogKit.LogError($"Load failed: {loadResult.ErrorCode} - {loadResult.ErrorMessage}");
    }

    await SaveKit.DeleteAsync("slot-01");
}
```

> Inspect timing and per-section telemetry via `saveResult.Diagnostics` or `SaveKit.GetDiagnostics()`. Validate old snapshots without mutating live state using `SaveKit.RunMigrationDryRunAsync(snapshot)`.

### Version Migration

Each section tracks its own `SchemaVersion` independently from `ApplicationVersion`. When `StoredVersion < CurrentVersion`:

1. SaveKit deserializes the old payload using the stored `SerializerId` and the first migration's `FromType`.
2. It runs a contiguous version and type chain (`Step[i].ToVersion == Step[i+1].FromVersion` and `ToType == FromType`).
3. Only after the final DTO matches `section.DataType` and passes `Validate` does `Restore` run for any section.

```csharp
[System.Serializable]
public sealed class PlayerDataV1
{
    public long Money;
}

public sealed class PlayerV1ToV2Migration : SaveMigration<PlayerDataV1, PlayerDataV2>
{
    public override int FromVersion => 1;
    public override int ToVersion => 2;

    public override PlayerDataV2 Migrate(PlayerDataV1 data, SaveMigrationContext context)
    {
        return new PlayerDataV2
        {
            Money = data?.Money ?? 0,
            Level = 1
        };
    }
}

SaveKit.Register(new PlayerSaveSection());
SaveKit.RegisterMigration(SaveSectionId.From("player"), new PlayerV1ToV2Migration());
```

### Safe Save Slot Naming

`SaveSlotId` (and `SaveSectionId`) validate inputs at the API boundary:

- **Enforced grammar**: Non-empty after trim, max 64 chars (128 for `SaveSectionId`), allowing only letters, digits, `_`, `-`, and `.`. Path separators (`/`, `\`), whitespace, and special symbols return `SaveErrorCode.InvalidSlotId`.
- **Safe conventions**:
  - Use deterministic ASCII identifiers such as `slot-01`, `autosave`, or `u_<accountHash>_slot1`.
  - Avoid `..`, leading/trailing dots, raw player-entered strings, or PII in slot names.

### Common Pitfalls

- **Do not re-run `Initialize()` during gameplay**: Re-initialization replaces both section and migration registries. Call it once at startup (or per isolated test).
- **Avoid one section per GameObject**: Store large entity sets as compact `struct[]` or `byte[]` inside a single domain section.
- **Handle `SaveErrorCode.Busy`**: Guard save/load UI buttons while an operation is active, and never call `SaveKit.SaveAsync` inside `Restore`.
- **Configure `MissingPolicy` for newly added sections**: Legacy saves lack newly introduced sections; under the default `MissingSectionPolicy.Fail`, loading old saves will fail unless the new section uses `MissingSectionPolicy.UseDefault` or `Ignore`.
