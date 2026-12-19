# ResKit.CodeUpdate.HybridCLR 代码热更新指南 / HybridCLR Code-Update Guide

## 中文

### 定位与职责边界

`ResKit.CodeUpdate.HybridCLR`（命名空间 `StellarFramework.Res.CodeUpdate.HybridCLR`）是 `ResKit` 的可选代码更新扩展，通过 `IResCodeUpdateProvider<HotUpdateSettings, HybridCLRUpdateResult>` 暴露给应用。

框架将内容更新与代码热更严格解耦：

| 模块 | 负责 | 不负责 |
| --- | --- | --- |
| `ResKit` (`IResLoader` / `ResScope`) | 通过 `ResKit.RegisterLoader` / `ResKit.UnregisterLoader` 统一管理资源加载与生命周期 | 下载内容包、执行代码程序集加载 |
| `IResContentUpdateProvider`（默认 `YooAssetResContentUpdateProvider`） | 初始化 `ResourcePackage`、请求版本、更新 Manifest、下载与缓存远端 Bundle | 加载 C# DLL、调用热更入口 |
| `ResKit.CodeUpdate.HybridCLR`（`HybridCLRResCodeUpdateProvider`） | 从应用传入的 `ResScope` 读取 `HotUpdateManifest`、`*.dll.bytes` 与 AOT metadata，校验 SHA256，调用 `LoadMetadataForAOTAssembly`、`Assembly.Load` 并进入入口方法 | 初始化 YooAsset/Addressables、下载 CDN、管理重试 UI 或业务跳转策略 |
| 项目启动层 | 注册所需 Loader 与 Provider、控制更新 UI/重试/离线回退、按顺序调用内容与代码 Provider | 将业务/账号逻辑耦合进框架 Provider |

导入 `ResKit.CodeUpdate.HybridCLR` 后，内部安装器会在 `BeforeSceneLoad` 与 Editor 启动时自动注册 `HybridCLRResCodeUpdateProvider`（`ProviderId = "HybridCLR"`）。编译该能力需要开启脚本宏 `HYBRIDCLR_ENABLE`，否则 `RunAsync` 会直接返回失败结果。

### 运行时载荷与 HotUpdateManifest

以下三类文件必须打入**同一个内容版本**（如同一个 YooAsset `ResourcePackage` 版本），统一通过 `ResScope` 读取，禁止将 Manifest 单独放 HTTP 接口或 `StreamingAssets`：

```text
Assets/GameHotUpdate/Manifest/HotUpdateManifest.json
Assets/GameHotUpdate/Code/HotUpdate.dll.bytes
Assets/GameHotUpdate/Metadata/*.dll.bytes
```

#### HotUpdateSettings

默认位置 `Assets/Resources/HotUpdateSettings.asset`（`HotUpdateSettings.LoadOrCreateDefault()` 加载）：

- `HotUpdateManifestKey`：Manifest 的 ResKit 地址（默认 `Assets/GameHotUpdate/Manifest/HotUpdateManifest.json`）。
- `HotUpdateAssemblyKey`：导出器默认主热更程序集地址（默认 `Assets/GameHotUpdate/Code/HotUpdate.dll.bytes`）。
- `HotUpdateEntryClass` / `HotUpdateEntryMethod`：默认入口类与静态无参方法（默认 `HotUpdate.HotUpdateMain` / `Main`）。
- `AotMetadataKeys`：本次运行时需要补充的 AOT metadata 列表。`HotUpdate Publisher` 仅导出并校验此列表中的 DLL。

#### HotUpdateManifest.json

运行时以加载到的 `HotUpdateManifest` 为唯一事实来源：

```json
{
  "version": 1,
  "buildTarget": "Android",
  "hotUpdateAssemblyKey": "Assets/GameHotUpdate/Code/HotUpdate.dll.bytes",
  "hotUpdateAssemblySha256": "<64-char-hex-sha256>",
  "hotUpdateEntryClass": "HotUpdate.HotUpdateMain",
  "hotUpdateEntryMethod": "Main",
  "aotMetadataKeys": [
    "Assets/GameHotUpdate/Metadata/mscorlib.dll.bytes",
    "Assets/GameHotUpdate/Metadata/System.dll.bytes",
    "Assets/GameHotUpdate/Metadata/System.Core.dll.bytes",
    "Assets/GameHotUpdate/Metadata/UnityEngine.CoreModule.dll.bytes"
  ]
}
```

在严格生产模式下（`HybridCLRRuntimePolicy.IsStrictProductionRuntime`，即 `!Application.isEditor && !Debug.isDebugBuild`），`hotUpdateAssemblySha256` 不能为空且必须与实际 DLL 字节一致，否则启动直接失败。

### 最小启动代码

