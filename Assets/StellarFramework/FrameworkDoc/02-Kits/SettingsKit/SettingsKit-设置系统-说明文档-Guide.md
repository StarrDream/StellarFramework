# SettingsKit 设置系统说明文档 / SettingsKit Guide

## 中文

### 定位与核心架构

`SettingsKit`（命名空间 `StellarFramework.Settings`）管理游戏设置的**定义、校验、即时/延迟应用、持久化与回滚**。

核心组件：

- `SettingsKit`：委托给 `SettingsManager.Instance` 的静态门面（需要多实例或测试隔离时可直接使用 `SettingsManager`）。
- `SettingsManager`：运行时状态管理器（全局 `Singleton<SettingsManager>`），维护 `SettingEntry` 集合并协调 Storage 与 ApplyStrategy。
- `SettingsRegistry`：页面（`SettingsPageDefinition`）与设置项定义（`SettingDefinition`）的只读元数据注册表。
- `SettingDefinition` 子类：`BoolSettingDefinition`、`FloatSettingDefinition`、`IntSettingDefinition`、`StringSettingDefinition`、`ChoiceSettingDefinition`（配合 `SettingChoiceOption`）。
- `ISettingsStorage`：字符串持久化抽象，默认实现为 `PlayerPrefsSettingsStorage`（默认前缀 `"Stellar.Settings."`）。
- `ISettingApplyStrategy`：将设置值同步到外部系统的副作用策略，内置 `NoopSettingApplyStrategy` 与 `DelegateSettingApplyStrategy`。
- `ISettingsPageProvider`：模块化页面与设置项注册入口。

### 快速启动与内置桥接（`QuickStart` / `DefaultSettingsInstallOptions`）

`SettingsKit.Core` 不强依赖 `AudioKit` 或 `LocalizationKit`；内置页面通过 `DefaultSettingsInstallOptions` 按需注入对应 Adapter：

| 桥接目标 | 配置属性 | 对应 Adapter 类 | 内置 Keys（`SettingsKeys`） | 生效时机 |
| --- | --- | --- | --- | --- |
| 玩法（纯偏好） | `IncludeGameplay = true` | 无需 Adapter | `GameplayShowSubtitles`, `GameplayCameraSensitivity`, `GameplayScreenShake` | 延迟 |
| **AudioKit** | `AudioAdapter` | `AudioKitSettingsAdapter`（`StellarFramework.Settings`） | `AudioMusicOn`, `AudioMusicVolume`, `AudioSoundOn`, `AudioSoundVolume` | `ApplyImmediately = true` |
| **Unity 图形** | `GraphicsAdapter` | `UnityGraphicsSettingsAdapter`（`StellarFramework.Settings`） | `GraphicsFullscreen`, `GraphicsVSync`, `GraphicsQuality`, `GraphicsResolution`, `GraphicsTargetFrameRate` | 延迟（需 `ApplyPending`/`Save`） |
| **LocalizationKit** | `LanguageAdapter` | `LocalizationLanguageSettingsAdapter`（`StellarFramework.Localization.SettingsAdapter`）或 `SimpleLanguageSettingsAdapter` | `LanguageCurrent` | `ApplyImmediately = true` |
| 输入绑定 | `InputAdapter` | `SimpleInputBindingAdapter` 或自定义 `IInputBindingAdapter` | 由 `InputBindingSettingSpec.Key` 决定 | `ApplyImmediately = true` |

> **关键点**：`DefaultSettingsInstallOptions` 中 `IncludeAudio` / `IncludeGraphics` / `IncludeLanguage` / `IncludeInput` 默认虽为 `true`，但**只有同时传入非空 Adapter 时才会注册对应页面**。无参调用 `SettingsKit.QuickStart()` 仅注册 `Gameplay` 页面。

#### 启动接入示例

