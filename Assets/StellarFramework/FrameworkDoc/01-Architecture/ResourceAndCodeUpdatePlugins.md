# ResKit 资源与热更新扩展契约 / Resource & Code Update Plugin Contracts

## 中文

StellarFramework 把“资源加载”、“内容热更”和“代码热更”拆成三个解耦的可注册契约。`ResKit.Core` 本身不绑定 Resources、AssetBundle、Addressables、YooAsset 或 HybridCLR，项目按需装配或替换为自研实现。

### 1. 三类契约与默认实现

| 能力 | ResKit 契约 | 框架默认实现 | 职责 |
| --- | --- | --- | --- |
| 资源加载 | `IResLoader`、`ResScope` | Resources / AssetBundle / Addressables / YooAsset Adapter | 按 Scope 统一加载和释放资产 |
| 内容热更 | `IResContentUpdateProvider<TOptions, TProgress, TResult>` | `ResKit.ContentUpdate.YooAsset` | 拉取版本、更新清单、下载并缓存远端资源包 |
| 代码热更 | `IResCodeUpdateProvider<TOptions, TResult>` | `HybridCLRResCodeUpdateProvider` | 从外部传入的 `ResScope` 读取 Manifest / DLL / AOT 元数据并进入热更入口 |

### 2. 默认热更组合启动示例（YooAsset + HybridCLR）

在 `StellarBootstrapBase.OnInitializeResources()` 或自建启动服务中按顺序编排，网络地址、重试弹窗与离线策略由业务决定：

```csharp
using System.Threading;
using Cysharp.Threading.Tasks;
using StellarFramework.Res;
using StellarFramework.Res.CodeUpdate.HybridCLR;

public static async UniTask<bool> RunHotUpdateAsync(CancellationToken ct)
{
    YooAssetResKitInstaller.InstallLoader();
    YooAssetContentUpdateInstaller.Install();

    var contentUpdater = ResKit.GetContentUpdateProvider<
        YooAssetContentUpdateOptions,
        YooAssetContentUpdateProgress,
        YooAssetContentUpdateResult>(YooAssetResContentUpdateProvider.ProviderId);

    YooAssetContentUpdateResult content = await contentUpdater.UpdateAsync(
        new YooAssetContentUpdateOptions
        {
            PackageName = "DefaultPackage",
            MainHostServer = "https://cdn.example.com/game/android/DefaultPackage",
            FallbackHostServer = "https://backup.example.com/game/android/DefaultPackage"
        },
        progress: null,
        cancellationToken: ct);

    if (!content.Success)
    {
        return false;
    }

    HotUpdateSettings settings = HotUpdateSettings.LoadOrCreateDefault();
    var codeUpdater = ResKit.GetCodeUpdateProvider<HotUpdateSettings, HybridCLRUpdateResult>(
        HybridCLRResCodeUpdateProvider.ProviderId);

    using ResScope codeAssets = ResKit.CreateCustomScope(
        YooAssetResKitInstaller.LoaderKey,
        "Startup.CodeUpdate");

    HybridCLRUpdateResult code = await codeUpdater.RunAsync(settings, codeAssets, null, ct);
    return code.Success;
}
```

> 首次本机试跑无需先搭建 CDN：热更发布器的“开发（本机）”环境默认输出到 `BuildArtifacts/HotUpdate/Local`，通过 `file:///` 供 Editor 或同机桌面 Player 读取；真机 Android/iOS 请使用设备可达的 HTTP/HTTPS 服务，生产环境要求 HTTPS。

### 3. 注册自定义后端或 Provider

#### 自定义资源 Loader

```csharp
ResKit.RegisterLoader("Company.Bundle", request =>
{
    var loader = PoolKit.Allocate<CompanyBundleLoader>();
    loader.Configure(companyBundleConfig);
    return loader;
});

using ResScope scope = ResKit.CreateCustomScope("Company.Bundle", "Level.Main");
```

#### 自定义内容更新 Provider

```csharp
ResKit.RegisterContentUpdateProvider<CompanyUpdateOptions, float, CompanyUpdateResult>(
    "Company.Content",
    new CompanyContentProvider());
```

#### 自定义代码运行时 Provider

```csharp
ResKit.RegisterCodeUpdateProvider<CompanyScriptOptions, CompanyScriptResult>(
    "Company.ScriptRuntime",
    new CompanyScriptProvider());

using ResScope scriptScope = ResKit.CreateCustomScope(YooAssetResKitInstaller.LoaderKey, "Startup.Script");
var runtime = ResKit.GetCodeUpdateProvider<CompanyScriptOptions, CompanyScriptResult>("Company.ScriptRuntime");
await runtime.RunAsync(options, scriptScope, null, ct);
```

### 4. 默认后端配置与多后端共存

```csharp
// 仅使用 AssetBundle
ResKit.Configure(ResLoadBackend.AssetBundle);

// 仅使用 Addressables（本地构建后端）
ResKit.Configure(
    ResLoadBackend.Custom,
    defaultCustomLoaderKey: AddressablesResKitInstaller.LoaderKey);

// 多后端按需分 Scope 使用
using ResScope uiScope = ResKit.CreateScope(ResLoadBackend.Resources, "UI.Icons");
using ResScope levelScope = ResKit.CreateScope(ResLoadBackend.AssetBundle, "Level.01");
```

### 5. 组合注意事项

