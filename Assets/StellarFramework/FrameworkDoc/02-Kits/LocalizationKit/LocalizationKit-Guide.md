# LocalizationKit — 本地化系统指南 / Localization System Guide

## 中文

### 模块分层与依赖边界

`LocalizationKit` 采用纯 C# 核心 + 按需适配器的分层设计，不强绑定全局静态单例，也不强制引入其他 Kit：

| 程序集 | 命名空间 | 依赖 | 核心职责 |
| --- | --- | --- | --- |
| `StellarFramework.LocalizationKit.Core` | `StellarFramework.Localization` | 无（`noEngineReferences: true`） | `LocaleId`、`LocalizationKey`、不可变表与目录、`LocalizationFallbackPolicy`、`LocalizationService`、命名参数格式化、`ILocalizationContext` |
| `StellarFramework.LocalizationKit.UnityUGUIAdapter` | `StellarFramework.Localization.UnityUGUI` | `Core` + `UnityEngine.UI` | `LocalizationContext`、`LocalizationTableAsset`、`LocalizationCatalogAsset`、`LocalizedTextView`、`LocalizedButtonLabel`、`LocalizedImageView` 与 Sprite 目录资产 |
| `StellarFramework.LocalizationKit.TMPAdapter` | `StellarFramework.Localization.TMP` | `Core` + `Unity.TextMeshPro` | `LocalizedTMPTextView`（通过 `ILocalizationContext` 接入，不反向依赖 UGUI 适配器） |
| `StellarFramework.LocalizationKit.ResKit` | `StellarFramework.Localization.ResKit` | `Core` + `UnityUGUIAdapter` + `ResKit` + `UniTask` | `ResKitLocalizedImageView`（热更友好多语言图片加载与原子替换） |
| `StellarFramework.LocalizationKit.SettingsAdapter` | `StellarFramework.Localization.SettingsAdapter` | `Core` + `SettingsKit` | `LocalizationLanguageSettingsAdapter` 与 `LocalizationLanguageOption`（桥接 `ILanguageSettingsAdapter`） |

### 纯 C# 核心用法：查词、显式回退与命名格式化

`LocalizationTable` 与 `LocalizationCatalog` 构造后不可变；重复 Key、重复 Locale 或未出现在 Catalog 中的回退 Locale 会在构造时直接抛 `ArgumentException`。

```csharp
using System;
using StellarFramework.Localization;

LocaleId zhCN = LocaleId.From("zh-CN");
LocaleId enUS = LocaleId.From("en-US");

var zhTable = new LocalizationTable(zhCN, new[]
{
    new LocalizationEntry(LocalizationKey.From("ui.gather.complete"), "采集完成")
});
var enTable = new LocalizationTable(enUS, new[]
{
    new LocalizationEntry(LocalizationKey.From("ui.gather.complete"), "Gathering complete"),
    new LocalizationEntry(LocalizationKey.From("ui.gather.remaining"), "Remaining {count}")
});

var catalog = new LocalizationCatalog(new[] { zhTable, enTable });
var fallback = new LocalizationFallbackPolicy(new[] { enUS });
var service = new LocalizationService(catalog, zhCN, fallback);

// 1. 当前语言缺词时按显式 FallbackPolicy 查找，并通过 UsedFallback / ResolvedLocale 暴露来源
LocalizationLookupResult result = service.Lookup(LocalizationKey.From("ui.gather.remaining"));
if (result.Success && result.UsedFallback)
{
    // result.ResolvedLocale == enUS, result.Value == "Remaining {count}"
}

// 2. 命名参数格式化（支持 {{ 和 }} 转义字面量大括号）
ReadOnlySpan<LocalizationFormatArgument> args = new[]
{
    new LocalizationFormatArgument("count", "5")
};
if (service.TryFormat(LocalizationKey.From("ui.gather.remaining"), args, out string formatted, out string error))
{
    // formatted == "Remaining 5"
}

// 3. 精确查单表（不走 fallback，适合内容校验）
LocalizationLookupResult strict = service.Lookup(zhCN, LocalizationKey.From("ui.gather.remaining"));
// strict.Status == LocalizationLookupStatus.MissingKey
```

### Unity 场景接入与运行时语言切换

在场景或 UI 根节点挂载 `LocalizationContext` 并绑定 `LocalizationCatalogAsset`（由多张 `LocalizationTableAsset`、初始 Locale 与有序 Fallback 组成）。所有 `LocalizedTextView`、`LocalizedTMPTextView`、`LocalizedImageView` 和 `ResKitLocalizedImageView` 默认启用 `_autoResolveContext = true`，会在启用时自动向上查找父级上下文并订阅 `LocaleChanged`。

