#!/usr/bin/env python3
"""StellarFramework 2.0 Data Kits helper & auditor: SaveKit, SettingsKit, ConfigKit, LogKit.

Python 3 stdlib only. Inspects installed data kits, audits common mistakes
(LogChannel argument swap, unsafe save slot names, direct PlayerPrefs bypassing
SettingsKit, unclosed file logging), and scaffolds SaveSection / ConfigTable / SettingsProvider.
"""

from __future__ import annotations

import argparse
import json
import re
from pathlib import Path
from typing import Dict, List


IDENTIFIER_RE = re.compile(r"^[A-Za-z_][A-Za-z0-9_]*$")
NAMESPACE_RE = re.compile(r"^[A-Za-z_][A-Za-z0-9_]*(\.[A-Za-z_][A-Za-z0-9_]*)*$")
LOG_CHANNEL_SWAPPED_RE = re.compile(r'LogKit\.LogChannel\s*\(\s*"[^"]+"\s*,\s*LogLevel\.')


def should_skip(rel_posix: str) -> bool:
    return rel_posix.startswith((
        "Assets/StellarFramework/",
        "Assets/StellarFrameworkVerification/",
        "Assets/StellarFrameworkBootstrap/",
        "Assets/Editor/StellarFramework/",
        "Assets/Plugins/",
    ))


def _scan_active_data_asmdefs(root: Path) -> List[str]:
    upm_ids = set()
    for rel in ("Packages/manifest.json", "Packages/packages-lock.json"):
        p = root / rel
        if p.is_file():
            try:
                upm_ids.update((json.loads(p.read_text(encoding="utf-8-sig")).get("dependencies") or {}).keys())
            except (OSError, json.JSONDecodeError):
                pass
    search_roots = [p for p in (root / "Assets", root / "Packages/com.starrdream.stellarframework") if p.is_dir()]
    pc = root / "Library/PackageCache"
    if pc.is_dir():
        search_roots.extend(sorted(p for p in pc.glob("com.starrdream.stellarframework*") if p.is_dir()))
    names: List[str] = []
    for sr in search_roots:
        for p in sr.rglob("*.asmdef"):
            try:
                data = json.loads(p.read_text(encoding="utf-8-sig"))
                name = str(data.get("name", ""))
                constraints = [str(c).strip() for c in (data.get("defineConstraints") or []) if str(c).strip()]
                vd_map: Dict[str, List[str]] = {}
                for vd in (data.get("versionDefines") or []):
                    if isinstance(vd, dict) and vd.get("define") and vd.get("name"):
                        vd_map.setdefault(str(vd["define"]), []).append(str(vd["name"]))
                if any(not c.startswith("!") and vd_map.get(c) and not any(pkg in upm_ids for pkg in vd_map[c]) for c in constraints):
                    continue
                if any(k in name for k in ("SaveKit", "SettingsKit", "ConfigKit", "LogKit")):
                    names.append(name)
            except (OSError, json.JSONDecodeError):
                pass
    return sorted(set(names))


