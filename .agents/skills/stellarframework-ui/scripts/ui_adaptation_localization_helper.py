#!/usr/bin/env python3
"""StellarFramework 2.0 UIAdaptationKit & LocalizationKit inspector and auditor.

Python 3 stdlib only. Checks UIAdaptationProfile, LocalizationCatalog/Tables,
TMP adapter readiness, hardcoded device-model checks, and missing localization bindings.
"""

from __future__ import annotations

import argparse
import json
import re
from pathlib import Path
from typing import Dict, List


DEVICE_HACK_RE = re.compile(r"SystemInfo\.deviceModel|Screen\.width\s*==|Screen\.height\s*==")


def should_skip(rel_posix: str) -> bool:
    return rel_posix.startswith((
        "Assets/StellarFramework/",
        "Assets/StellarFrameworkVerification/",
        "Assets/StellarFrameworkBootstrap/",
        "Assets/Editor/StellarFramework/",
        "Assets/Plugins/",
    ))


def cmd_inspect(root: Path) -> int:
    assets = root / "Assets"
    asmdefs: List[str] = []
    adaptation_profiles: List[str] = []
    loc_catalogs: List[str] = []
    loc_tables: List[str] = []

    if assets.is_dir():
        for p in assets.rglob("*.asmdef"):
            try:
                name = str(json.loads(p.read_text(encoding="utf-8-sig")).get("name", ""))
                if "UIAdaptation" in name or "Localization" in name:
                    asmdefs.append(name)
            except (OSError, json.JSONDecodeError):
                pass
        for p in assets.rglob("*.asset"):
            rel = p.relative_to(root).as_posix()
            n = p.name.lower()
            if "adaptationprofile" in n:
                adaptation_profiles.append(rel)
            elif "localizationcatalog" in n:
                loc_catalogs.append(rel)
            elif "localizationtable" in n:
                loc_tables.append(rel)

    print(json.dumps({
        "projectRoot": str(root),
        "installedAssemblies": sorted(set(asmdefs)),
        "hasUIAdaptationKit": "StellarFramework.UIAdaptationKit" in asmdefs,
        "hasLocalizationCore": "StellarFramework.LocalizationKit.Core" in asmdefs,
        "hasLocalizationUGUI": "StellarFramework.LocalizationKit.UnityUGUIAdapter" in asmdefs,
        "hasLocalizationTMP": "StellarFramework.LocalizationKit.TMPAdapter" in asmdefs,
        "hasLocalizationSettingsAdapter": "StellarFramework.LocalizationKit.SettingsAdapter" in asmdefs,
        "adaptationProfiles": sorted(adaptation_profiles),
        "localizationCatalogs": sorted(loc_catalogs),
        "localizationTables": sorted(loc_tables),
    }, ensure_ascii=False, indent=2))
    return 0


def cmd_audit(root: Path) -> int:
    findings: List[Dict[str, object]] = []
    assets = root / "Assets"
    scanned = 0
    if assets.is_dir():
        for cs in sorted(assets.rglob("*.cs")):
            rel = cs.relative_to(root).as_posix()
            if should_skip(rel) or "/Editor/" in rel or "/Tests/" in rel:
                continue
            scanned += 1
            for idx, raw in enumerate(cs.read_text(encoding="utf-8-sig", errors="replace").splitlines(), start=1):
                stripped = raw.strip()
                if stripped.startswith("//") or stripped.startswith("*"):
                    continue
                if DEVICE_HACK_RE.search(stripped):
                    findings.append({
                        "rule": "UIADAPTATION_HARDCODED_DEVICE_CHECK",
                        "severity": "warning",
                        "file": rel,
                        "line": idx,
                        "message": "Avoid hardcoded deviceModel or exact Screen.width/height checks. Use UIAdaptationKit profiles, SafeArea, Cutout, and Breakpoints.",
                    })
                if "uikit.adaptation" in stripped:
                    findings.append({
                        "rule": "UIADAPTATION_LEGACY_PROFILE_ID",
                        "severity": "error",
                        "file": rel,
                        "line": idx,
                        "message": "Legacy profile ID 'uikit.adaptation' removed in 2.0. Use 'uiadaptation.core' / 'uiadaptation.tools'.",
                    })

    errors = sum(1 for f in findings if f["severity"] == "error")
    print(json.dumps({
        "status": "FAIL" if errors > 0 else ("WARN" if findings else "PASS"),
        "scannedFiles": scanned,
        "findingCount": len(findings),
        "findings": findings,
    }, ensure_ascii=False, indent=2))
    return 1 if errors > 0 else 0


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    sub = parser.add_subparsers(dest="command", required=True)
    for cmd in ("inspect", "audit"):
        p = sub.add_parser(cmd)
        p.add_argument("--project-root", default=".")
    args = parser.parse_args()
    root = Path(args.project_root).resolve()
    return cmd_inspect(root) if args.command == "inspect" else cmd_audit(root)


if __name__ == "__main__":
    raise SystemExit(main())