```csharp
using StellarFramework.Localization;
using StellarFramework.Localization.UnityUGUI;
using UnityEngine;
using UnityEngine.UI;

public sealed class LanguageSwitcher : MonoBehaviour
{
    [SerializeField] private LocalizationContext context;
    [SerializeField] private Button chineseButton;
    [SerializeField] private Button englishButton;

    private void Awake()
    {
        // 语言切换按钮自身文案固定为 "中文" / "English"，不进入多语言表
        chineseButton.onClick.AddListener(() => SwitchLocale("zh-CN"));
        englishButton.onClick.AddListener(() => SwitchLocale("en-US"));
    }

    public void SwitchLocale(string localeCode)
    {
        if (!context.SetLocale(localeCode, out string error))
        {
            Debug.LogError($"[Localization] SwitchLocale failed: {error}");
        }
    }
}
```

### 文本、TMP 与图片视图组件

#### 1. UGUI Text 与 Button（`LocalizedTextView` / `LocalizedButtonLabel`）

- `LocalizedTextView`：绑定 `LocalizationContext`、目标 `Text` 与 `Key`（支持 Editor Scanner 生成的稳定 `BindingId`，改名/调层级不丢失身份）。运行时在 `OnEnable` 调用 `Bind`、在 `OnDisable` 调用 `Unbind`；代码可调用 `Configure(...)` 或 `SetKey(key, out error)` 动态切换 Key。
- `LocalizedButtonLabel`：挂载在 `Button` 上的轻量包装组件，将刷新委托给其引用的 `LocalizedTextView`。

#### 2. TextMeshPro 与字体回退（`LocalizedTMPTextView`）

- `LocalizedTMPTextView` 位于 `StellarFramework.Localization.TMP`，只依赖 `Core` 和 `Unity.TextMeshPro`。它通过 `ILocalizationContext` 接口解析父级上下文（因此兼容 `LocalizationContext` 或项目自定义上下文实现），不依赖 UGUI 适配器。
- **TMP 字体回退**：字体资产不属于 `LocalizationKit.Core` 或 `LocalizedTMPTextView`。涉及中日韩（CJK）与拉丁混排时，请在 Unity `TMP_FontAsset` 的 **Fallback Font Assets** 列表（或 `TMP Settings -> Fallback Font Assets`）配置对应回退字体资产。项目内 Editor 工具 `SourceHanSansExampleFontInstaller` 提供了带 SHA256 校验的 `Adobe Source Han Sans CN Regular`（SIL OFL 1.1）示例字体安装流程。

#### 3. 本地化图片：内置目录 vs 热更动态加载

- **`LocalizedImageView`**（`StellarFramework.Localization.UnityUGUI`）：搭配 `LocalizationSpriteCatalogAsset` / `LocalizationSpriteTableAsset`，按 `CurrentLocale + FallbackPolicy` 同步解析 `Sprite`，适合随包内置的小体量多语言图标/标题图，不依赖 `ResKit`。
- **`ResKitLocalizedImageView`**（`StellarFramework.Localization.ResKit`）：适合打进 YooAsset / Addressables / AssetBundle 的热更图片。支持两种路径模式：
  1. **文本表映射模式**（`_resolvePathFromTextTable = true`）：用 `_key` 在 `LocalizationContext` 的文本表中查出当前语言对应的图片资源地址。
  2. **路径模板模式**（`_resolvePathFromTextTable = false`）：按 `_assetPathTemplate`（默认 `"Assets/Art/Localized/{locale}/{key}"`）结合当前语言与 `FallbackPolicy` 依次尝试加载。
  - 内部使用独立 `ResScope` 先加载新图，就绪后原子替换 `Image.sprite` 再 `Dispose` 旧 `ResScope`（无闪烁、无句柄泄漏）；通过自增 `_loadVersion` 拦截快速连续切换语言时的乱序回调；`OnDisable` / `OnDestroy` 自动取消在途加载并释放 `ResScope`。

```csharp
using Cysharp.Threading.Tasks;
using StellarFramework.Localization.ResKit;
using StellarFramework.Localization.UnityUGUI;
using UnityEngine;
using UnityEngine.UI;

public sealed class BannerPresenter : MonoBehaviour
{
    [SerializeField] private LocalizationContext context;
    [SerializeField] private ResKitLocalizedImageView bannerImage;
    [SerializeField] private Image targetImage;

    public void ShowBanner(string bannerKey)
    {
        bannerImage.Configure(
            context,
            targetImage,
            bannerKey,
            resolvePathFromTextTable: false,
            assetPathTemplate: "Assets/Art/Localized/{locale}/{key}",
            setNativeSize: false);

        bannerImage.BindAndRefreshAsync().Forget();
    }
}
```