```csharp
using Cysharp.Threading.Tasks;
using StellarFramework.Res;
using StellarFramework.Res.CodeUpdate.HybridCLR;
using UnityEngine;

public sealed class HotUpdateBootstrapper : MonoBehaviour
{
    private async UniTaskVoid Start()
    {
        // 1. 注册 YooAsset Loader 与内容更新 Provider
        YooAssetResKitInstaller.InstallLoader("DefaultPackage");
        YooAssetContentUpdateInstaller.Install();

        // 2. 先完成内容更新，再加载代码
        var contentProvider = ResKit.GetContentUpdateProvider<
            YooAssetContentUpdateOptions,
            YooAssetContentUpdateProgress,
            YooAssetContentUpdateResult>(YooAssetResContentUpdateProvider.ProviderId);

        YooAssetContentUpdateResult contentResult = await contentProvider.UpdateAsync(
            new YooAssetContentUpdateOptions
            {
                PackageName = "DefaultPackage",
                MainHostServer = "https://cdn.example.com/game/prod/android/1.0.0/DefaultPackage",
                FallbackHostServer = "https://cdn-backup.example.com/game/prod/android/1.0.0/DefaultPackage",
                BuildinPackageRoot = null,
                CachePackageRoot = null
            },
            cancellationToken: destroyCancellationToken);

        if (!contentResult.Success)
        {
            Debug.LogError($"Content update failed: {contentResult.ErrorCode} @ {contentResult.FailureStage}: {contentResult.Error}");
            return;
        }

        // 3. 应用持有 ResScope，交给 HybridCLR Provider 读取并加载热更程序集
        HotUpdateSettings settings = HotUpdateSettings.LoadOrCreateDefault();
        using ResScope codeScope = ResKit.CreateCustomScope(YooAssetResKitInstaller.LoaderKey, "CodeUpdate");

        IResCodeUpdateProvider<HotUpdateSettings, HybridCLRUpdateResult> codeProvider =
            ResKit.GetCodeUpdateProvider<HotUpdateSettings, HybridCLRUpdateResult>(
                HybridCLRResCodeUpdateProvider.ProviderId);

        HybridCLRUpdateResult codeResult = await codeProvider.RunAsync(
            settings,
            codeScope,
            cancellationToken: destroyCancellationToken);

        if (!codeResult.Success)
        {
            Debug.LogError($"Code update failed ({codeResult.State}): {codeResult.Error}");
            return;
        }

        Debug.Log($"Entered hot-update assembly: {codeResult.LoadedAssemblyFullName}");
    }
}
```

> `using ResScope codeScope` 在 `RunAsync` 返回后释放 `TextAsset` 句柄；已通过 `Assembly.Load` 加载到 AppDomain 的热更程序集与 AOT 元数据不受影响。若项目不使用 YooAsset，可用任何已通过 `ResKit.RegisterLoader` 注册的后端创建 `ResScope` 传入。

### 状态流转与失败语义

`HybridCLRUpdateState` 按固定顺序推进：`LoadingManifest -> LoadingBytes -> LoadingMetadata -> LoadingAssembly -> EnteredHotUpdate`（任一步骤异常进入 `Failed`）。

- `HotUpdateSettings.Validate()` 或 `HotUpdateManifest.Validate(strict)` 不通过：返回 `Success = false`。
- 资源缺失、DLL SHA256 不匹配、`LoadMetadataForAOTAssembly` 返回非 `OK` 错误码、入口类/静态方法不存在或执行抛异常：返回 `Success = false` 并在 `HybridCLRUpdateResult.Error` 给出具体原因。
- `CancellationToken` 取消会直接向上抛出 `OperationCanceledException`，不会被包装为普通失败结果。

### 构建与 CDN 部署要点

1. **导包组合**：新建热更项目推荐导出 `Hot Update Full`（`StellarFramework-Profile-HotUpdate-Full.unitypackage`）或 `preset.online-hotupdate`；依赖版本与 `KitDistributionCatalog.json` 锁定一致（UniTask `e5acc106...`、YooAsset `2.3.19`、HybridCLR `4feac30c...`）。
2. **按平台与基包版本隔离**：AOT metadata 强绑定基础 Player 的 IL2CPP 构建产物，严禁跨平台或跨不兼容 Base App 版本混用。建议 CDN 目录结构为 `/game/<env>/<platform>/<base-app-version>/<package>/`，并将 `MainHostServer` 直接指向 `<package>` 目录。
3. **发布顺序**：先上传全部不可变 Bundle 与 Manifest，最后更新 `PackageVersion` 指针；保留历史版本文件以便快速回滚。日常发布优先使用 [HotUpdate Publisher](HotUpdate-Publisher-使用文档-Guide.md)。
4. **CDN 要求**：生产环境强制 HTTPS，支持 `GET` 与 `Range: bytes=...`（返回 `206 Partial Content` 与 `Accept-Ranges: bytes`），不可变文件不得原地覆盖。
5. **Addressables 边界**：StellarFramework 中的 Addressables Adapter 仅提供本地资源 Load/Release 与本地 Player Content 构建，不承担框架级热更新编排。