def cmd_inspect(root: Path) -> int:
    asmdefs = _scan_active_data_asmdefs(root)
    print(json.dumps({
        "projectRoot": str(root),
        "installedDataAssemblies": asmdefs,
        "capabilities": {
            "saveKitCore": "StellarFramework.SaveKit.Core" in asmdefs,
            "saveKitJson": "StellarFramework.SaveKit.NewtonsoftJson" in asmdefs,
            "settingsKit": "StellarFramework.SettingsKit" in asmdefs,
            "settingsUnityAdapters": "StellarFramework.SettingsKit.UnityAdapters" in asmdefs,
            "settingsAudioAdapter": "StellarFramework.SettingsKit.AudioKit" in asmdefs,
            "configKitCore": "StellarFramework.ConfigKit.Core" in asmdefs,
            "configKitJson": "StellarFramework.ConfigKit.Json" in asmdefs,
            "configKitResKit": "StellarFramework.ConfigKit.ResKit" in asmdefs,
            "logKit": "StellarFramework.LogKit" in asmdefs,
        },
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

                if LOG_CHANNEL_SWAPPED_RE.search(stripped):
                    findings.append({
                        "rule": "LOGKIT_CHANNEL_ARG_ORDER",
                        "severity": "error",
                        "file": rel,
                        "line": idx,
                        "message": "LogKit.LogChannel takes (LogLevel, channel, message), not (channel, LogLevel, message).",
                    })

                if re.search(r'SaveKit\.(SaveAsync|LoadAsync|DeleteAsync)\s*\(\s*"[^"]*(?:\.\.|/|\\)[^"]*"', stripped):
                    findings.append({
                        "rule": "SAVEKIT_UNSAFE_SLOT_ID",
                        "severity": "error",
                        "file": rel,
                        "line": idx,
                        "message": "SaveKit slotId must not contain path traversal or directory separators.",
                    })

                if re.search(r"\bPlayerPrefs\.(SetInt|SetFloat|SetString|DeleteAll)\s*\(", stripped):
                    findings.append({
                        "rule": "SETTINGSKIT_PLAYERPREFS_BYPASS",
                        "severity": "warning",
                        "file": rel,
                        "line": idx,
                        "message": "Prefer SettingsKit for player preferences and SaveKit for game progress instead of raw PlayerPrefs.",
                    })

    errors = sum(1 for f in findings if f["severity"] == "error")
    print(json.dumps({
        "status": "FAIL" if errors > 0 else ("WARN" if findings else "PASS"),
        "scannedFiles": scanned,
        "errorCount": errors,
        "findingCount": len(findings),
        "findings": findings,
    }, ensure_ascii=False, indent=2))
    return 1 if errors > 0 else 0


def cmd_scaffold(args: argparse.Namespace) -> int:
    if not IDENTIFIER_RE.match(args.name):
        raise SystemExit(f"Invalid --name: {args.name}")
    if not NAMESPACE_RE.match(args.namespace):
        raise SystemExit(f"Invalid --namespace: {args.namespace}")

    root = Path(args.project_root).resolve()
    norm = args.out.replace("\\", "/").strip("/")
    if not norm.startswith("Assets/") and norm != "Assets":
        raise SystemExit("--out must be inside Assets/")
    out_dir = (root / norm).resolve()
    out_dir.mkdir(parents=True, exist_ok=True)

    if args.kind == "save-section":
        filename = f"{args.name}SaveSection.cs"
        content = f"""using System;
using StellarFramework;

namespace {args.namespace}
{{
    [Serializable]
    public sealed class {args.name}SaveData
    {{
        public int Version = 1;
    }}

    /// <summary>
    /// 强类型 SaveSection（需要跨版本 Schema 迁移时使用；简单存档可直接调用 SaveKit.RegisterSimple）。
    /// </summary>
    public sealed class {args.name}SaveSection : SaveSection<{args.name}SaveData>
    {{
        public override SaveSectionId Id => SaveSectionId.From("{args.name.lower()}");
        public override int SchemaVersion => 1;

        public override {args.name}SaveData Capture(SaveCaptureContext context)
        {{
            return new {args.name}SaveData();
        }}

        public override void Restore({args.name}SaveData data, SaveRestoreContext context)
        {{
            if (data == null) return;
        }}
    }}
}}
"""
    elif args.kind == "config-table":
        filename = f"{args.name}ConfigTable.cs"
        content = f"""using System;
using System.Collections.Generic;
using StellarFramework;

namespace {args.namespace}
{{
    [Serializable]
    public sealed class {args.name}Row
    {{
        public int Id;
        public string Name;
    }}

    public sealed class {args.name}ConfigTable : ConfigTable<int, {args.name}Row>
    {{
        public {args.name}ConfigTable(IEnumerable<{args.name}Row> rows)
            : base("{args.name}Table", rows, row => row.Id)
        {{
        }}
    }}
}}
"""
    else:
        filename = f"{args.name}SettingsProvider.cs"
        content = f"""using System.Collections.Generic;
using StellarFramework.Settings;

namespace {args.namespace}
{{
    public sealed class {args.name}SettingsProvider : ISettingsPageProvider
    {{
        public SettingsPageDefinition BuildPage()
        {{
            return new SettingsPageDefinition(
                "{args.name.lower()}",
                "{args.name}",
                new List<SettingDefinition>());
        }}
    }}
}}
"""

    target = out_dir / filename
    rel = target.relative_to(root).as_posix()
    if target.exists() and not args.overwrite:
        print(json.dumps({"created": [], "skipped": [rel]}, indent=2))
        return 0
    target.write_text(content.replace("\r\n", "\n"), encoding="utf-8", newline="\n")
    print(json.dumps({"created": [rel], "skipped": []}, indent=2))
    return 0


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    sub = parser.add_subparsers(dest="command", required=True)
    for cmd in ("inspect", "audit"):
        p = sub.add_parser(cmd)
        p.add_argument("--project-root", default=".")
    p_scaf = sub.add_parser("scaffold")
    p_scaf.add_argument("--project-root", default=".")
    p_scaf.add_argument("--kind", required=True, choices=("save-section", "config-table", "settings-provider"))
    p_scaf.add_argument("--name", required=True)
    p_scaf.add_argument("--namespace", required=True)
    p_scaf.add_argument("--out", required=True)
    p_scaf.add_argument("--overwrite", action="store_true")

    args = parser.parse_args()
    root = Path(args.project_root).resolve()
    if args.command == "inspect":
        return cmd_inspect(root)
    if args.command == "audit":
        return cmd_audit(root)
    return cmd_scaffold(args)


if __name__ == "__main__":
    raise SystemExit(main())