### 对接 SettingsKit（`LocalizationLanguageSettingsAdapter`）

当项目使用 `SettingsKit` 统一管理用户设置时，安装 `StellarFramework.LocalizationKit.SettingsAdapter` 并将 `LocalizationService` 包装为 `ILanguageSettingsAdapter`：

```csharp
using StellarFramework.Localization;
using StellarFramework.Localization.SettingsAdapter;
using StellarFramework.Settings;

var options = new[]
{
    new LocalizationLanguageOption(LocaleId.From("zh-CN"), "中文"),
    new LocalizationLanguageOption(LocaleId.From("en-US"), "English")
};

ILanguageSettingsAdapter languageAdapter =
    new LocalizationLanguageSettingsAdapter(localizationContext.Service, options);
// 将 languageAdapter 传入项目的 SettingsKit 配置/服务即可驱动 GetLanguageOptions / ApplyLanguage
```

### Editor 工作流与常见坑

- **ToolsHub 工作流**：`StellarFramework -> Tools Hub -> Localization 本地化` 提供 `LocalizationSourceRegistry`、`Scan & Bind`（UGUI 与 TMP 扫描绑定）、`LocalizationWorkspaceAsset`、`Translation Matrix`、带 `SourceHash` 过期校验的 `JSON / CSV Import / Export` 以及 `LocalizationCatalogValidator`（检查必需语言覆盖率与跨语言占位符集合一致性，例如中文 `{count}` 与英文 `{amount}` 会在验证期直接报错）。
- **常见坑**：
  1. **缺词不写占位符**：`LocalizedTextView.Refresh` 与 `LocalizedTMPTextView.Refresh` 查找失败时返回 `false` 并记录错误，不会覆写原有 `text`，排查时看 Console 中的 `Status`（`MissingKey` / `MissingLocale`）。
  2. **模板参数严格匹配**：`LocalizationTemplateFormatter.TryFormat` 要求模板中的每个 `{name}` 都存在且无重复参数；参数名仅允许 ASCII 字母、数字与 `_ . -`。
  3. **高频热路径**：`LocalizationService.Lookup` 使用字典 O(1) 查询，但模板格式化会产生结果字符串分配，不应放在 `Update()` 中每帧调用，仅在数据或 `LocaleChanged` 变化时刷新。
  4. **SettingsAdapter 校验**：`LocalizationLanguageSettingsAdapter` 构造时要求每个 `LocalizationLanguageOption.Locale` 都存在于 `LocalizationCatalog` 且不可重复，否则立即抛出 `ArgumentException`。

---

## English

### Layering & Dependency Boundaries

`LocalizationKit` separates a pure C# core from optional Unity/Kit adapters. It avoids forced global singletons and introduces no mandatory cross-Kit dependencies:

| Assembly | Namespace | Dependencies | Responsibility |
| --- | --- | --- | --- |
| `StellarFramework.LocalizationKit.Core` | `StellarFramework.Localization` | None (`noEngineReferences: true`) | `LocaleId`, `LocalizationKey`, immutable tables/catalogs, `LocalizationFallbackPolicy`, `LocalizationService`, named formatting, `ILocalizationContext` |
| `StellarFramework.LocalizationKit.UnityUGUIAdapter` | `StellarFramework.Localization.UnityUGUI` | `Core` + `UnityEngine.UI` | `LocalizationContext`, `LocalizationTableAsset`, `LocalizationCatalogAsset`, `LocalizedTextView`, `LocalizedButtonLabel`, `LocalizedImageView`, sprite catalog assets |
| `StellarFramework.LocalizationKit.TMPAdapter` | `StellarFramework.Localization.TMP` | `Core` + `Unity.TextMeshPro` | `LocalizedTMPTextView` (consumes `ILocalizationContext` without depending on the UGUI adapter) |
| `StellarFramework.LocalizationKit.ResKit` | `StellarFramework.Localization.ResKit` | `Core` + `UnityUGUIAdapter` + `ResKit` + `UniTask` | `ResKitLocalizedImageView` (async localized sprites via `ResScope` with atomic swap) |
| `StellarFramework.LocalizationKit.SettingsAdapter` | `StellarFramework.Localization.SettingsAdapter` | `Core` + `SettingsKit` | `LocalizationLanguageSettingsAdapter` and `LocalizationLanguageOption` implementing `ILanguageSettingsAdapter` |

