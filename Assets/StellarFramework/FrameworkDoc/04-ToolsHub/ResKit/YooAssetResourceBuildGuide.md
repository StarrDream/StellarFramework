# YooAsset 资源构建指南 / YooAsset Build Guide

## 中文

入口：`StellarFramework → Tools Hub → 资源管理 → YooAsset 资源构建`（或快捷菜单 `Tools → StellarFramework → 资源构建 → YooAsset`）。

该工具读取项目已有的 YooAsset 采集规则，调用 `BuiltinBuildPipeline` 生成本地资源包。它不编译热更代码，也不依赖 HybridCLR。

### 1. 首次构建步骤

1. 点击 **配置采集规则**，打开 YooAsset 采集编辑器，创建资源包并配置分组、目录与寻址规则后保存。
2. 回到本页面点击 **刷新资源包**，选中目标资源包。
3. 选择目标平台并填写版本号（如 `1.0.0`）；需确保 Unity Hub 已安装对应平台模块。
4. 确认输出目录（默认 `BuildArtifacts/Resources/YooAsset`），点击 **开始构建资源**。
5. 构建完成后在 **上次构建** 面板查看 Bundle 数量、体积、耗时或错误详情，点击 **打开产物目录** 获取文件。

产物路径示例（Windows / `GameContent` / `1.0.0`）：

```text
BuildArtifacts/Resources/YooAsset/StandaloneWindows64/GameContent/1.0.0/
```

> 安全保护：工具拒绝覆盖已有版本目录；再次构建请递增版本号（如 `1.0.1`），失败留下的目录也不会被自动删除。

### 2. 参数与边界

- 支持 `LZ4`（默认）、`LZMA` 与不压缩；保留构建缓存、开启产物校验并使用 `HashName` 命名。
- 本页面只负责生成本地 Bundle、清单、哈希与版本文件，不自动上传 CDN，也不修改 `StreamingAssets`。
- 需要加密、内置资源拷贝或其他管线参数时，点击 **打开 YooAsset 原生构建器**；本工具不会改写原生配置。
- 需要连同 HybridCLR DLL 和 AOT 元数据一起发布时，请使用 `热更新 → HotUpdate Publisher`。

### 3. 常见问题

- **列表为空**：先在采集编辑器创建 Package 并保存，再点击刷新。
- **存在多份采集配置**：确保工程中只保留一份 `AssetBundleCollectorSetting`。
- **目标平台不可用**：在 Unity Hub 补装对应 Build Support 模块。
- **未产出 Bundle**：检查采集目录、激活规则和过滤规则，并结合 Unity Console 定位。

---

## English

Entry: `StellarFramework → Tools Hub → Asset Management → YooAsset Build` (or `Tools → StellarFramework → 资源构建 → YooAsset`).

This tool runs YooAsset's `BuiltinBuildPipeline` against your existing collector rules to output local asset bundles. It does not compile hot-update DLLs and does not require HybridCLR.

### 1. First Build

1. Click **Configure Collector** to open the YooAsset Collector window, create a package, configure groups/directories, and save.
2. Return to this page, click **Refresh Packages**, and select the package.
3. Choose the build target platform (must be installed in Unity Hub) and enter a version string such as `1.0.0`.
4. Confirm the output root (default `BuildArtifacts/Resources/YooAsset`) and click **Start Build**.
5. Inspect bundle count, total size, duration, or errors under **Last Build**, then click **Open Output Folder**.

Example output layout (Windows / `GameContent` / `1.0.0`):

```text
BuildArtifacts/Resources/YooAsset/StandaloneWindows64/GameContent/1.0.0/
```

> Safeguard: The tool refuses to overwrite an existing version directory. Increment the version (e.g. `1.0.1`) for subsequent builds.

### 2. Options & Scope

- Supports `LZ4` (default), `LZMA`, and Uncompressed; keeps build cache, enforces verification, and uses `HashName`.
- Generates local bundles, manifests, hashes, and version files only—it does not upload to CDN or touch `StreamingAssets`.
- For encryption or custom build pipelines, open the native YooAsset Builder directly; this panel never mutates native settings.
- For combined HybridCLR code + asset releases, use `Hot Update → HotUpdate Publisher`.

### 3. Troubleshooting

- **No packages shown**: Create and save a package in the Collector window first, then refresh.
- **Duplicate collector settings**: Keep only one `AssetBundleCollectorSetting` asset in the project.
- **Target platform unavailable**: Install the platform Build Support module in Unity Hub.
- **Zero bundles generated**: Check collector paths, active rules, filters, and the Unity Console.