### 相关文档

- [ResKit 统一资源管理指南](../../ResKit-统一资源-说明文档-Guide.md)
- [ResourceAndCodeUpdatePlugins](../../../../01-Architecture/ResourceAndCodeUpdatePlugins.md)
- [HotUpdate Publisher 使用文档](HotUpdate-Publisher-使用文档-Guide.md)
- [HotUpdate 开发规范](HotUpdate-开发规范-Guide.md)

---

## English

### Role & Responsibilities

`ResKit.CodeUpdate.HybridCLR` (`StellarFramework.Res.CodeUpdate.HybridCLR`) is an optional code-update extension for `ResKit`, exposed via `IResCodeUpdateProvider<HotUpdateSettings, HybridCLRUpdateResult>`.

Content updates and code loading stay strictly decoupled:

| Component | Owns | Does Not Own |
| --- | --- | --- |
| `ResKit` (`IResLoader` / `ResScope`) | Unified loader registry (`ResKit.RegisterLoader` / `ResKit.UnregisterLoader`) and asset scope lifetimes | Content downloads or assembly loading |
| `IResContentUpdateProvider` (default `YooAssetResContentUpdateProvider`) | `ResourcePackage` init, version query, manifest update, bundle download & cache | Loading C# DLLs or invoking hot-update entry |
| `ResKit.CodeUpdate.HybridCLR` (`HybridCLRResCodeUpdateProvider`) | Reading `HotUpdateManifest`, `*.dll.bytes`, and AOT metadata from an app-supplied `ResScope`; SHA256 verification; `LoadMetadataForAOTAssembly`; `Assembly.Load`; entry invocation | Initializing YooAsset/Addressables, CDN transport, retry UI, or app navigation |
| App Startup Layer | Registering loaders/providers, update UI/retry/offline policy, sequencing content then code update | Embedding business logic inside framework providers |

When `ResKit.CodeUpdate.HybridCLR` is imported, its internal installer registers `HybridCLRResCodeUpdateProvider` (`ProviderId = "HybridCLR"`) at `BeforeSceneLoad` and Editor load. The scripting define `HYBRIDCLR_ENABLE` must be enabled; otherwise `RunAsync` returns a failed result immediately.

### Runtime Payload & HotUpdateManifest

All three artifact groups must ship in the **same content version** (for example, the same YooAsset `ResourcePackage` version) and be loaded through the same `ResScope`:

```text
Assets/GameHotUpdate/Manifest/HotUpdateManifest.json
Assets/GameHotUpdate/Code/HotUpdate.dll.bytes
Assets/GameHotUpdate/Metadata/*.dll.bytes
```

#### HotUpdateSettings

Default asset path: `Assets/Resources/HotUpdateSettings.asset` (loaded via `HotUpdateSettings.LoadOrCreateDefault()`):

- `HotUpdateManifestKey`: ResKit key for `HotUpdateManifest.json`.
- `HotUpdateAssemblyKey`: Default hot-update assembly `.dll.bytes` key used during export.
- `HotUpdateEntryClass` / `HotUpdateEntryMethod`: Default static parameterless entry method (`HotUpdate.HotUpdateMain.Main`).
- `AotMetadataKeys`: Runtime AOT metadata subset exported and validated against the selected BaseRelease by HotUpdate Publisher.

#### HotUpdateManifest.json

At runtime, the loaded `HotUpdateManifest` is the single source of truth:

```json
{
  "version": 1,
  "buildTarget": "Android",
  "hotUpdateAssemblyKey": "Assets/GameHotUpdate/Code/HotUpdate.dll.bytes",
  "hotUpdateAssemblySha256": "<64-char-hex-sha256>",
  "hotUpdateEntryClass": "HotUpdate.HotUpdateMain",
  "hotUpdateEntryMethod": "Main",
  "aotMetadataKeys": [
    "Assets/GameHotUpdate/Metadata/mscorlib.dll.bytes",
    "Assets/GameHotUpdate/Metadata/System.dll.bytes",
    "Assets/GameHotUpdate/Metadata/System.Core.dll.bytes",
    "Assets/GameHotUpdate/Metadata/UnityEngine.CoreModule.dll.bytes"
  ]
}
```

In strict production builds (`HybridCLRRuntimePolicy.IsStrictProductionRuntime`, i.e., `!Application.isEditor && !Debug.isDebugBuild`), `hotUpdateAssemblySha256` must be a valid 64-char hex string matching the loaded DLL bytes or startup fails.

### Minimal Startup Flow

