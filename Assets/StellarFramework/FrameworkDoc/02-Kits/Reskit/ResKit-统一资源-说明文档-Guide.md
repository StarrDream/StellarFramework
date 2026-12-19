# ResKit 统一资源管理指南 / ResKit Unified Resource Guide

## 中文

### 定位与架构边界

`ResKit`（命名空间 `StellarFramework.Res`）是 StellarFramework v2.1.1 的统一资源门户，将**资源加载**、**内容更新**与**代码热更新**拆分为三个正交的可注册能力：

- **资源加载**：通过 `ResKit.RegisterLoader` / `ResKit.UnregisterLoader` 维护 `string key -> ResLoaderFactory` 统一注册表，业务通过 `ResScope` 或 `IResLoader` 读取资源。
- **内容更新**：通过 `IResContentUpdateProvider<TOptions, TProgress, TResult>` 独立注册（如 `YooAssetResContentUpdateProvider`），`ResKit.Core` 不绑定任何内容更新状态机。
- **代码热更新**：通过 `IResCodeUpdateProvider<TOptions, TResult>` 独立注册（如 `ResKit.CodeUpdate.HybridCLR`），经应用传入的 `ResScope` 读取 `HotUpdateManifest`、热更 DLL 与 AOT metadata。

`ResKit.Core` 本身不包含具体加载后端；`Resources`、`AssetBundle`、`Addressables`、`YooAsset` 均为独立导出的 Adapter 程序集。

### 5 分钟上手：优先使用 ResScope

普通业务代码应使用 `ResScope`，避免直接操作引用计数或对象池：

```csharp
using Cysharp.Threading.Tasks;
using StellarFramework.Res;
using UnityEngine;

public sealed class HeroSpawner : MonoBehaviour
{
    private ResScope _scope;

    private void Awake()
    {
        // 使用 ResKitRuntimeSettings 配置的默认后端（未配置时回退 Resources）
        _scope = ResKit.CreateScope(nameof(HeroSpawner));
    }

    public async UniTask<GameObject> LoadHeroAsync()
    {
        return await _scope.LoadAsync<GameObject>("Assets/Game/Prefabs/Hero.prefab");
    }

    private void OnDestroy()
    {
        // 取消未完成异步等待、释放本 Scope 全部引用并回收底层 Loader
        _scope?.Dispose();
        _scope = null;
    }
}
```

短生命周期异步加载可直接配合 `using`：

```csharp
using ResScope scope = ResKit.CreateCustomScope(YooAssetResKitInstaller.LoaderKey, "Popup");
Sprite icon = await scope.LoadAsync<Sprite>("Assets/Game/Icons/Gold.png", destroyCancellationToken);
```

### 进阶控制：IResLoader 与自定义后端

需要显式控制单个路径卸载或批量预加载时，可直接分配并回收 `IResLoader`：

```csharp
IResLoader loader = ResKit.Allocate(ResLoaderRequest.Custom("Addressables", "BattlePreload"));
try
{
    await loader.PreloadAsync(paths, progress => { /* 0..1 */ }, token);
    GameObject boss = await loader.LoadAsync<GameObject>("Assets/Game/Prefabs/Boss.prefab", token);
    // 不再需要时可单独卸载
    loader.Unload("Assets/Game/Prefabs/Boss.prefab");
}
finally
{
    // 释放所有持有引用并归还对象池
    ResKit.Recycle(loader);
}
```

注册与切换后端：

```csharp
// 注册自定义或第三方 ResLoader（继承 ResLoader 并覆写 RecycleToPool）
ResKit.RegisterLoader("MyBackend", request => PoolKit.Allocate<MyCustomLoader>());

// 启动层切换默认后端，业务层 ResKit.CreateScope() 无需修改
ResKit.Configure(ResLoadBackend.Custom, defaultCustomLoaderKey: "MyBackend");

// 注销注册表 Key（已创建的 Scope/Loader 仍按原生命周期正常释放）
ResKit.UnregisterLoader("MyBackend");
```

