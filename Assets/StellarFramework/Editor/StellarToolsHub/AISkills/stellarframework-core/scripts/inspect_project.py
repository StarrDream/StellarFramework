#!/usr/bin/env python3
"""Inspect a Unity project's StellarFramework 2.0 installation, kits, and UPM state.

Zero third-party dependencies (Python 3 stdlib only). Intended for AI coding agents
to quickly inspect what Kits/Adapters/UPM packages are actually installed before
writing or modifying code.
"""

from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path
from typing import Dict, List, Set


REQUIRED_SKILLS = (
    "stellarframework-core",
    "stellarframework-ui",
    "stellarframework-resources-hotupdate",
    "stellarframework-gameplay-services",
    "stellarframework-integration-and-security",
    "stellarframework-setup-and-diagnostics",
)


def find_framework_search_roots(root: Path) -> List[Path]:
    roots: List[Path] = []
    assets = root / "Assets"
    if assets.is_dir():
        roots.append(assets)
    upm_local = root / "Packages" / "com.starrdream.stellarframework"
    if upm_local.is_dir():
        roots.append(upm_local)
    pkg_cache = root / "Library" / "PackageCache"
    if pkg_cache.is_dir():
        for entry in sorted(pkg_cache.glob("com.starrdream.stellarframework*")):
            if entry.is_dir():
                roots.append(entry)
    return roots


def is_asmdef_active(data: dict, installed_upm: Dict[str, str]) -> bool:
    constraints = [str(c).strip() for c in (data.get("defineConstraints") or []) if str(c).strip()]
    if not constraints:
        return True
    vd_by_define: Dict[str, List[str]] = {}
    for vd in (data.get("versionDefines") or []):
        if isinstance(vd, dict) and vd.get("define") and vd.get("name"):
            vd_by_define.setdefault(str(vd["define"]), []).append(str(vd["name"]))
    for constraint in constraints:
        if constraint.startswith("!"):
            continue
        pkgs = vd_by_define.get(constraint)
        if pkgs and not any(pkg in installed_upm for pkg in pkgs):
            return False
    return True


def read_json(path: Path) -> dict:
    if not path.is_file():
        return {}
    try:
        return json.loads(path.read_text(encoding="utf-8-sig"))
    except (OSError, json.JSONDecodeError):
        return {}


def read_unity_version(root: Path) -> str:
    version_file = root / "ProjectSettings" / "ProjectVersion.txt"
    if not version_file.is_file():
        return "unknown"
    text = version_file.read_text(encoding="utf-8", errors="replace")
    match = re.search(r"m_EditorVersion:\s*(\S+)", text)
    return match.group(1) if match else "unknown"


def discover_stellar_assemblies(root: Path, installed_upm: Dict[str, str]) -> Dict[str, List[str]]:
    runtime: List[str] = []
    editor: List[str] = []
    tests: List[str] = []
    for search_root in find_framework_search_roots(root):
        for asmdef in sorted(search_root.rglob("*.asmdef")):
            data = read_json(asmdef)
            name = str(data.get("name", "")).strip()
            if not name.startswith("StellarFramework"):
                continue
            if not is_asmdef_active(data, installed_upm):
                continue
            platforms = data.get("includePlatforms") or []
            if "Tests" in name or "TestAssemblies" in (data.get("optionalUnityReferences") or []):
                tests.append(name)
            elif "Editor" in platforms or name.endswith(".Editor"):
                editor.append(name)
            else:
                runtime.append(name)

    return {
        "runtime": sorted(set(runtime)),
        "editor": sorted(set(editor)),
        "tests": sorted(set(tests)),
    }


def collect_installed_upm(root: Path) -> Dict[str, str]:
    installed: Dict[str, str] = {}
    lock_data = read_json(root / "Packages" / "packages-lock.json")
    for pkg_id, info in (lock_data.get("dependencies") or {}).items():
        if isinstance(info, dict):
            installed[str(pkg_id)] = str(info.get("version", ""))

    manifest_data = read_json(root / "Packages" / "manifest.json")
    for pkg_id, spec in (manifest_data.get("dependencies") or {}).items():
        installed[str(pkg_id)] = str(spec)
    return dict(sorted(installed.items()))


