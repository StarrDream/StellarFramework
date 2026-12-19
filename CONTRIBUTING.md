# Contributing to StellarFramework

感谢关注并参与 **StellarFramework**！ / Thank you for your interest in contributing to **StellarFramework**!

## Repository Structure / 仓库分工

- **[StellarFramework.Dev](https://github.com/StarrDream/StellarFramework.Dev)**：唯一开发源仓库（源码、完整 EditMode/PlayMode 测试、发布器模板）。**所有代码与文档 PR 请提交到 `StellarFramework.Dev`。**
- **[StellarFramework](https://github.com/StarrDream/StellarFramework)**：面向使用者的 UPM 与发布仓库，由 `Tools/RepositoryPublisher/publish_repositories.py` 自动构建同步。欢迎在此仓库提交 Issue 反馈问题或建议。

## Development Guidelines / 开发规范

1. **MSV 单向数据流**：`Model` 负责状态，`Service` 负责业务与修改，`View` / `StellarUIPanel` 仅通过 `IReadOnlyModel` 契约读取和订阅状态，并在 `OnBind()` 中使用 `RegisterCleanup(...)` 释放订阅。
2. **模块化 `.asmdef` 边界**：核心运行时保持轻量，可选依赖（`YooAsset`、`HybridCLR`、`Addressables`、`TextMeshPro`）必须通过 `versionDefines` + `defineConstraints` 门控，确保空白工程一行 UPM 安装零编译报错。
3. **保留 Unity `.meta` 文件**：新增或移动 `Assets/` 下任何文件时，请确保配套 `.meta` 文件一并提交，保持 GUID 稳定。
4. **双语 ToolsHub**：新增 ToolsHub 界面文案请使用 `ToolsHubLocalization.T(zh, en)`（或在 `ToolModule` 中使用 `L(zh, en)`），支持中/英文实时切换。
5. **提交前验证**：在 Unity Editor 中确认无编译错误，并运行相关 EditMode / PlayMode 测试及 `python -m unittest discover -s Tools/RepositoryPublisher/tests -v`。

## Reporting Issues / 反馈问题

提交 Issue 时请使用对应模板，并附上：
- StellarFramework 版本与引入方式（UPM / `.unitypackage` / 源码）
- Unity 版本与目标平台
- 最小复现步骤与完整报错堆栈
