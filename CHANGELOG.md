# Changelog

All notable changes to **StellarFramework** are documented in this file.
Format follows [Keep a Changelog](https://keepachangelog.com/) and [Semantic Versioning](https://semver.org/).

## [2.1.0] - 2026-12-19

### Added
- **StellarFramework Dedicated MCP Server**: Built-in zero-dependency local MCP server (`Streamable HTTP`, JSON-RPC 2.0 `POST /mcp` + `GET /health`, default port `8095`) inside ToolsHub with 15 framework-focused tools (framework info, installed Kits, MSV architecture scanner, MSV boundary static audit, FrameworkDoc search/read, AI Skills status & deploy, MSV module scaffolding, ToolsHub module launcher, editor status & console logs, update check).
- **MCP Control Hub & Client Setup**: New `Stellar MCP 服务 / Stellar MCP Server` ToolsHub module featuring live status indicator, one-click endpoint copy, quick copy configs for Antigravity / Cursor / Claude Code / Codex, Read-Only safety mode, per-group tool toggles, custom port configuration, and live call history.
- **Modernized ToolsHub UI & Settings Drawer**: Redesigned ToolsHub shell with Dark/Light Unity theme support, persistent Topbar (version badge, live MCP status pill + copy URL + toggle switch + RO/RW badge + Settings button), slide-in right-hand Settings Drawer, and live stats Footer.
- **Full Chinese / English ToolsHub Localization**: Instant `中文 / EN` segmented switcher in Footer and Settings Drawer covering the ToolsHub shell, sidebar, Settings Drawer, MCP hub, and all built-in / Kit editor modules.
- **In-Editor Framework Update Checker & UPM Self-Updater**: Automatic startup release check against GitHub Releases (24h cooldown), manual check button, one-click UPM Git update for UPM-installed projects, safe guard for Dev/local source projects, and "Ignore this version" persistence until a newer release is published.
- **GitHub Repository Standardization**: Added Issue & PR templates, `CONTRIBUTING.md`, `SECURITY.md`, `CHANGELOG.md`, and refreshed bilingual README layout with MSV architecture diagram and visual banner.

## [2.0.0] - 2026-12-12

### Added
- **One-Line UPM Installation**: Native `Assets/StellarFramework/package.json` (`com.starrdream.stellarframework`) with `versionDefines + defineConstraints` gating for optional packages (`YooAsset`, `HybridCLR`, `Addressables`, `TMP`), `UpmDependencyBootstrap` auto-installing core `UniTask`, and native UPM `Samples~/TankArena`.
- **MSV Read-Only Contracts**: Strict read-only View boundaries (`IReadOnlyModel`, `IReadOnlyBindableProperty/List/Dictionary`, optional `BindableKit`), `StellarBootstrapBase` 5-stage startup/teardown, and ToolsHub New Project Setup wizard.
- **2.0 Kits & Cross-Platform Hardening**:
  - `UIKit 2.0`: `StellarUIPanel`, `UISubViewBase`, multi-instance, modal backdrop, sorting-order stride, input shield, and binding codegen.
  - `UIAdaptationKit`: SafeArea, cutout avoidance, hardware rounded-corner insets (including Android 12+ native probe), and responsive breakpoints.
  - `LocalizationKit`: UGUI/TMP localized text and localized images (`LocalizedImageView` / `ResKitLocalizedImageView`).
  - `ResKit 2.0`: `ResScope` lifetime management, `RegisterLoader`, YooAsset content-update & HybridCLR code-update providers, and standalone CDN resource publisher.
  - `HttpKit 2.0`: `BaseUrl`, interceptors, exponential retry policy, resumable downloads, account session isolation, and CAS `TryRefreshAuthToken` / `Logout`.
  - `ConfigKit / SaveKit / AudioKit / PoolKit / LogKit / SettingsKit`: Atomic config reload, `SaveKit.RegisterSimple` & WebGL `PlayerPrefsSaveStorage`, `AudioHandle` 3D/cooldown/concurrency, `GameObjectPool`, `RollingFileLogSink`, and `SettingsKit.QuickStart`.
- **Bundled AI Skills Ecosystem**: 6 domain Skills (`AGENTS.md` + `.agents/skills/stellarframework-*`) and 11 stdlib-only Python 3 inspection/scaffolding/audit scripts, deployable via ToolsHub.
- **MIT License**: Licensed under MIT for personal and commercial use.