```csharp
using StellarFramework.Localization;
using StellarFramework.Localization.SettingsAdapter;
using StellarFramework.Settings;

public sealed class SettingsBootstrap
{
    public void InitSettings(LocalizationService localizationService)
    {
        // 如需自定义存储，必须在 Init() / QuickStart() 前调用
        SettingsKit.ConfigureStorage(new PlayerPrefsSettingsStorage("MyGame.Settings."));

        var options = new DefaultSettingsInstallOptions
        {
            AudioAdapter = new AudioKitSettingsAdapter(),
            GraphicsAdapter = new UnityGraphicsSettingsAdapter(),
            LanguageAdapter = new LocalizationLanguageSettingsAdapter(
                localizationService,
                new[]
                {
                    new LocalizationLanguageOption(LocaleId.From("zh-CN"), "简体中文"),
                    new LocalizationLanguageOption(LocaleId.From("en-US"), "English")
                }),
            AdditionalProviders = new ISettingsPageProvider[]
            {
                new AccessibilitySettingsProvider()
            }
        };

        // 幂等一键启动：安装默认 Provider 并完成 Init（恢复存储值并应用到各子系统）
        SettingsKit.QuickStart(options);
    }
}
```

### 自定义设置项注册（`ISettingsPageProvider`）

实现 `ISettingsPageProvider`，可在 `Init()` 前通过 `AdditionalProviders` 或 `SettingsKit.RegisterProvider(...)` 注册，也支持在 `Init()` 之后动态追加（追加时仅初始化并应用新增项，不重放已有项）：

```csharp
using StellarFramework.Settings;

public sealed class AccessibilitySettingsProvider : ISettingsPageProvider
{
    public const string PageId = "accessibility";
    public const string KeyHighContrast = "accessibility.high_contrast";

    public string ProviderName => "Accessibility";

    public void Register(SettingsRegistry registry)
    {
        registry.RegisterPage(new SettingsPageDefinition(
            PageId,
            "Accessibility / 辅助功能",
            "Visual and readability aids.",
            order: 50));

        registry.RegisterSetting(new BoolSettingDefinition(
            key: KeyHighContrast,
            pageId: PageId,
            displayName: "High Contrast / 高对比度",
            description: "Boosts UI contrast.",
            defaultValue: false,
            applyImmediately: true,
            order: 0,
            applyStrategy: new DelegateSettingApplyStrategy("UI.HighContrast", (_, value) =>
            {
                bool enabled = (bool)value;
                // 应用到项目 UI 主题系统；返回 null 表示成功，非空字符串表示错误
                return null;
            })));
    }
}
```

### 读写、应用、保存与重置流程

每个设置项在运行时对应一个 `SettingEntry`，持有两个状态：

- `SavedValue`：上次成功加载或 `Save` 的基线值。
- `CurrentValue`：当前编辑/运行时值；两者不等时 `entry.IsDirty == true`（全局可查 `SettingsKit.HasDirtySettings`）。

标准操作流：

```csharp
// 1. 读取当前值与监听变化
float musicVol = SettingsKit.GetValue(SettingsKeys.AudioMusicVolume, 1f);
SettingsKit.SettingChanged += entry =>
{
    // entry.Definition.Key / entry.CurrentValue / entry.IsDirty
};

// 2. 修改设置（自动校验与归一化；ApplyImmediately=true 的项会立刻执行 ApplyStrategy）
if (!SettingsKit.TrySetValue(SettingsKeys.AudioMusicVolume, 0.75f, out string error))
{
    UnityEngine.Debug.LogWarning(error);
}

// 3. 预览延迟项（如画质/分辨率），此时 IsDirty 仍为 true，尚未落盘
SettingsKit.ApplyPending(out error);

// 4. 确认保存（内部先执行 ApplyPending，再序列化写入 Storage 并 Flush，清除 Dirty）
SettingsKit.Save(out error);

// 5. 若用户点击“取消”，撤销所有未保存改动并把 SavedValue 重新应用到真实系统
SettingsKit.RevertPending(out error);

// 6. 恢复默认（注意：ResetPage / ResetAll 不会自动 Save，需显式调用 Save 持久化）
SettingsKit.ResetPage(SettingsPageIds.Graphics);
SettingsKit.ResetAll();
SettingsKit.Save(out error);
```

### 常见坑提醒