### 后端能力边界

| 后端 | 注册方式 | 适用场景 | 限制与注意事项 |
| --- | --- | --- | --- |
| `Resources` (`ResKit.KeyResources`) | `ResKitResourcesInstaller` 启动自动注册 | 启动配置、内置兜底资源、原型验证 | 需导入 `ResKit.Resources`；自动兼容相对路径与 `Assets/.../Resources/...` 全路径；不适合热更新 |
| `AssetBundle` (`ResKit.KeyAssetBundle`) | `AssetBundleResKitInstaller` 启动自动注册 | 传统本地 AB 管线 | 依赖 `AssetBundleManager` 与 ToolsHub 生成的 `AssetMap`；WebGL 需先 `await AssetBundleManager.Instance.InitAsync()` |
| `Addressables` (`AddressablesResKitInstaller.LoaderKey`) | `AddressablesResKitInstaller` 启动自动注册 | 本地内置 AA 资源加载与释放 | 仅作为 Load/Release 后端与本地 Player Content 构建入口；生产模式禁止同步 `Load<T>`（直接返回 `null`）；不提供框架级远端热更编排 |
| `YooAsset` (`YooAssetResKitInstaller.LoaderKey`) | 启动层显式调用 `YooAssetResKitInstaller.InstallLoader(packageName)` | 正式内容热更新、多 Package、断点续传 | 需先初始化对应 `ResourcePackage`；缓存命名空间为 `YooAsset:{PackageName}`，多 Package 同地址不串资源 |

### 内容更新与代码热更 Provider 接入

框架推荐生产热更新组合为 **YooAsset（内容） + HybridCLR（代码）**，由项目启动层显式串联：

```csharp
using StellarFramework.Res;
using StellarFramework.Res.CodeUpdate.HybridCLR;

YooAssetResKitInstaller.InstallLoader("DefaultPackage");
YooAssetContentUpdateInstaller.Install();

var contentUpdater = ResKit.GetContentUpdateProvider<
    YooAssetContentUpdateOptions,
    YooAssetContentUpdateProgress,
    YooAssetContentUpdateResult>(YooAssetResContentUpdateProvider.ProviderId);

YooAssetContentUpdateResult update = await contentUpdater.UpdateAsync(new YooAssetContentUpdateOptions
{
    PackageName = "DefaultPackage",
    MainHostServer = "https://cdn.example.com/game/prod/android/1.0.0/DefaultPackage",
    FallbackHostServer = "https://cdn-backup.example.com/game/prod/android/1.0.0/DefaultPackage",
    BuildinPackageRoot = null, // 纯远端包保持 null，避免无效访问 StreamingAssets
    CachePackageRoot = null,   // null 使用 YooAsset 默认缓存目录
    RetryPolicy = new YooAssetContentUpdateRetryPolicy(maxRetryCount: 2, delayMilliseconds: 500)
});

if (!update.Success)
{
    Debug.LogError($"{update.ErrorCode} @ {update.FailureStage}: {update.Error}");
    return;
}

HotUpdateSettings settings = HotUpdateSettings.LoadOrCreateDefault();
using ResScope codeAssets = ResKit.CreateCustomScope(YooAssetResKitInstaller.LoaderKey, "CodeUpdate");
var codeUpdater = ResKit.GetCodeUpdateProvider<HotUpdateSettings, HybridCLRUpdateResult>(
    HybridCLRResCodeUpdateProvider.ProviderId);
HybridCLRUpdateResult code = await codeUpdater.RunAsync(settings, codeAssets);
```

