---
name: stellarframework-resources-hotupdate
description: Use when loading or releasing Unity assets via ResKit, registering custom loaders, configuring Addressables/AssetBundle/YooAsset backends, or implementing YooAsset content updates and HybridCLR code hot updates in StellarFramework 2.0.
---

# StellarFramework 2.0 ResKit & Hot-Update Pipeline

Follow this skill for all asset loading, resource lifetime management, and content/code hot-update work.

## 1. ResKit 2.0 Unified API

Business code must load assets exclusively through `ResKit` (`StellarFramework.Res`) rather than calling `Resources`, `AssetBundle`, `Addressables`, or `YooAsset` directly.

- **Scope-first resource lifetime (recommended)**:
  - Create a scope with `ResKit.CreateScope(ResLoadBackend.Resources, "Owner")` or `ResKit.CreateCustomScope("Addressables", "Owner")`.
  - Load assets via `scope.Load<T>(path)` or `await scope.LoadAsync<T>(path, cancellationToken)`.
  - Always `scope.Dispose()` in `OnDestroy()` or register it via `StellarUIPanel.RegisterCleanup(scope)` so every loaded asset is deterministically released.
- **Unified loader registration (2.0)**:
  - Use `ResKit.RegisterLoader(string customBackendKey, Func<ResLoaderRequest, IResLoader> factory)` and `ResKit.UnregisterLoader(string customBackendKey)`.
  - Do not use removed v1 overloads (`RegisterCustomLoader`, `UnregisterCustomLoader`, `RegisterLoaderFactory`).
- **Backend selection guidance**:
  - `Resources`: lightweight local assets & prototypes.
  - `Addressables`: local/standard built-in Unity asset backend (`Addressables` in StellarFramework is a ResKit load/release backend and local Player Content builder, NOT the production remote hot-update pipeline).
  - `AssetBundle`: explicit bundle pipelines (`AssetBundleManager.InitAsync()` must run first).
  - `YooAsset`: production remote content hot update + asset loading.

## 2. Strict Separation: Loading vs Content Update vs Code Update

Never collapse these three concerns into one class or script:

1. **Resource Loader (`IResLoader`)**: loads and releases assets (`ResKit.Core` + selected backend such as `YooAssetResKitInstaller.InstallLoader()`).
2. **Content Update Provider (`IResContentUpdateProvider`)**: prepares package version, updates manifest, downloads & caches remote bundles (default: `ResKit.ContentUpdate.YooAsset` via `YooAssetContentUpdateInstaller.Install()`).
3. **Code Update Provider (`IResCodeUpdateProvider`)**: consumes a `ResScope` pointing at the updated content version, reads `HotUpdateManifest.json`, validates DLL SHA256 hashes, loads AOT metadata, loads hot-update assemblies, and invokes the hot-update entry point (default: `ResKit.CodeUpdate.HybridCLR`).

### Required Startup Order for Hot-Update Projects
1. Register YooAsset loader and `IResContentUpdateProvider`.
2. Run content update (`IResContentUpdateProvider.UpdateAsync(...)`) so bundles, `HotUpdateManifest.json`, hot-update DLL `.bytes`, and AOT metadata come from the **exact same content version**.
3. Create a `ResScope` via `ResKit.CreateCustomScope(...)`.
4. Pass that `ResScope` into `IResCodeUpdateProvider` to load metadata and hot-update assemblies.
5. Only then initialize hot-update gameplay `Architecture<T>` and UI.

For resource-only YooAsset builds without code hot update, use ToolsHub `YooAsset 资源构建` (`reskit.yooasset.tools`). Keep HybridCLR DLL export, AOT metadata, and manifest publishing in ToolsHub's `HybridCLR DLL 导出` workflow.

## 3. Environment & Release-Gate Honesty

- `file:///` local directories are valid only for Editor / Windows local smoke tests; Android/iOS physical devices cannot read a developer PC's disk path.
- Editor tests and local loopback tests do **not** prove IL2CPP AOT generic metadata completeness, HTTP Range/resume, CDN/TLS behavior, or physical-device rollback. Always verify production releases on target IL2CPP builds with strict SHA256 verification enabled.

## 4. Bundled ResKit Automation Script (`scripts/reskit_helper.py`)

- **Inspect installed ResKit backends, Settings, HybridCLR define & AssetsMap**:
  `python .agents/skills/stellarframework-resources-hotupdate/scripts/reskit_helper.py inspect --project-root .`
- **Search `AssetsMap.cs` canonical backend-neutral keys** (never hand-type paths):
  `python .agents/skills/stellarframework-resources-hotupdate/scripts/reskit_helper.py lookup-key --project-root . --query UIPanel`
- **Audit for `ResScope` / `Allocate` leaks, direct backend bypasses & v1 APIs**:
  `python .agents/skills/stellarframework-resources-hotupdate/scripts/reskit_helper.py audit --project-root .`
- **Scaffold 2.0 `ResScope` host, custom `RegisterLoader` installer, or hot-update pipeline**:
  `python .agents/skills/stellarframework-resources-hotupdate/scripts/reskit_helper.py scaffold --kind scope --name Battle --namespace MyGame.Battle --out Assets/_Project/Scripts/Battle`