### Pure C# Core: Lookup, Explicit Fallback & Named Formatting

`LocalizationTable` and `LocalizationCatalog` are immutable once constructed. Duplicate keys, duplicate locales, or fallback locales missing from the catalog fail fast with `ArgumentException`.

```csharp
using System;
using StellarFramework.Localization;

LocaleId zhCN = LocaleId.From("zh-CN");
LocaleId enUS = LocaleId.From("en-US");

var zhTable = new LocalizationTable(zhCN, new[]
{
    new LocalizationEntry(LocalizationKey.From("ui.gather.complete"), "采集完成")
});
var enTable = new LocalizationTable(enUS, new[]
{
    new LocalizationEntry(LocalizationKey.From("ui.gather.complete"), "Gathering complete"),
    new LocalizationEntry(LocalizationKey.From("ui.gather.remaining"), "Remaining {count}")
});

var catalog = new LocalizationCatalog(new[] { zhTable, enTable });
var fallback = new LocalizationFallbackPolicy(new[] { enUS });
var service = new LocalizationService(catalog, zhCN, fallback);

// 1. Lookup current locale with explicit fallback diagnostics
LocalizationLookupResult result = service.Lookup(LocalizationKey.From("ui.gather.remaining"));
if (result.Success && result.UsedFallback)
{
    // result.ResolvedLocale == enUS, result.Value == "Remaining {count}"
}

// 2. Named placeholder formatting (use {{ and }} for literal braces)
ReadOnlySpan<LocalizationFormatArgument> args = new[]
{
    new LocalizationFormatArgument("count", "5")
};
if (service.TryFormat(LocalizationKey.From("ui.gather.remaining"), args, out string formatted, out string error))
{
    // formatted == "Remaining 5"
}

// 3. Strict single-locale lookup without fallback (useful for validation)
LocalizationLookupResult strict = service.Lookup(zhCN, LocalizationKey.From("ui.gather.remaining"));
// strict.Status == LocalizationLookupStatus.MissingKey
```

### Unity Scene Setup & Runtime Language Switching

Attach `LocalizationContext` to a scene or UI root and assign a `LocalizationCatalogAsset` (composed of `LocalizationTableAsset` entries, an initial locale, and ordered fallback locales). `LocalizedTextView`, `LocalizedTMPTextView`, `LocalizedImageView`, and `ResKitLocalizedImageView` default to `_autoResolveContext = true`, resolving the parent context and subscribing to `LocaleChanged` on enable.

```csharp
using StellarFramework.Localization;
using StellarFramework.Localization.UnityUGUI;
using UnityEngine;
using UnityEngine.UI;

public sealed class LanguageSwitcher : MonoBehaviour
{
    [SerializeField] private LocalizationContext context;
    [SerializeField] private Button chineseButton;
    [SerializeField] private Button englishButton;

    private void Awake()
    {
        // Keep language-selector labels fixed ("中文" / "English") outside translation tables
        chineseButton.onClick.AddListener(() => SwitchLocale("zh-CN"));
        englishButton.onClick.AddListener(() => SwitchLocale("en-US"));
    }

    public void SwitchLocale(string localeCode)
    {
        if (!context.SetLocale(localeCode, out string error))
        {
            Debug.LogError($"[Localization] SwitchLocale failed: {error}");
        }
    }
}
```

### Text, TMP & Image View Components

#### 1. UGUI Text & Button (`LocalizedTextView` / `LocalizedButtonLabel`)

- `LocalizedTextView`: Binds a `LocalizationContext`, target `Text`, and `Key` (plus a stable Editor Scanner `BindingId` unaffected by renames or reparenting). Calls `Bind` in `OnEnable` and `Unbind` in `OnDisable`; supports dynamic updates via `Configure(...)` or `SetKey(key, out error)`.
- `LocalizedButtonLabel`: Lightweight `Button` companion delegating refresh calls to its assigned `LocalizedTextView`.

#### 2. TextMeshPro & Font Fallback (`LocalizedTMPTextView`)

- `LocalizedTMPTextView` (`StellarFramework.Localization.TMP`) depends only on `Core` and `Unity.TextMeshPro`. It locates any parent `MonoBehaviour` implementing `ILocalizationContext`, so it works with `LocalizationContext` or custom context hosts without pulling in the UGUI adapter.
- **TMP font fallback**: Font assets live outside `LocalizationKit.Core` and `LocalizedTMPTextView`. For CJK and multi-script UI, configure fallback `TMP_FontAsset` entries in Unity's `TMP_FontAsset` Fallback list (or `TMP Settings -> Fallback Font Assets`). In the Editor, `SourceHanSansExampleFontInstaller` provides SHA256-verified installation for the sample `Adobe Source Han Sans CN Regular` font (`SIL OFL 1.1`).