- **无参 `QuickStart()` 看不到音频/画质/语言页**：必须通过 `DefaultSettingsInstallOptions` 传入 `AudioAdapter`、`GraphicsAdapter`、`LanguageAdapter`。
- **初始化后调用 `ConfigureStorage` 无效**：`SettingsManager.Configure` 在 `IsInitialized == true` 后会直接忽略并打警告。
- **`ResetPage` / `ResetAll` 不会自动落盘**：它们只是把 `CurrentValue` 重置为 `DefaultValue`；若希望重启后保留重置结果，必须紧接调用 `SettingsKit.Save(out error)`。
- **`ApplyPending` 不会清除 `HasDirtySettings`**：只有 `Save` 或 `RevertPending` 会同步 `SavedValue` 并清除脏标记。
- **使用 `SettingsKeys` 常量**：音频音量键名为 `SettingsKeys.AudioMusicVolume` / `SettingsKeys.AudioSoundVolume`，不要手写拼错的字符串键。

---

## English

### Overview & Architecture

`SettingsKit` (namespace `StellarFramework.Settings`) manages **definition, validation, immediate/deferred application, persistence, and rollback** for game settings.

Core types:

- `SettingsKit`: Static facade over `SettingsManager.Instance` (use `SettingsManager` directly when you need isolated instances).
- `SettingsManager`: Runtime state service (`Singleton<SettingsManager>`) managing `SettingEntry` instances, storage, and apply strategies.
- `SettingsRegistry`: Metadata registry for pages (`SettingsPageDefinition`) and definitions (`SettingDefinition`).
- `SettingDefinition` types: `BoolSettingDefinition`, `FloatSettingDefinition`, `IntSettingDefinition`, `StringSettingDefinition`, and `ChoiceSettingDefinition` (with `SettingChoiceOption`).
- `ISettingsStorage`: String key-value persistence abstraction; defaults to `PlayerPrefsSettingsStorage` (default prefix `"Stellar.Settings."`).
- `ISettingApplyStrategy`: Side-effect adapter for external subsystems (`NoopSettingApplyStrategy`, `DelegateSettingApplyStrategy`).
- `ISettingsPageProvider`: Modular registration unit for pages and settings.

### QuickStart & Built-in Bridges (`DefaultSettingsInstallOptions`)

`SettingsKit.Core` does not hard-reference `AudioKit` or `LocalizationKit`; built-in pages are enabled by supplying adapters on `DefaultSettingsInstallOptions`:

| Target System | Option Property | Adapter Class | Built-in Keys (`SettingsKeys`) | Apply Mode |
| --- | --- | --- | --- | --- |
| Gameplay (prefs) | `IncludeGameplay = true` | None required | `GameplayShowSubtitles`, `GameplayCameraSensitivity`, `GameplayScreenShake` | Deferred |
| **AudioKit** | `AudioAdapter` | `AudioKitSettingsAdapter` (`StellarFramework.Settings`) | `AudioMusicOn`, `AudioMusicVolume`, `AudioSoundOn`, `AudioSoundVolume` | `ApplyImmediately = true` |
| **Unity Graphics** | `GraphicsAdapter` | `UnityGraphicsSettingsAdapter` (`StellarFramework.Settings`) | `GraphicsFullscreen`, `GraphicsVSync`, `GraphicsQuality`, `GraphicsResolution`, `GraphicsTargetFrameRate` | Deferred (`ApplyPending` / `Save`) |
| **LocalizationKit** | `LanguageAdapter` | `LocalizationLanguageSettingsAdapter` (`StellarFramework.Localization.SettingsAdapter`) or `SimpleLanguageSettingsAdapter` | `LanguageCurrent` | `ApplyImmediately = true` |
| Input Bindings | `InputAdapter` | `SimpleInputBindingAdapter` or custom `IInputBindingAdapter` | Defined by `InputBindingSettingSpec.Key` | `ApplyImmediately = true` |

> **Important**: Even though `IncludeAudio`, `IncludeGraphics`, `IncludeLanguage`, and `IncludeInput` default to `true`, **those pages are only registered when their corresponding adapter property is non-null**. Calling `SettingsKit.QuickStart()` with no options registers only the `Gameplay` page.

#### Bootstrap Example