- `YooAssetResContentUpdateProvider` 执行 YooAsset 官方 HostPlayMode 流程：`Initialize -> RequestPackageVersion -> UnloadAllAssets -> UpdatePackageManifest -> CreateResourceDownloader -> Download`。
- 失败通过结构化 `update.ErrorCode` 与 `update.FailureStage` 分类（不要解析 `Error` 字符串）；默认 `RetryPolicy` 仅重试 `VersionRequestFailed` 和 `ManifestUpdateFailed`，文件下载重试与 HTTP `Range` 断点续传由 YooAsset 自身承担。
- 详见 [ResKit.CodeUpdate.HybridCLR 指南](CodeUpdate/HybridCLR/ResKit-CodeUpdate-HybridCLR-说明文档-Guide.md) 与 [ResourceAndCodeUpdatePlugins](../../01-Architecture/ResourceAndCodeUpdatePlugins.md)。

### 句柄释放、并发与取消纪律

1. **先毁实例，再放资源**：销毁由 Prefab 实例化的场景对象后，再调用 `scope.Dispose()` 或 `loader.Unload(path)`；使用 `AssetBundleUnloadMode.DestroyLoadedAssets` 时尤为关键。
2. **不要双重回收**：`ResScope.Dispose()` 已包含取消等待、`ReleaseAll()` 和 `ResKit.Recycle(loader)`，禁止对同一 `IResLoader` 再次回收。
3. **取消语义透明**：调用方 `CancellationToken` 或 `ResScope.Dispose()` 触发取消时，`LoadAsync` 会抛出 `OperationCanceledException`，不会被吞成 `null`。
4. **共享去重与并发保护**：多个 Owner 并发异步加载相同 `LoaderName + Path` 时只触发一次物理加载；单个 Owner 取消不影响其他等待者，最后一个等待者取消后底层加载会被取消。**禁止**在资源正在异步加载时发起同步 `Load<T>`（会 Fail-Fast 报错并返回 `null`）。
5. **路径常量 `AssetsMap`**：项目资源自动生成到 `Assets/StellarFramework/Generated/AssetMap/AssetsMap.cs`（标准 `Assets/...` 路径，区别于 AB 内部映射 `AssetMap`），可在 `Tools Hub -> 资源管理 -> ResKit 资源审计` 手动重建并查看运行期引用快照。

### ResKitRuntimeSettings

在任意 `Resources/` 目录创建 `ResKitRuntimeSettings`（菜单 `StellarFramework/ResKit Runtime Settings`），可配置：

- `DefaultLoadBackend` / `DefaultCustomLoaderKey`：业务默认后端与自定义 Key。
- `DefaultUILoadBackend` / `DefaultUICustomLoaderKey` / `UIRootPath` / `UIPanelPathFormat`：UIKit ResKit 适配器默认路径。
- `AssetBundleUnloadMode`：`PreserveLoadedAssets`（默认）或 `DestroyLoadedAssets`。

---

## English

### Role & Architecture Boundaries

`ResKit` (`StellarFramework.Res`) is the unified resource facade in StellarFramework v2.1.1. It separates **asset loading**, **content updates**, and **code hot-updates** into three orthogonal registries:

- **Asset Loading**: A unified `string key -> ResLoaderFactory` registry managed by `ResKit.RegisterLoader` and `ResKit.UnregisterLoader`. Business code loads assets via `ResScope` or `IResLoader`.
- **Content Update**: Registered independently via `IResContentUpdateProvider<TOptions, TProgress, TResult>` (e.g. `YooAssetResContentUpdateProvider`). `ResKit.Core` never embeds a content-update state machine.
- **Code Hot-Update**: Registered independently via `IResCodeUpdateProvider<TOptions, TResult>` (e.g. `ResKit.CodeUpdate.HybridCLR`), reading `HotUpdateManifest`, hot-update DLL bytes, and AOT metadata from an application-supplied `ResScope`.

`ResKit.Core` ships with zero concrete backends; `Resources`, `AssetBundle`, `Addressables`, and `YooAsset` are separate optional adapter assemblies.

### Quick Start: Prefer ResScope

Use `ResScope` in gameplay and UI code so ref-counting and loader pooling stay automatic:

