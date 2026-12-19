# HotUpdate 开发规范 / HotUpdate Development Conventions

## 中文

### 依赖方向与核心原则

运行时保持单向调用链：

```text
项目启动层 -> YooAsset 内容更新 Provider -> YooAsset ResScope -> ResKit.CodeUpdate.HybridCLR Provider -> HotUpdate 程序集
```

- `HotUpdate` 可依赖 `Base App` 暴露的稳定接口与允许的 Unity/第三方程序集。
- **严禁** `Base App → HotUpdate` 反向依赖：Base App 程序集（asmdef）不得引用 HotUpdate 程序集，也不得在字段、参数或返回值中出现 HotUpdate 类型。Base App 必须能在未加载热更程序集时独立编译并启动。
- `ResKit.CodeUpdate.HybridCLR` 不直接引用 `YooAsset`；`HotUpdate Publisher` 仅在 Editor 执行预检与发布，不进入 Player。

### 新项目目录约定与旧项目迁移

`HotUpdateDevelopmentConvention` 定义的新项目推荐分层：

| 目录 | 归属层 | 典型内容 | 发布方式 |
| --- | --- | --- | --- |
| `Assets/_Project/Base` | Base App | 启动引导、平台 Adapter、网络/存储基础层、原生 SDK Wrapper、稳定服务接口 | 随 Base App 安装包发布 |
| `Assets/_Project/HotUpdate` | HotUpdate | HybridCLR 热更 C# 源码与独立 HotUpdate asmdef（玩法、任务、UI 业务、活动逻辑） | HybridCLR 编译并随 YooAsset 远端发布 |
| `Assets/_Project/Content` | Remote Content | 需远端热更的场景、Prefab、数值配置、美术资源 | YooAsset 远端包 |
| `Assets/_Project/BaseContent` | Built-in Content | Bootstrap/Fallback 场景、更新/错误 UI、兜底字体与启动必需资源 | 随 Base App 内置 |

**旧项目渐进采用**：旧项目无需为了接入 Publisher 一次性迁移目录。Publisher 会结合 asmdef 成员关系、Unity 资产类型、PluginImporter 与 Build Settings 综合判断归属；无法明确归属的旧项目资产会归类为 `Unknown` 并升为 **YELLOW**（强制 Full Gate），不会因为目录名熟悉而静默认定安全。待团队按模块逐步迁移或显式配置收集规则后即可消除歧义。

### 程序集与 MonoBehaviour 边界

1. **独立 HotUpdate asmdef**：HotUpdate 代码必须编译在独立 asmdef 中（如 `HotUpdate` 或 `*.HotUpdate.*`）。修改 HotUpdate asmdef 的引用、平台约束或编译宏至少为 **YELLOW**；修改 Base App 源码或程序集引用为 **RED**。
2. **HotUpdate MonoBehaviour 仅限远端内容**：挂载 HotUpdate 程序集 `MonoBehaviour` 的 Prefab 与 Scene 只能放在 `Assets/_Project/Content` 等受 YooAsset 管理的远端目录中，禁止放进 `Assets/_Project/BaseContent`、`Resources`、`StreamingAssets` 或 Build Settings 内置场景。
3. **加载顺序**：客户端必须先完成 YooAsset 更新并通过 HybridCLR 加载 HotUpdate 程序集，随后再加载包含 HotUpdate 组件的远端 Prefab/Scene，否则脚本引用会丢失。Publisher 会递归检查嵌套 Prefab 的脚本引用，违规直接判 **RED**。
4. **Build Settings 场景**：建议仅保留 Bootstrap 与 Fallback 场景；业务场景统一交由 YooAsset 管理。

### 配置、Shader 与 AOT 敏感代码

- **配置优先数据化**：数值、文案、运营活动配置优先使用 JSON、二进制表或 YooAsset `ScriptableObject`，避免因为改一个数值而重新编译分发 HotUpdate DLL。
- **Shader 与渲染资产**：远端 `Shader`、`ShaderVariantCollection`、`ComputeShader` 及 URP Renderer Feature 变更属于 **YELLOW**，必须经 Full Gate 验证目标平台变体裁剪与渲染结果；修改 Graphics API、Player Graphics Settings 或原生图形插件属于 Base App 契约变更，需重新发包。
- **构建契约文件**：`ProjectSettings`、`Packages/manifest.json`、`Packages/packages-lock.json`、原生/平台插件（`PluginImporter`）变动均为 **RED**。
- **AOT 敏感 API**：反射发射、泛型跨 AOT 实例化或原生互操作相关变更会被静态提示为 **YELLOW**，最终以目标平台 Full Gate 与 IL2CPP 真机验证为准。