def check_ai_skills(root: Path) -> dict:
    present: List[str] = []
    missing: List[str] = []
    for name in REQUIRED_SKILLS:
        skill_path = root / ".agents" / "skills" / name / "SKILL.md"
        if skill_path.is_file():
            present.append(name)
        else:
            missing.append(name)
    return {
        "agentsMd": (root / "AGENTS.md").is_file(),
        "installedSkills": present,
        "missingSkills": missing,
    }


def infer_capabilities(runtime_assemblies: List[str]) -> Dict[str, bool]:
    asm_set: Set[str] = set(runtime_assemblies)
    return {
        "coreMsv": "StellarFramework" in asm_set or "StellarFramework.Runtime" in asm_set,
        "uiKit": "StellarFramework.UIKit" in asm_set,
        "uiAdaptationKit": "StellarFramework.UIAdaptationKit" in asm_set,
        "localizationKit": "StellarFramework.LocalizationKit.Core" in asm_set,
        "localizationResKit": "StellarFramework.LocalizationKit.ResKit" in asm_set,
        "resKit": "StellarFramework.ResKit" in asm_set,
        "yooAsset": "StellarFramework.ResKit.YooAsset" in asm_set,
        "hybridClrCodeUpdate": "StellarFramework.ResKit.CodeUpdate.HybridCLR" in asm_set,
        "httpKit": "StellarFramework.HttpKit" in asm_set,
        "audioKit": "StellarFramework.AudioKit" in asm_set,
        "poolKit": "StellarFramework.PoolKit" in asm_set,
        "saveKit": "StellarFramework.SaveKit.Core" in asm_set,
        "settingsKit": "StellarFramework.SettingsKit" in asm_set,
        "configKit": "StellarFramework.ConfigKit.Core" in asm_set,
        "configKitResKit": "StellarFramework.ConfigKit.ResKit" in asm_set,
        "logKit": "StellarFramework.LogKit" in asm_set,
        "eventKit": "StellarFramework.EventKit" in asm_set,
        "bindableKit": "StellarFramework.BindableKit" in asm_set,
    }


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--project-root", default=".", help="Unity project root directory")
    args = parser.parse_args()

    root = Path(args.project_root).resolve()
    upm = collect_installed_upm(root)
    assemblies = discover_stellar_assemblies(root, upm)
    release_manifest = read_json(root / "RELEASE-MANIFEST.json")
    has_source_publisher = (
        root / "Assets/StellarFramework/Editor/StellarToolsHub/Modules/Packaging/StellarFrameworkPackagePublisher.cs"
    ).is_file()
    is_upm_install = "com.starrdream.stellarframework" in upm and not (root / "Assets/StellarFramework").is_dir()

    release_version = release_manifest.get("version")
    if not release_version:
        for sr in find_framework_search_roots(root):
            pkg_json = read_json(sr / "package.json")
            if pkg_json.get("name") == "com.starrdream.stellarframework" and pkg_json.get("version"):
                release_version = str(pkg_json["version"])
                break

    report = {
        "projectRoot": str(root),
        "unityVersion": read_unity_version(root),
        "projectKind": "source-or-sample" if has_source_publisher else ("consumer-upm" if is_upm_install else "consumer"),
        "releaseVersion": release_version or "unknown",
        "hasUnitySkills": "com.besty.unity-skills" in upm,
        "hasUniTask": "com.cysharp.unitask" in upm,
        "hasNewtonsoftJson": "com.unity.nuget.newtonsoft-json" in upm,
        "hasYooAssetUpm": "com.tuyoogame.yooasset" in upm,
        "hasHybridClrUpm": "com.code-philosophy.hybridclr" in upm,
        "capabilities": infer_capabilities(assemblies["runtime"]),
        "assemblies": assemblies,
        "aiSkills": check_ai_skills(root),
    }

    print(json.dumps(report, ensure_ascii=False, indent=2))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