```csharp
using Cysharp.Threading.Tasks;
using StellarFramework.Res;
using UnityEngine;

public sealed class HeroSpawner : MonoBehaviour
{
    private ResScope _scope;

    private void Awake()
    {
        // Resolves default backend from ResKitRuntimeSettings (falls back to Resources)
        _scope = ResKit.CreateScope(nameof(HeroSpawner));
    }

    public async UniTask<GameObject> LoadHeroAsync()
    {
        return await _scope.LoadAsync<GameObject>("Assets/Game/Prefabs/Hero.prefab");
    }

    private void OnDestroy()
    {
        // Cancels in-flight awaits, releases all held references, and recycles the loader
        _scope?.Dispose();
        _scope = null;
    }
}
```

For short-lived operations, use a `using` declaration:

```csharp
using ResScope scope = ResKit.CreateCustomScope(YooAssetResKitInstaller.LoaderKey, "Popup");
Sprite icon = await scope.LoadAsync<Sprite>("Assets/Game/Icons/Gold.png", destroyCancellationToken);
```

### Explicit Control: IResLoader & Custom Backends

When you need per-asset unloading or batch preloading with an explicit loader lifetime:

```csharp
IResLoader loader = ResKit.Allocate(ResLoaderRequest.Custom("Addressables", "BattlePreload"));
try
{
    await loader.PreloadAsync(paths, progress => { /* 0..1 */ }, token);
    GameObject boss = await loader.LoadAsync<GameObject>("Assets/Game/Prefabs/Boss.prefab", token);
    loader.Unload("Assets/Game/Prefabs/Boss.prefab");
}
finally
{
    ResKit.Recycle(loader);
}
```

Registering and switching backends:

```csharp
// Register a custom ResLoader subclass (must override RecycleToPool)
ResKit.RegisterLoader("MyBackend", request => PoolKit.Allocate<MyCustomLoader>());

// Switch default backend at startup without changing business ResKit.CreateScope() calls
ResKit.Configure(ResLoadBackend.Custom, defaultCustomLoaderKey: "MyBackend");

// Unregister a loader key (existing scopes/loaders continue releasing normally)
ResKit.UnregisterLoader("MyBackend");
```

### Backend Boundaries

| Backend | Registration | Intended Use | Constraints |
| --- | --- | --- | --- |
| `Resources` (`ResKit.KeyResources`) | Auto-registered by `ResKitResourcesInstaller` | Startup settings, built-in fallbacks, prototypes | Requires `ResKit.Resources` adapter; normalizes both relative keys and `Assets/.../Resources/...` paths; not for hot-update |
| `AssetBundle` (`ResKit.KeyAssetBundle`) | Auto-registered by `AssetBundleResKitInstaller` | Local AssetBundle pipelines | Requires `AssetBundleManager` and ToolsHub `AssetMap`; call `await AssetBundleManager.Instance.InitAsync()` on WebGL |
| `Addressables` (`AddressablesResKitInstaller.LoaderKey`) | Auto-registered by `AddressablesResKitInstaller` | Local built-in Addressables Load/Release | Load/Release backend and local Player Content build only; sync `Load<T>` is disabled in production (returns `null`); no framework remote hot-update orchestration |
| `YooAsset` (`YooAssetResKitInstaller.LoaderKey`) | Explicit `YooAssetResKitInstaller.InstallLoader(packageName)` | Production remote content hot-update, multi-package, resumable downloads | `ResourcePackage` must be initialized before loading; cache namespace is `YooAsset:{PackageName}` to isolate same-address assets across packages |

### Wiring Content & Code Update Providers

The recommended production stack pairs **YooAsset** (content) with **HybridCLR** (code), orchestrated in your startup layer:

