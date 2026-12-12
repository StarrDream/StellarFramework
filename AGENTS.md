# StellarFramework Consumer Agent Guidance

This Unity project includes **StellarFramework 2.0** and its native AI Skills under `.agents/skills/`.

## How to Use These Skills

Before implementing, integrating, or reviewing code that touches StellarFramework, read the relevant skill(s):

- **Architecture, Startup (`StellarBootstrapBase`), MSV Read-Only Contracts, Kit/Preset Selection** (+ `inspect_project.py`, `scaffold_module.py`, `audit_framework_usage.py`):
  [stellarframework-core](.agents/skills/stellarframework-core/SKILL.md)
- **UIKit 2.0 (`StellarUIPanel`, `UISubViewBase`, Multi-Instance, Modal), UGUI Layout Iron Rules, UIAdaptationKit, LocalizationKit** (+ `uikit_helper.py`, `ui_adaptation_localization_helper.py`):
  [stellarframework-ui](.agents/skills/stellarframework-ui/SKILL.md)
- **ResKit 2.0 (`ResScope`, `RegisterLoader`), YooAsset Content Update, HybridCLR Code Update** (+ `reskit_helper.py`):
  [stellarframework-resources-hotupdate](.agents/skills/stellarframework-resources-hotupdate/SKILL.md)
- **HttpKit 2.0, AudioKit 2.0, PoolKit 2.0, SaveKit, SettingsKit, ConfigKit, LogKit, EventKit, ActionKit, FSMKit, TimeKit, BindableKit, SingletonKit** (+ `httpkit_helper.py`, `data_kits_helper.py`, `runtime_kits_helper.py`):
  [stellarframework-gameplay-services](.agents/skills/stellarframework-gameplay-services/SKILL.md)
- **Cross-Kit Integration Matrix, Deterministic Account Switch / Logout Teardown, and Commercial Security Guardrails** (+ `security_and_integration_audit.py`):
  [stellarframework-integration-and-security](.agents/skills/stellarframework-integration-and-security/SKILL.md)
- **UPM / Preset Setup, ToolsHub New Game Setup Wizard, Troubleshooting & Unity Verification** (+ `unity_control.py`):
  [stellarframework-setup-and-diagnostics](.agents/skills/stellarframework-setup-and-diagnostics/SKILL.md)

## Ground Rules

1. Verify installed APIs against the project's actual files, `.asmdef` definitions, `KitDistributionCatalog.json`, and `RELEASE-MANIFEST.json` — never assume an optional Kit or v1 API exists.
2. Preserve `.meta` files, GUIDs, and assembly boundaries (keep Editor tools out of Runtime assemblies).
3. Use the project's Unity Editor workflow (such as UnitySkills or Unity MCP when installed) for compilation, scene/prefab operations, and EditMode/PlayMode test runs, and report verified vs. unverified gates honestly.
