# 热更发布器（HotUpdate Publisher）使用指南 / HotUpdate Publisher Guide

## 中文

### 定位与运行边界

`热更发布器`（`HotUpdatePublisherHubModule`，ToolsHub 分组：`热更新`）是 Unity Editor 内的构建、门禁与发布编排工具。它仅运行于编辑器或 CI，不进入 Player；客户端运行时仍沿用：

```text
ResKit.GetContentUpdateProvider(...) -> YooAsset 内容更新
  -> ResKit.CreateCustomScope(YooAssetResKitInstaller.LoaderKey, ...)
  -> ResKit.GetCodeUpdateProvider<HotUpdateSettings, HybridCLRUpdateResult>(HybridCLRResCodeUpdateProvider.ProviderId)
```

可选的 HybridCLR 与 YooAsset Editor 构建适配器会在加载时自动向 `HotUpdatePublisherBuildAdapters` 注册；若未安装或未编译，面板会禁用发布操作并提示缺失项，基础 ToolsHub 不硬依赖这些 SDK。

### 面板结构与三个主动作

ToolsHub 面板包含六个分区：**概览（Overview）**、**变更检查（Changes）**、**构建与发布（Build & Publish）**、**发布目标（Target）**、**发布记录（History）**、**高级设置（Advanced）**。

构建与发布区仅提供三个主动作：

1. **仅构建与检查（Build Only）**：执行 `Preflight -> ClassifyChanges -> CompileHotUpdate -> ExportHybridCLRAssets -> BuildYooAsset -> ValidateArtifacts`，不触碰远端目标。
2. **模拟发布（不上传）（Dry Run）**：在构建与产物校验后继续执行 `RunReleaseGate -> PrepareUpload`，仅对远端做只读 `Exists / GetInfo` 查询并输出 `New / Reuse` 文件计划与字节数，绝不上传或切换版本指针（`NoRemoteMutation = true`）。若同一不可变路径长度或 SHA256 冲突，Dry Run 直接失败。
3. **构建并发布（Build & Publish）**：经确认后完整执行流水线：`Preflight -> ClassifyChanges -> CompileHotUpdate -> ExportHybridCLRAssets -> BuildYooAsset -> ValidateArtifacts -> RunReleaseGate -> PrepareUpload -> UploadFiles -> VerifyRemote -> PublishVersion -> Finalize`，全部机器证据通过后写入 `Active` 发布记录。

### 首次配置

1. **开发环境默认零配置**：`Development` 默认使用 `LocalFolder` 目标，本地根目录为 `BuildArtifacts/HotUpdate/Local`，`MainHostServer` 自动生成指向 `LocalFolderRoot + RemoteRoot` 的 `file:///` 地址。
   - 适用于本机 Unity Editor 或同机 Windows Player 快速验证；`file:///` 不支持 HTTP Range 断点续传，Android 真机也无法读取开发机磁盘路径，真机/断点续传测试需改用可达 HTTP 服务。
2. **创建客户端基包（BaseRelease）**：在目标平台与 IL2CPP 设置就绪后创建 BaseRelease。工具会调用 HybridCLR `Generate/All`，记录 Unity/HybridCLR/YooAsset 版本、Scripting Backend、AOT metadata 文件与 SHA256。后续 Hot Patch 必须绑定对应平台的 BaseRelease，禁止随手拷贝临时 `HybridCLRData`。
3. **配置 AOT 元数据子集**：在 `Assets/Resources/HotUpdateSettings.asset` 的 `AotMetadataKeys` 中声明运行时需要的 metadata，Publisher 仅导出此列表并在所选 BaseRelease 中逐项校验。
4. **准备 YooAsset 业务 Collector**：通过面板向导创建独立业务 Package（不要使用 `StellarHotUpdateVerification`），或在已有业务 Package 中启用 Addressable 并补齐 Manifest、HotUpdate DLL、AOT metadata 收集路径。
5. **配置发布目标（Target）**：
   - `LocalFolder`：通过文件夹选择器设置本机或挂载目录 `LocalFolderRoot`，与非秘密环境配置保存在项目级 `EditorPrefs`。
   - `S3Compatible`：填写 `S3ServiceEndpoint`、`S3Bucket`、`S3Region` 与 `CredentialProfileName`。凭证通过 `EnvironmentVariableCredentialProvider` 从环境变量读取，**严禁写入 Assets、EditorPrefs 或 Git**。
     - 命名规则：`STELLAR_HOTUPDATE_` + 大写 Profile 名（`-` 转为 `_`），例如 `ProductionCdn` 对应 `STELLAR_HOTUPDATE_PRODUCTIONCDN`。
     - 环境变量值为 JSON：`{"accessKeyId":"...","secretAccessKey":"...","sessionToken":"optional"}`。
   - `MainHostServer` 必须直接指向目标 YooAsset Package 目录，不要重复拼接 Package 名或 `RemoteRoot`。推荐远端路径布局：`/game/<environment>/<platform>/<base-app-version>/<package>/`。