```csharp
using StellarFramework.Localization;
using StellarFramework.Localization.SettingsAdapter;
using StellarFramework.Settings;

public sealed class SettingsBootstrap
{
    public void InitSettings(LocalizationService localizationService)
    {
        // Configure custom storage BEFORE Init() / QuickStart()
        SettingsKit.ConfigureStorage(new PlayerPrefsSettingsStorage("MyGame.Settings."));

        var options = new DefaultSettingsInstallOptions
        {
            AudioAdapter = new AudioKitSettingsAdapter(),
            GraphicsAdapter = new UnityGraphicsSettingsAdapter(),
            LanguageAdapter = new LocalizationLanguageSettingsAdapter(
                localizationService,
                new[]
                {
                    new LocalizationLanguageOption(LocaleId.From("zh-CN"), "简体中文"),
                    new LocalizationLanguageOption(LocaleId.From("en-US"), "English")
                }),
            AdditionalProviders = new ISettingsPageProvider[]
            {
                new AccessibilitySettingsProvider()
            }
        };

        // Idempotent startup: installs default providers and initializes (loads & applies values)
        SettingsKit.QuickStart(options);
    }
}
```

### Custom Setting Item Registration (`ISettingsPageProvider`)

Implement `ISettingsPageProvider` and register it via `AdditionalProviders` or `SettingsKit.RegisterProvider(...)`. Late registration after `Init()` is supported and only loads/applies the newly added definitions:

```csharp
using StellarFramework.Settings;

public sealed class AccessibilitySettingsProvider : ISettingsPageProvider
{
    public const string PageId = "accessibility";
    public const string KeyHighContrast = "accessibility.high_contrast";

    public string ProviderName => "Accessibility";

    public void Register(SettingsRegistry registry)
    {
        registry.RegisterPage(new SettingsPageDefinition(
            PageId,
            "Accessibility",
            "Visual and readability aids.",
            order: 50));

        registry.RegisterSetting(new BoolSettingDefinition(
            key: KeyHighContrast,
            pageId: PageId,
            displayName: "High Contrast",
            description: "Boosts UI contrast.",
            defaultValue: false,
            applyImmediately: true,
            order: 0,
            applyStrategy: new DelegateSettingApplyStrategy("UI.HighContrast", (_, value) =>
            {
                bool enabled = (bool)value;
                // Apply to your UI theme system; return null on success or an error message on failure
                return null;
            })));
    }
}
```

### Edit, Apply, Save, Revert & Reset Flow

Each setting maps to a runtime `SettingEntry` with two values:

- `SavedValue`: Last loaded or saved baseline.
- `CurrentValue`: Current edited/active value. When they differ, `entry.IsDirty` is `true` (global check: `SettingsKit.HasDirtySettings`).

Typical lifecycle:

```csharp
// 1. Read and subscribe
float musicVol = SettingsKit.GetValue(SettingsKeys.AudioMusicVolume, 1f);
SettingsKit.SettingChanged += entry =>
{
    // entry.Definition.Key / entry.CurrentValue / entry.IsDirty
};

// 2. Edit (validates & normalizes; runs ApplyStrategy immediately if ApplyImmediately == true)
if (!SettingsKit.TrySetValue(SettingsKeys.AudioMusicVolume, 0.75f, out string error))
{
    UnityEngine.Debug.LogWarning(error);
}

// 3. Preview deferred settings (e.g. resolution/quality); keeps IsDirty == true
SettingsKit.ApplyPending(out error);

// 4. Persist (runs ApplyPending, serializes all entries to storage, calls Flush, clears dirty)
SettingsKit.Save(out error);

// 5. Discard unsaved edits and re-apply SavedValue to live subsystems
SettingsKit.RevertPending(out error);

// 6. Reset to defaults (ResetPage / ResetAll do NOT auto-save; call Save to persist)
SettingsKit.ResetPage(SettingsPageIds.Graphics);
SettingsKit.ResetAll();
SettingsKit.Save(out error);
```

### Common Pitfalls

- **Calling `QuickStart()` without adapters**: Audio, Graphics, Input, and Language pages will not appear unless their adapter properties are assigned on `DefaultSettingsInstallOptions`.
- **Calling `ConfigureStorage` after `Init()`**: Ignored with a warning once `SettingsManager.IsInitialized` is `true`.
- **`ResetPage` / `ResetAll` do not save automatically**: They update `CurrentValue` to `DefaultValue`; call `SettingsKit.Save(out error)` afterward to persist.
- **`ApplyPending` leaves entries dirty**: Only `Save` or `RevertPending` reconciles `SavedValue` and clears `HasDirtySettings`.
- **Use `SettingsKeys` constants**: For example, use `SettingsKeys.AudioMusicVolume` / `SettingsKeys.AudioSoundVolume` instead of raw string literals.
