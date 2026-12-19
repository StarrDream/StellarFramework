# 按需导出 Kit 与预设指南 / Kit Export & Presets Guide

## 中文

入口：Unity 顶部菜单 `StellarFramework → Export`。

如果你不通过 UPM 整体安装，而是希望按模块裁剪后以 `.unitypackage` 交付到业务工程，可以使用导出窗口基于 `KitDistributionCatalog.json` 生成带依赖闭包的安装包。

### 1. 导出步骤

1. 在左侧列表勾选需要的 Kit、资源后端、适配层或编辑器工具（支持关键字搜索）。
2. 在右侧清单核对两项内容：
   - **你选择的功能**：手动勾选的目标项；
   - **自动补齐的必需依赖**：为保证编译和运行自动加入的底层依赖（不可单独取消，取消依赖它的上层功能后自动移除）。
3. 编辑器工具按 Kit 单独勾选；不勾选时不会强行带入 `ToolsHub`。
4. 按需勾选是否附带说明文档，点击 **选择保存位置并导出**。
5. 将生成的 `.unitypackage` 导入业务工程：内置引导器会先补齐第三方 UPM 依赖，再导入源码。

### 2. 常用组合参考

窗口内置三套快捷预设（`preset.starter`、`preset.standard-game`、`preset.online-hotupdate`），点击“使用方案”会替换当前选择，“加入当前选择”会叠加，应用后仍可自由增删：

| 业务需求 | 建议勾选 |
| --- | --- |
| 仅使用 Resources | `ResKit.Resources` |
| 仅使用 AssetBundle | `ResKit.AssetBundle`（构建工具按需另选） |
| 仅使用本地 Addressables | `ResKit.Addressables` |
| Resources + AssetBundle 共存 | 同时勾选两个加载后端 |
| YooAsset 加载与资源热更 | `ResKit.YooAsset` + `ResKit.ContentUpdate.YooAsset` |
| 仅需构建 YooAsset 资源包 | `reskit.yooasset.tools`（不强制带入运行时或 HybridCLR） |
| 增加 HybridCLR 代码热更 | 在资源后端基础上勾选 `ResKit.CodeUpdate.HybridCLR` |
| 纯网络与图片下载（无 UGUI） | `HttpKit` |
| 给 `Image` / `RawImage` 绑定网络图 | 追加勾选 `HttpKit.UnityUGUIAdapter` |

### 3. 导出边界

- 源码、文档和依赖会自动合并去重。
- 框架测试代码、验证场景和 Dev 维护工具不会进入业务导出包。
- “单文件源码与完整框架安装包”区域支持单独导出零依赖的 `StellarArchitecture.cs` 或 `StellarExtensions.cs`。

---

## English

Entry: Unity top menu `StellarFramework → Export`.

When offline delivery or selective module trimming is preferred over full UPM installation, the Exporter builds `.unitypackage` bundles with resolved dependency closure from `KitDistributionCatalog.json`.

### 1. Export Workflow

1. Select the Kits, resource backends, adapters, or Editor tools you need from the left list (searchable).
2. Review the right summary:
   - **Selected Features**: explicitly chosen items;
   - **Auto-Resolved Dependencies**: required modules pulled in automatically (removed automatically once nothing depends on them).
3. Editor tools are opt-in per Kit; `ToolsHub` is not forced into runtime-only exports.
4. Choose whether to include documentation, then click **Export**.
5. Import the `.unitypackage` into your target project; the bundled bootstrapper installs declared UPM dependencies before importing source files.

### 2. Common Selections

Three presets (`preset.starter`, `preset.standard-game`, `preset.online-hotupdate`) can replace or merge into your current selection:

| Requirement | Selection |
| --- | --- |
| Resources only | `ResKit.Resources` |
| AssetBundle only | `ResKit.AssetBundle` (+ optional build tool) |
| Local Addressables only | `ResKit.Addressables` |
| Mix Resources + AssetBundle | Select both loader adapters |
| YooAsset loading & content updates | `ResKit.YooAsset` + `ResKit.ContentUpdate.YooAsset` |
| YooAsset build tool only | `reskit.yooasset.tools` (no runtime or HybridCLR pulled in) |
| Add HybridCLR code hot-update | Add `ResKit.CodeUpdate.HybridCLR` |
| HTTP & texture download (no UGUI) | `HttpKit` |
| Bind remote images to `Image` / `RawImage` | Add `HttpKit.UnityUGUIAdapter` |

### 3. Package Hygiene

- Source files, docs, and dependencies are deduplicated automatically.
- Framework tests, verification scenes, and Dev-only tools are excluded from consumer packages.
- Single-file standalone exports (`StellarArchitecture.cs` and `StellarExtensions.cs`) are also available with zero Kit dependencies.
