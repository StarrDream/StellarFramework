---
name: stellarframework-setup-and-diagnostics
description: Use when installing StellarFramework via UPM or unitypackage presets, scaffolding a new Unity game with ToolsHub, resolving package/asmdef errors, or running Unity Editor verification and tests.
---

# StellarFramework 2.0 Setup, ToolsHub & Diagnostics

Follow this skill when onboarding a project, troubleshooting package/compile issues, or verifying changes in Unity Editor.

## 1. Installation Paths

### Option A: One-Line UPM Git URL
Add via Unity Package Manager (`+ -> Add package from git URL...`):
```text
https://github.com/StarrDream/StellarFramework.git?path=/Assets/StellarFramework#v2.0.0
```
Note: UPM `package.json` cannot declare Git-URL transitive dependencies directly. If your chosen Kits require `com.cysharp.unitask`, `com.tuyoogame.yooasset`, or `com.code-philosophy.hybridclr`, install those UPM packages in the consumer project's `Packages/manifest.json` (verify exact versions from `KitDistributionCatalog.json` or `RELEASE-MANIFEST.json`).

### Option B: Scenario Preset `.unitypackage` Export
From the main StellarFramework repository, open `StellarFramework -> Export` and choose one of the 3 presets (`preset.starter`, `preset.standard-game`, `preset.online-hotupdate`) or customize individual profiles.

## 2. 30-Second New Project Scaffolding

Open `StellarFramework -> Tools Hub -> Start Here -> 新项目向导 (New Game Setup)` (`ProjectSetupHubModule`):
- Enter `ProjectName`, `Namespace`, and an output folder inside `Assets/` (e.g., `Assets/_Project/Scripts/Bootstrap`).
- Generates `<ProjectName>App.cs` (`Architecture<T>` + `IReadOnlyModel` + `Model` + `Service`), `<ProjectName>Bootstrap.cs` (`StellarBootstrapBase`), and optional `<ProjectName>HomePanel.cs` (`StellarUIPanel`).
- Non-destructive by default (existing files are skipped unless overwrite is explicitly checked).

## 3. Editor Automation & Verification Discipline

- **UnitySkills / Unity MCP division**: Follow the project's installed UnitySkills (`unity-skills`) REST API or Unity MCP tool for Editor actions (asset refresh, compilation checks, scene/prefab operations, Test Runner). Follow the StellarFramework skills for framework contracts and APIs.
- Always confirm `/health` points to the intended Unity project before mutating Editor state or running tests.
- Never edit or delete `.meta` files blindly; preserve GUIDs, assembly definition boundaries (`Runtime` must never reference `Editor`; `Foundation` Kits must never depend on optional adapters or `Extensions`).

## 4. Common Troubleshooting Checklist

- **UPM Git dependency fails (`No 'git' executable was found`)**: Install Git for Windows/macOS, ensure `git` is in the system `PATH`, and restart both Unity Hub and Unity Editor.
- **UI panel fails to open**: Check `UIKitSettings`, `UIRoot`, prefab path/address, and that `UIKit.Instance.InitAsync()` ran before `OpenAsync`.
- **AssetBundle load fails**: Build bundles via ToolsHub `资源打包 (AssetBundle)` and confirm `AssetBundleManager.InitAsync()` executed.
- **Hot-update DLL SHA256 mismatch**: Re-export via ToolsHub `HybridCLR DLL 导出` and publish `HotUpdateManifest.json`, hot-update DLLs, and AOT metadata together in one content version.
- **Honest Verification Reporting**: Always separate (1) what was inspected, (2) which EditMode/PlayMode tests actually ran and passed, and (3) what was not run or requires target-device IL2CPP/CDN verification.

## 5. Bundled Unity Editor Controller (`scripts/unity_control.py`)

When `com.besty.unity-skills` is running in Unity Editor and Python 3 is available, use the bundled zero-dependency controller:

- Check health: `python .agents/skills/stellarframework-setup-and-diagnostics/scripts/unity_control.py --port 8090 health`
- Refresh & wait for reload: `python .agents/skills/stellarframework-setup-and-diagnostics/scripts/unity_control.py --port 8090 refresh`
- Inspect errors: `python .agents/skills/stellarframework-setup-and-diagnostics/scripts/unity_control.py --port 8090 console --filter Error`
- Open ToolsHub: `python .agents/skills/stellarframework-setup-and-diagnostics/scripts/unity_control.py --port 8090 menu --path "StellarFramework/Tools Hub"`
- Run EditMode/PlayMode tests: `python .agents/skills/stellarframework-setup-and-diagnostics/scripts/unity_control.py --port 8090 test --mode EditMode`