```csharp
using StellarFramework.Res;
using StellarFramework.Res.CodeUpdate.HybridCLR;

YooAssetResKitInstaller.InstallLoader("DefaultPackage");
YooAssetContentUpdateInstaller.Install();

var contentUpdater = ResKit.GetContentUpdateProvider<
    YooAssetContentUpdateOptions,
    YooAssetContentUpdateProgress,
    YooAssetContentUpdateResult>(YooAssetResContentUpdateProvider.ProviderId);

YooAssetContentUpdateResult update = await contentUpdater.UpdateAsync(new YooAssetContentUpdateOptions
{
    PackageName = "DefaultPackage",
    MainHostServer = "https://cdn.example.com/game/prod/android/1.0.0/DefaultPackage",
    FallbackHostServer = "https://cdn-backup.example.com/game/prod/android/1.0.0/DefaultPackage",
    BuildinPackageRoot = null, // Keep null for remote-only packages
    CachePackageRoot = null,   // null uses YooAsset's default cache directory
    RetryPolicy = new YooAssetContentUpdateRetryPolicy(maxRetryCount: 2, delayMilliseconds: 500)
});

if (!update.Success)
{
    Debug.LogError($"{update.ErrorCode} @ {update.FailureStage}: {update.Error}");
    return;
}

HotUpdateSettings settings = HotUpdateSettings.LoadOrCreateDefault();
using ResScope codeAssets = ResKit.CreateCustomScope(YooAssetResKitInstaller.LoaderKey, "CodeUpdate");
var codeUpdater = ResKit.GetCodeUpdateProvider<HotUpdateSettings, HybridCLRUpdateResult>(
    HybridCLRResCodeUpdateProvider.ProviderId);
HybridCLRUpdateResult code = await codeUpdater.RunAsync(settings, codeAssets);
```

- `YooAssetResContentUpdateProvider` runs YooAsset's HostPlayMode sequence: `Initialize -> RequestPackageVersion -> UnloadAllAssets -> UpdatePackageManifest -> CreateResourceDownloader -> Download`.
- Branch on structured `update.ErrorCode` and `update.FailureStage` rather than parsing `Error` text. The default `RetryPolicy` retries `VersionRequestFailed` and `ManifestUpdateFailed` only; file download retries and HTTP `Range` resume remain owned by YooAsset.
- See [ResKit.CodeUpdate.HybridCLR Guide](CodeUpdate/HybridCLR/ResKit-CodeUpdate-HybridCLR-说明文档-Guide.md) and [ResourceAndCodeUpdatePlugins](../../01-Architecture/ResourceAndCodeUpdatePlugins.md).

### Handle, Release & Concurrency Discipline

1. **Destroy instances before releasing assets**: Destroy instantiated scene objects before calling `scope.Dispose()` or `loader.Unload(path)`, especially with `AssetBundleUnloadMode.DestroyLoadedAssets`.
2. **Never double-recycle**: `ResScope.Dispose()` already cancels pending awaits, calls `ReleaseAll()`, and invokes `ResKit.Recycle(loader)`.
3. **Explicit cancellation**: Canceling a `CancellationToken` or disposing a `ResScope` propagates `OperationCanceledException`; it is never converted to `null`.
4. **Shared in-flight deduplication**: Concurrent async loads for the same `LoaderName + Path` share a single physical load. Canceling one waiter does not affect others; canceling the last waiter cancels the underlying load. Calling synchronous `Load<T>` while the same asset is loading asynchronously fails fast and returns `null`.
5. **Generated `AssetsMap`**: Canonical `Assets/...` constants are generated at `Assets/StellarFramework/Generated/AssetMap/AssetsMap.cs` (distinct from AssetBundle's internal `AssetMap`). Rebuild or inspect live reference snapshots in `Tools Hub -> 资源管理 -> ResKit 资源审计`.

### ResKitRuntimeSettings

Create `ResKitRuntimeSettings` in a `Resources/` folder (`StellarFramework/ResKit Runtime Settings`) to configure default load backends, custom loader keys, UIKit ResKit paths, and `AssetBundleUnloadMode`.