### 日常 Hot Patch 流程

1. 在**概览**确认当前平台、环境、`Base App Version`、`Package Name` 与自动生成的 `PackageVersion`。
2. 在**变更检查**刷新 Git（staged / unstaged / untracked）与 Unity 资产分类：
   - **GREEN**：已识别的 HotUpdate 代码或远端内容，运行 Fast Gate 后可发布。
   - **YELLOW**：Shader、asmdef/引用变动、未知归属资产或敏感 AOT API，必须运行 Full Gate。
   - **RED**：Base App 代码、内置启动内容、`ProjectSettings`、UPM、原生插件或 `Base App → HotUpdate` 依赖违规，直接阻止普通 Hot Patch，需走 Base App Release。
3. 运行**模拟发布（不上传）**核对上传文件数、可复用文件数、SHA256 与远端只读状态。
4. 执行**构建并发布**，等待远端 GET/Range 校验与版本指针切换完成。

### 版本号、Production 安全与回滚

- **版本号策略（`DailyHotUpdateVersionPolicy`）**：默认 `PackageVersion` 采用 UTC `YYYY.MM.DD.NNN`（如 `2026.09.24.001`），按当天已有版本递增；与不可变审计标识 `ReleaseId` 严格区分。
- **Production 强制约束**：
  - Git 工作区必须干净（任何 staged/unstaged/untracked 改动都会阻止发布），branch / commit / dirty 状态写入发布记录。
  - `MainHostServer` 与 `FallbackHostServer`（若填写）必须使用 `HTTPS`。
  - S3 凭证仅允许发送到 HTTPS 端点（本地回环调试除外）。
  - 不可变文件已存在但长度/SHA256 不同立即失败；全部文件上传并校验通过后才切换 `PackageVersion` 指针。
- **安全回滚（`HotUpdateReleaseRollbackService`）**：
  - 从 History 读取历史记录，先校验远端全部历史文件仍存在且长度/SHA256 一致；
  - 仅以 Compare-And-Swap 切换 `PackageVersion` 指针（**不重新上传**历史 DLL 或 Bundle）；
  - 切换后执行远端 Manifest/Bundle GET 与 Range 校验。若指针已切换但校验失败，返回 `PointerChanged = true`，并将原版本记为 `RolledBack`、目标版本记为 `RollbackUnverified`，避免掩盖半成功状态。

### 相关文档

- [HotUpdate 开发规范](HotUpdate-开发规范-Guide.md)
- [ResKit.CodeUpdate.HybridCLR 代码热更新指南](ResKit-CodeUpdate-HybridCLR-说明文档-Guide.md)
- [ResKit 统一资源管理指南](../../ResKit-统一资源-说明文档-Guide.md)

---

## English

### Role & Runtime Boundary

`HotUpdate Publisher` (`HotUpdatePublisherHubModule`, ToolsHub group: `热更新`) is an Editor-only build, gate, and publishing orchestrator. It never ships in the Player; runtime clients continue using:

```text
ResKit.GetContentUpdateProvider(...) -> YooAsset content update
  -> ResKit.CreateCustomScope(YooAssetResKitInstaller.LoaderKey, ...)
  -> ResKit.GetCodeUpdateProvider<HotUpdateSettings, HybridCLRUpdateResult>(HybridCLRResCodeUpdateProvider.ProviderId)
```

Optional HybridCLR and YooAsset Editor build adapters self-register into `HotUpdatePublisherBuildAdapters` at Editor load. If missing, the UI disables actions and reports exact blockers without coupling base ToolsHub to those SDKs.

### UI Sections & Three Primary Actions

The module exposes six tabs: **Overview**, **Changes**, **Build & Publish**, **Target**, **History**, and **Advanced**.

The Build & Publish tab exposes exactly three primary actions:

1. **Build Only & Check**: Runs `Preflight -> ClassifyChanges -> CompileHotUpdate -> ExportHybridCLRAssets -> BuildYooAsset -> ValidateArtifacts` with no remote access.
2. **Dry Run (No Upload)**: Extends Build Only with `RunReleaseGate -> PrepareUpload`, queries remote `Exists / GetInfo`, and prints a `New / Reuse` file and byte plan (`NoRemoteMutation = true`). Any immutable path conflict (length or SHA256 mismatch) fails Dry Run immediately.
3. **Build & Publish**: After user confirmation, executes the full pipeline: `Preflight -> ClassifyChanges -> CompileHotUpdate -> ExportHybridCLRAssets -> BuildYooAsset -> ValidateArtifacts -> RunReleaseGate -> PrepareUpload -> UploadFiles -> VerifyRemote -> PublishVersion -> Finalize`, recording an `Active` release only after all machine evidence passes.

