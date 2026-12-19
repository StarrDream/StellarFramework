# CDN 资源发布指南 / Resource Publisher Guide

## 中文

入口：`StellarFramework → Tools Hub → 资源管理 → CDN 资源发布`（对应独立 Profile `reskit.resource.publisher.tools`，仅依赖 `toolshub.core`，不依赖 HybridCLR）。

用于将 YooAsset 构建好的单包版本产物安全发布到本地目录或 S3 兼容对象存储，并在发布后执行远端抽检或全量 SHA-256 校验。

### 1. 发布流程

1. 先用 **YooAsset 资源构建** 生成完整的单版本目录（包含 `.version`、`.bytes`、`.hash` 与 Bundle 文件）。
2. 在本页面选择该版本目录，填写发布根目录名、目标平台、Package 名称和版本号。
3. 切换 `Development` / `Staging` / `Production` 环境并配置主/备 CDN 基础 URL；工具自动拼接 `<根目录>/<平台>/<Package>/` 相对路径。
4. 选择发布目标：本地文件夹/挂载盘，或 S3 兼容存储。
   - **安全要求**：S3 凭证统一从 `STELLAR_RESOURCE_<PROFILE>` 环境变量读取，绝不明文落盘到工程或资产中。
5. 先点击 **预览差异（不上传）**：
   - 内容完全一致的不可变对象直接复用；
   - 若远端同名不可变对象内容不一致，工具会立即阻断上传，防止污染线上版本。
6. 确认无误后点击 **上传并发布版本**：所有不可变文件上传并校验字节长度和 SHA-256 后，才通过 CAS 更新 `.version` 指针。
7. 发布后可执行 **CDN 快速抽检**（核对版本和代表文件）或 **CDN 全量 SHA-256 校验**（拉取全量文件逐一比对，快速抽检不等同于全量校验）。

### 2. 安全边界与约束

- `Production` 环境强制要求 HTTPS。
- HTTP(S) CDN 地址仅用于只读校验；上传目标仅支持本地文件夹或 S3 兼容存储。
- 发布器跳过 `.meta`、构建缓存和临时文件，仅上传合法的 YooAsset 版本产物。
- 发布配置保存在本机 `EditorPrefs` 中，不会自动把远端地址硬编码进客户端 Player。
- 底层发布目标已具备 `RollbackAsync` 能力，跨版本历史回滚界面将在发布历史索引补齐后开放。

---

## English

Entry: `StellarFramework → Tools Hub → Asset Management → Resource Publisher` (standalone profile `reskit.resource.publisher.tools`; depends only on `toolshub.core`, no HybridCLR dependency).

Publishes built YooAsset package versions to a local folder or S3-compatible bucket with immutability checks and post-publish CDN verification.

### 1. Publishing Workflow

1. Build a complete package version via **YooAsset Build** (directory containing `.version`, `.bytes`, `.hash`, and bundle files).
2. Select that version directory, then set the publish root name, platform, package name, and version.
3. Select `Development`, `Staging`, or `Production` and configure primary/fallback CDN base URLs (`<root>/<platform>/<package>/` is appended automatically).
4. Choose a publish target: local/mounted folder or S3-compatible storage.
   - **Security**: S3 credentials are read from `STELLAR_RESOURCE_<PROFILE>` environment variables and are never saved into project assets.
5. Run **Preview Diff (No Upload)** first:
   - Identical immutable objects are reused;
   - Any hash mismatch against an existing remote immutable object aborts the upload immediately.
6. Run **Upload & Publish Version**: all immutable files are uploaded and verified for size + SHA-256 before atomically updating the `.version` pointer via CAS.
7. Run **CDN Quick Check** (version + representative files) or **CDN Full SHA-256 Verification** (reads and hashes every remote file; quick check is not a full verification).

### 2. Constraints & Safety

- `Production` enforces HTTPS URLs.
- HTTP(S) CDN URLs are used only for read-only verification; uploads target local folders or S3-compatible storage only.
- `.meta` files, caches, and temporary artifacts are excluded automatically.
- Publisher settings are stored in local `EditorPrefs` and are never injected into Player builds automatically.
- Underlying targets expose `RollbackAsync`; visual cross-version rollback UI awaits release history indexing.