```csharp
using Cysharp.Threading.Tasks;
using StellarFramework.Res;
using StellarFramework.Res.CodeUpdate.HybridCLR;
using UnityEngine;

public sealed class HotUpdateBootstrapper : MonoBehaviour
{
    private async UniTaskVoid Start()
    {
        // 1. Register YooAsset loader and content-update provider
        YooAssetResKitInstaller.InstallLoader("DefaultPackage");
        YooAssetContentUpdateInstaller.Install();

        // 2. Complete content update before loading code
        var contentProvider = ResKit.GetContentUpdateProvider<
            YooAssetContentUpdateOptions,
            YooAssetContentUpdateProgress,
            YooAssetContentUpdateResult>(YooAssetResContentUpdateProvider.ProviderId);

        YooAssetContentUpdateResult contentResult = await contentProvider.UpdateAsync(
            new YooAssetContentUpdateOptions
            {
                PackageName = "DefaultPackage",
                MainHostServer = "https://cdn.example.com/game/prod/android/1.0.0/DefaultPackage",
                FallbackHostServer = "https://cdn-backup.example.com/game/prod/android/1.0.0/DefaultPackage",
                BuildinPackageRoot = null,
                CachePackageRoot = null
            },
            cancellationToken: destroyCancellationToken);

        if (!contentResult.Success)
        {
            Debug.LogError($"Content update failed: {contentResult.ErrorCode} @ {contentResult.FailureStage}: {contentResult.Error}");
            return;
        }

        // 3. Pass an app-owned ResScope to the HybridCLR code-update provider
        HotUpdateSettings settings = HotUpdateSettings.LoadOrCreateDefault();
        using ResScope codeScope = ResKit.CreateCustomScope(YooAssetResKitInstaller.LoaderKey, "CodeUpdate");

        IResCodeUpdateProvider<HotUpdateSettings, HybridCLRUpdateResult> codeProvider =
            ResKit.GetCodeUpdateProvider<HotUpdateSettings, HybridCLRUpdateResult>(
                HybridCLRResCodeUpdateProvider.ProviderId);

        HybridCLRUpdateResult codeResult = await codeProvider.RunAsync(
            settings,
            codeScope,
            cancellationToken: destroyCancellationToken);

        if (!codeResult.Success)
        {
            Debug.LogError($"Code update failed ({codeResult.State}): {codeResult.Error}");
            return;
        }

        Debug.Log($"Entered hot-update assembly: {codeResult.LoadedAssemblyFullName}");
    }
}
```

> Disposing `codeScope` after `RunAsync` releases the `TextAsset` handles while keeping the loaded assembly and AOT metadata active in the AppDomain. Any loader registered via `ResKit.RegisterLoader` can back `codeScope`.

### State Machine & Failure Semantics

`HybridCLRUpdateState` progresses through `LoadingManifest -> LoadingBytes -> LoadingMetadata -> LoadingAssembly -> EnteredHotUpdate` (or `Failed`).

- Invalid `HotUpdateSettings` / `HotUpdateManifest`, missing payload assets, SHA256 mismatch, non-`OK` `LoadMetadataForAOTAssembly` error code, missing entry type/method, or entry exceptions return `Success = false` with diagnostic details in `Error`.
- Caller cancellation propagates `OperationCanceledException` directly instead of returning a generic failure.

### Build & CDN Checklist

1. **Export Profile**: Use `Hot Update Full` (`StellarFramework-Profile-HotUpdate-Full.unitypackage`) or `preset.online-hotupdate` (locked to UniTask `e5acc106...`, YooAsset `2.3.19`, HybridCLR `4feac30c...`).
2. **Isolate by Platform & Base App Version**: AOT metadata is tied to the exact IL2CPP Base Player build. Isolate remote roots as `/game/<env>/<platform>/<base-app-version>/<package>/` and point `MainHostServer` directly to `<package>`.
3. **Publish Order**: Upload all immutable bundles and manifests before updating the `PackageVersion` pointer, and retain prior versions for rollback. Use [HotUpdate Publisher](HotUpdate-Publisher-使用文档-Guide.md) for daily releases.
4. **CDN Requirements**: Production requires HTTPS, standard `GET`, and `Range: bytes=...` (`206 Partial Content`, `Accept-Ranges: bytes`), with immutable artifact paths.
5. **Addressables Scope**: StellarFramework's Addressables adapter covers local Load/Release and local Player Content builds only; use YooAsset for remote hot-update orchestration.

### Related Guides

- [ResKit Unified Resource Guide](../../ResKit-统一资源-说明文档-Guide.md)
- [ResourceAndCodeUpdatePlugins](../../../../01-Architecture/ResourceAndCodeUpdatePlugins.md)
- [HotUpdate Publisher Guide](HotUpdate-Publisher-使用文档-Guide.md)
- [HotUpdate Development Conventions](HotUpdate-开发规范-Guide.md)