### Preflight 风险分级（GREEN / YELLOW / RED）

Publisher 在执行 Preflight 时合并 Git（staged / unstaged / untracked / deleted / renamed）与 Unity 元数据，按 `HotUpdateChangeSafety` 分级（`Base App → HotUpdate` 反向引用与 Editor-only asmdef 分开处理）：

| 风险等级 | 典型变更 | 发布门禁要求 |
| --- | --- | --- |
| **GREEN** | 已识别的 HotUpdate 源码或 YooAsset 远端内容，无 Base App 边界变动 | 有可发布载荷时运行 **Fast Gate** |
| **YELLOW** | `Shader`、asmdef/引用、未知归属旧项目资产、AOT 敏感 API 变更 | 必须运行 **Full Gate** 且通过目标平台验证 |
| **RED** | Base App 代码、内置内容、Build Settings 场景、`ProjectSettings`/UPM、原生插件、`Base App → HotUpdate` 依赖违规或内置资产引用 HotUpdate MonoBehaviour | **阻止普通 Hot Patch**，必须随新 Base App Release 发布 |

- 工作区中存在任意 **RED** 即整次阻止；**GREEN** 与 **YELLOW** 混合时按 **YELLOW** 执行 Full Gate。
- Git 状态、资产类型或 asmdef 图读取失败时必须直接报错，严禁降级为安全等级。
- 静态分类仅在 Editor Preflight 阶段执行，不替代编译、单元测试、Release Gate 或真机验收。

### 远端布局与版本溯源

- 远端目录按环境、平台、基包版本与 Package 隔离：`/game/<env>/<platform>/<base-app-version>/<package>/`（例如 `https://cdn.example.com/game/prod/android/1.0.0/DefaultPackage`）。
- `MainHostServer` 指向具体 Package 目录，Development / Staging / Production 严禁共享目录或 Bucket 前缀。
- Production 发布要求 Git 工作区干净；发布记录保留 Git branch、commit、dirty 状态、不可变 `ReleaseId` 与 UTC `PackageVersion`（`YYYY.MM.DD.NNN`）。

---

## English

### Dependency Direction & Core Rules

Runtime execution follows a strict one-way chain:

```text
App Startup -> YooAsset Content Update Provider -> YooAsset ResScope -> ResKit.CodeUpdate.HybridCLR Provider -> HotUpdate Assembly
```

- `HotUpdate` assemblies may depend on stable APIs exposed by `Base App` and approved Unity/third-party assemblies.
- **`Base App → HotUpdate` dependencies are forbidden**: no non-Editor Base App asmdef may reference a HotUpdate asmdef, nor declare HotUpdate types in fields, parameters, or return values. Base App must compile and boot without the hot-update assembly present.
- `ResKit.CodeUpdate.HybridCLR` has no direct reference to `YooAsset`, and `HotUpdate Publisher` is Editor-only.

### Directory Layout & Legacy Project Adoption

`HotUpdateDevelopmentConvention` defines four canonical roots for new projects:

| Directory | Layer | Typical Contents | Delivery |
| --- | --- | --- | --- |
| `Assets/_Project/Base` | Base App | Bootstrap, platform adapters, networking/storage infrastructure, native SDK wrappers, stable contracts | Shipped in Base App binary |
| `Assets/_Project/HotUpdate` | HotUpdate | HybridCLR C# source and dedicated HotUpdate asmdef (gameplay, missions, UI logic, live ops) | Compiled via HybridCLR, delivered via YooAsset |
| `Assets/_Project/Content` | Remote Content | Hot-updatable scenes, prefabs, configs, and art assets | YooAsset remote package |
| `Assets/_Project/BaseContent` | Built-in Content | Bootstrap/Fallback scenes, update/error UI, fallback fonts, startup assets | Built into Base App |