### First-Time Setup

1. **Zero-CDN Development Default**: `Development` defaults to `LocalFolder` at `BuildArtifacts/HotUpdate/Local`, generating a `file:///` `MainHostServer` from `LocalFolderRoot + RemoteRoot`.
   - Suitable for local Editor or same-machine Windows Player iteration. `file:///` does not support HTTP Range resume and Android devices cannot read host disk paths—use a reachable HTTP endpoint for device or resume testing.
2. **Create a BaseRelease**: With the target platform and IL2CPP backend active, create a BaseRelease. The tool runs HybridCLR `Generate/All` and snapshots Unity/HybridCLR/YooAsset versions, scripting backend, AOT metadata files, and SHA256 hashes. Always bind hot patches to a matching BaseRelease instead of copying ad-hoc `HybridCLRData`.
3. **Configure AOT Metadata Subset**: Declare required runtime metadata keys in `Assets/Resources/HotUpdateSettings.asset` (`AotMetadataKeys`). The publisher exports only these keys and validates each against the selected BaseRelease.
4. **Configure YooAsset Business Collector**: Create an isolated business package (never reuse `StellarHotUpdateVerification`), or enable Addressable on your existing business package and include the manifest, HotUpdate DLL, and AOT metadata paths listed in the UI.
5. **Configure Publish Target**:
   - `LocalFolder`: Pick a local or mounted `LocalFolderRoot`; non-secret profile metadata is stored in project-scoped `EditorPrefs`.
   - `S3Compatible`: Configure `S3ServiceEndpoint`, `S3Bucket`, `S3Region`, and `CredentialProfileName`. Secrets are read at runtime via `EnvironmentVariableCredentialProvider` and are **never stored in Assets, EditorPrefs, or Git**.
     - Variable format: `STELLAR_HOTUPDATE_` + uppercase profile name (`-` replaced by `_`), e.g. `ProductionCdn` -> `STELLAR_HOTUPDATE_PRODUCTIONCDN`.
     - Value format: JSON `{"accessKeyId":"...","secretAccessKey":"...","sessionToken":"optional"}`.
   - Point `MainHostServer` directly to the YooAsset package directory without duplicating package name or `RemoteRoot`. Recommended layout: `/game/<environment>/<platform>/<base-app-version>/<package>/`.

### Daily Hot Patch Workflow

1. Confirm active platform, environment, `Base App Version`, `Package Name`, and next `PackageVersion` in **Overview**.
2. Refresh Git (`staged / unstaged / untracked`) and Unity asset classification in **Changes**:
   - **GREEN**: Recognized HotUpdate code or remote content; requires Fast Gate.
   - **YELLOW**: Shaders, asmdef/reference edits, unknown-layer assets, or AOT-sensitive APIs; requires Full Gate.
   - **RED**: Base App code, built-in startup content, `ProjectSettings`, UPM packages, native plugins, or `Base App → HotUpdate` dependency violations; blocks ordinary hot patch and requires a Base App Release.
3. Run **Dry Run (No Upload)** to verify `New / Reuse` counts, SHA256 hashes, and remote read-only checks.
4. Run **Build & Publish** and wait for remote GET/Range verification and `PackageVersion` pointer activation.

### Versioning, Production Safety & Rollback

- **Version Policy (`DailyHotUpdateVersionPolicy`)**: Generates UTC `YYYY.MM.DD.NNN` (e.g. `2026.09.24.001`) sequentially per day, kept separate from the immutable audit `ReleaseId`.
- **Production Guards**:
  - Clean Git workspace required (any staged, unstaged, or untracked change blocks Production); branch, commit, and dirty status are recorded in release provenance.
  - `MainHostServer` and optional `FallbackHostServer` must use `HTTPS`.
  - S3 credentials are only sent over HTTPS (or local loopback during development).
  - Immutable object conflicts abort upload; `PackageVersion` switches only after all files upload and pass remote verification.
- **Rollback (`HotUpdateReleaseRollbackService`)**:
  - Verifies every recorded file from History still exists remotely with matching length and SHA256;
  - Performs a compare-and-swap switch of the `PackageVersion` pointer only (never re-uploads old DLLs or bundles);
  - Runs remote Manifest/Bundle GET and Range verification. If verification fails after the pointer switched, `PointerChanged = true` is reported and History records `RolledBack` / `RollbackUnverified`.

### Related Guides

- [HotUpdate Development Conventions](HotUpdate-开发规范-Guide.md)
- [HybridCLR Code-Update Guide](ResKit-CodeUpdate-HybridCLR-说明文档-Guide.md)
- [ResKit Unified Resource Guide](../../ResKit-统一资源-说明文档-Guide.md)