#### 3. Localized Images: Bundled vs Hot-Updatable

- **`LocalizedImageView`** (`StellarFramework.Localization.UnityUGUI`): Uses `LocalizationSpriteCatalogAsset` / `LocalizationSpriteTableAsset` to resolve sprites synchronously via `CurrentLocale + FallbackPolicy`. Suitable for small built-in UI sprites without `ResKit`.
- **`ResKitLocalizedImageView`** (`StellarFramework.Localization.ResKit`): Loads localized sprites asynchronously via `ResKit` (YooAsset, Addressables, AssetBundle, or Resources). Supports two path modes:
  1. **Text-table path mode** (`_resolvePathFromTextTable = true`): Looks up the asset path for `_key` from the `LocalizationContext` text catalog.
  2. **Template path mode** (`_resolvePathFromTextTable = false`): Formats `_assetPathTemplate` (default `"Assets/Art/Localized/{locale}/{key}"`) across `CurrentLocale` and `FallbackPolicy` in order.
  - Loads the next sprite in a fresh `ResScope`, atomically swaps `Image.sprite`, and then disposes the previous `ResScope` (preventing flicker and handle leaks). Uses a monotonic `_loadVersion` counter to discard stale async completions during rapid locale switches, and cancels/releases on `OnDisable` / `OnDestroy`.

```csharp
using Cysharp.Threading.Tasks;
using StellarFramework.Localization.ResKit;
using StellarFramework.Localization.UnityUGUI;
using UnityEngine;
using UnityEngine.UI;

public sealed class BannerPresenter : MonoBehaviour
{
    [SerializeField] private LocalizationContext context;
    [SerializeField] private ResKitLocalizedImageView bannerImage;
    [SerializeField] private Image targetImage;

    public void ShowBanner(string bannerKey)
    {
        bannerImage.Configure(
            context,
            targetImage,
            bannerKey,
            resolvePathFromTextTable: false,
            assetPathTemplate: "Assets/Art/Localized/{locale}/{key}",
            setNativeSize: false);

        bannerImage.BindAndRefreshAsync().Forget();
    }
}
```

### Integrating with SettingsKit (`LocalizationLanguageSettingsAdapter`)

When `SettingsKit` manages user preferences, install `StellarFramework.LocalizationKit.SettingsAdapter` to expose `LocalizationService` through `ILanguageSettingsAdapter`:

```csharp
using StellarFramework.Localization;
using StellarFramework.Localization.SettingsAdapter;
using StellarFramework.Settings;

var options = new[]
{
    new LocalizationLanguageOption(LocaleId.From("zh-CN"), "中文"),
    new LocalizationLanguageOption(LocaleId.From("en-US"), "English")
};

ILanguageSettingsAdapter languageAdapter =
    new LocalizationLanguageSettingsAdapter(localizationContext.Service, options);
// Register languageAdapter with SettingsKit to drive GetLanguageOptions / ApplyLanguage
```

### Editor Workflow & Common Pitfalls

- **ToolsHub workflow**: `StellarFramework -> Tools Hub -> Localization` provides `LocalizationSourceRegistry`, UGUI/TMP `Scan & Bind`, `LocalizationWorkspaceAsset`, `Translation Matrix`, `SourceHash`-verified `JSON / CSV Import / Export`, and `LocalizationCatalogValidator` (which checks required locale coverage and cross-locale placeholder consistency before runtime).
- **Common pitfalls**:
  1. **Failed lookups do not overwrite UI text**: `LocalizedTextView.Refresh` and `LocalizedTMPTextView.Refresh` return `false` and log an error instead of injecting placeholder strings; check the logged `LocalizationLookupStatus` (`MissingKey` or `MissingLocale`).
  2. **Strict placeholder matching**: `LocalizationTemplateFormatter.TryFormat` fails if any `{name}` is missing or duplicated. Argument names may only contain ASCII letters, digits, `_`, `.`, or `-`.
  3. **Avoid per-frame formatting**: `Lookup` is a dictionary hit, but `TryFormat` allocates the resulting string. Trigger updates from data changes or `LocaleChanged`, not inside `Update()`.
  4. **SettingsAdapter validation**: Every `LocalizationLanguageOption.Locale` passed to `LocalizationLanguageSettingsAdapter` must exist in `LocalizationCatalog` without duplicates, or construction throws `ArgumentException`.