**Gradual adoption for legacy projects**: Existing projects do not need a big-bang folder migration. The publisher combines asmdef membership, Unity asset types, `PluginImporter` flags, and Build Settings scenes. Unclassified legacy assets resolve to `Unknown` and are escalated to **YELLOW** (requiring Full Gate) rather than silently treated as safe.

### Assembly & MonoBehaviour Boundaries

1. **Dedicated HotUpdate asmdef**: Keep hot-update C# in its own asmdef (e.g. `HotUpdate` or `*.HotUpdate.*`). Editing HotUpdate asmdef references, platform constraints, or define symbols is at least **YELLOW**; editing Base App source or assembly references is **RED**.
2. **Remote-only HotUpdate MonoBehaviours**: Prefabs and scenes referencing HotUpdate `MonoBehaviour` scripts must live under YooAsset remote roots such as `Assets/_Project/Content`—never under `Assets/_Project/BaseContent`, `Resources`, `StreamingAssets`, or Build Settings scenes.
3. **Load order**: Complete YooAsset update and load the HotUpdate assembly through HybridCLR before instantiating any remote prefab or scene that carries HotUpdate scripts. The publisher inspects nested prefabs as well and flags violations as **RED**.
4. **Build Settings scenes**: Keep only Bootstrap and Fallback scenes in Build Settings; load gameplay scenes through YooAsset.

### Configs, Shaders & AOT-Sensitive Code

- **Data over code**: Keep tuning numbers, copy, and live-ops tables in JSON, binary configs, or YooAsset `ScriptableObject` assets so numeric tweaks never require rebuilding `HotUpdate.dll`.
- **Shaders & rendering**: Changes to remote `Shader`, `ShaderVariantCollection`, `ComputeShader`, or URP Renderer Features are **YELLOW** and require Full Gate verification on target platforms. Graphics API, Player Graphics Settings, or native graphics plugin changes require a Base App Release.
- **Build contract files**: Edits to `ProjectSettings`, `Packages/manifest.json`, `Packages/packages-lock.json`, or native/platform plugins (`PluginImporter`) are always **RED**.
- **AOT-sensitive APIs**: Reflection emit, generic AOT instantiation risks, and native interop trigger a static **YELLOW** warning; target-platform IL2CPP Full Gate remains the final authority.

### Preflight Classification (GREEN / YELLOW / RED)

During Preflight, the publisher merges Git status (`staged`, `unstaged`, `untracked`, `deleted`, `renamed`) with Unity metadata and asmdef graphs (excluding Editor-only asmdefs from Player dependency checks):

| Risk Level | Typical Changes | Required Gate |
| --- | --- | --- |
| **GREEN** | Recognized HotUpdate source or YooAsset remote content with no Base App boundary changes | Run **Fast Gate** when player payload exists |
| **YELLOW** | `Shader` assets, asmdef/reference edits, unclassified legacy assets, AOT-sensitive API usage | **Full Gate** mandatory with target-platform verification |
| **RED** | Base App code, built-in content, Build Settings scenes, `ProjectSettings`/UPM, native plugins, `Base App → HotUpdate` reverse references, or built-in HotUpdate MonoBehaviours | **Blocks ordinary Hot Patch**; ship via Base App Release |

- Any single **RED** finding blocks the whole workspace from ordinary hot patching; mixed **GREEN** and **YELLOW** changes run Full Gate.
- Failures reading Git, AssetDatabase metadata, or asmdef graphs fail Preflight outright and are never downgraded to a safe level.
- Static classification runs only during Editor Preflight and never replaces compilation, unit tests, Release Gate, or on-device verification.

### Remote Layout & Provenance

- Isolate remote outputs by environment, platform, base app version, and package: `/game/<env>/<platform>/<base-app-version>/<package>/` (e.g. `https://cdn.example.com/game/prod/android/1.0.0/DefaultPackage`).
- Point `MainHostServer` directly to the package folder; never share directories or bucket prefixes across Development, Staging, and Production.
- Production releases require a clean Git workspace and record branch, commit, dirty flag, immutable `ReleaseId`, and UTC `PackageVersion` (`YYYY.MM.DD.NNN`).