- 内容更新 Provider 落盘的资源布局必须与所用 Loader 的寻址方式一致。
- 同一热更版本的 Manifest、热更 DLL 与 AOT 补充元数据必须成对打包和读取，避免跨版本混载。
- 仅替换运行时 Provider 不会自动改变构建产物格式，自研格式需同步提供对应导出器。

---

## English

StellarFramework separates **asset loading**, **content updates**, and **code hot-updates** into three pluggable ResKit contracts. `ResKit.Core` has no hard dependency on Resources, AssetBundle, Addressables, YooAsset, or HybridCLR.

### 1. Contracts & Built-in Implementations

| Capability | ResKit Contract | Built-in Adapter | Responsibility |
| --- | --- | --- | --- |
| Asset Loading | `IResLoader`, `ResScope` | Resources / AssetBundle / Addressables / YooAsset | Scoped asset loading and deterministic release |
| Content Update | `IResContentUpdateProvider<TOptions, TProgress, TResult>` | `ResKit.ContentUpdate.YooAsset` | Version checks, manifest updates, downloads, and caching |
| Code Update | `IResCodeUpdateProvider<TOptions, TResult>` | `HybridCLRResCodeUpdateProvider` | Read Manifest / DLL / AOT metadata from caller-owned `ResScope` and invoke entry |

### 2. Default Hot-Update Sequence (YooAsset + HybridCLR)

Run this inside `StellarBootstrapBase.OnInitializeResources()` or your startup service. Retry UI, URLs, and offline fallback remain under application control:

```csharp
using System.Threading;
using Cysharp.Threading.Tasks;
using StellarFramework.Res;
using StellarFramework.Res.CodeUpdate.HybridCLR;

public static async UniTask<bool> RunHotUpdateAsync(CancellationToken ct)
{
    YooAssetResKitInstaller.InstallLoader();
    YooAssetContentUpdateInstaller.Install();

    var contentUpdater = ResKit.GetContentUpdateProvider<
        YooAssetContentUpdateOptions,
        YooAssetContentUpdateProgress,
        YooAssetContentUpdateResult>(YooAssetResContentUpdateProvider.ProviderId);

    YooAssetContentUpdateResult content = await contentUpdater.UpdateAsync(
        new YooAssetContentUpdateOptions
        {
            PackageName = "DefaultPackage",
            MainHostServer = "https://cdn.example.com/game/android/DefaultPackage",
            FallbackHostServer = "https://backup.example.com/game/android/DefaultPackage"
        },
        progress: null,
        cancellationToken: ct);

    if (!content.Success)
    {
        return false;
    }

    HotUpdateSettings settings = HotUpdateSettings.LoadOrCreateDefault();
    var codeUpdater = ResKit.GetCodeUpdateProvider<HotUpdateSettings, HybridCLRUpdateResult>(
        HybridCLRResCodeUpdateProvider.ProviderId);

    using ResScope codeAssets = ResKit.CreateCustomScope(
        YooAssetResKitInstaller.LoaderKey,
        "Startup.CodeUpdate");

    HybridCLRUpdateResult code = await codeUpdater.RunAsync(settings, codeAssets, null, ct);
    return code.Success;
}
```

> Local testing does not require a CDN: the Publisher's local development profile writes to `BuildArtifacts/HotUpdate/Local` (`file:///`). Mobile devices require a reachable HTTP/HTTPS server, and production releases enforce HTTPS.

### 3. Registering Custom Loaders or Providers

#### Custom Asset Loader

```csharp
ResKit.RegisterLoader("Company.Bundle", request =>
{
    var loader = PoolKit.Allocate<CompanyBundleLoader>();
    loader.Configure(companyBundleConfig);
    return loader;
});

using ResScope scope = ResKit.CreateCustomScope("Company.Bundle", "Level.Main");
```

#### Custom Content Update Provider

```csharp
ResKit.RegisterContentUpdateProvider<CompanyUpdateOptions, float, CompanyUpdateResult>(
    "Company.Content",
    new CompanyContentProvider());
```

#### Custom Code Runtime Provider

```csharp
ResKit.RegisterCodeUpdateProvider<CompanyScriptOptions, CompanyScriptResult>(
    "Company.ScriptRuntime",
    new CompanyScriptProvider());

using ResScope scriptScope = ResKit.CreateCustomScope(YooAssetResKitInstaller.LoaderKey, "Startup.Script");
var runtime = ResKit.GetCodeUpdateProvider<CompanyScriptOptions, CompanyScriptResult>("Company.ScriptRuntime");
await runtime.RunAsync(options, scriptScope, null, ct);
```

### 4. Default Backend & Multi-Backend Scopes

```csharp
// Use AssetBundle as default backend
ResKit.Configure(ResLoadBackend.AssetBundle);

// Use local Addressables as default backend
ResKit.Configure(
    ResLoadBackend.Custom,
    defaultCustomLoaderKey: AddressablesResKitInstaller.LoaderKey);

// Mix backends per ResScope
using ResScope uiScope = ResKit.CreateScope(ResLoadBackend.Resources, "UI.Icons");
using ResScope levelScope = ResKit.CreateScope(ResLoadBackend.AssetBundle, "Level.01");
```

### 5. Compatibility Rules

- The content update provider must stage files in the layout expected by the active loader.
- Manifest, hot-update DLLs, and AOT metadata for a release must belong to the same version snapshot.
- Replacing a runtime provider does not change export artifacts; custom runtime formats need matching editor exporters.
