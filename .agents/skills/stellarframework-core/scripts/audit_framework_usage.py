#!/usr/bin/env python3
"""Static contract & anti-pattern auditor for StellarFramework 2.0 consumer code.

Scans business C# files under Assets/ (excluding Assets/StellarFramework/) to catch
MSV boundary violations, read-only contract leaks, ResKit bypasses, async void,
and removed v1 API references before compiling or opening a PR.
"""

from __future__ import annotations

import argparse
import json
import re
from pathlib import Path
from typing import Dict, List


REMOVED_V1_TOKENS = (
    "GlobalEnumEvent",
    "ActionEngineAsset",
    "ActionEngineRunner",
    "RegisterCustomLoader",
    "UnregisterCustomLoader",
    "RegisterLoaderFactory",
    "HybridCLRKit",
)

MUTABLE_IN_READONLY_RE = re.compile(
    r"\b(BindableProperty|BindableList|BindableDictionary|List|Dictionary|HashSet)\s*<"
)
VIEW_CLASS_RE = re.compile(r"\bclass\s+\w+\s*:[^{]*\b(StellarView|StellarUIPanel|IView)\b")
READONLY_INTERFACE_RE = re.compile(r"\binterface\s+IReadOnly\w*Model\b")


def should_skip(rel_posix: str) -> bool:
    skip_prefixes = (
        "Assets/StellarFramework/",
        "Assets/StellarFrameworkVerification/",
        "Assets/StellarFrameworkBootstrap/",
        "Assets/Editor/StellarFramework/",
        "Assets/Plugins/",
    )
    return rel_posix.startswith(skip_prefixes)


def audit_file(path: Path, project_root: Path) -> List[Dict[str, object]]:
    rel = path.relative_to(project_root).as_posix()
    text = path.read_text(encoding="utf-8-sig", errors="replace")
    lines = text.splitlines()
    findings: List[Dict[str, object]] = []

    is_view_file = bool(VIEW_CLASS_RE.search(text))
    in_readonly_interface = False
    brace_depth = 0

    for line_no, raw in enumerate(lines, start=1):
        stripped = raw.strip()
        if stripped.startswith("//") or stripped.startswith("*"):
            continue

        if READONLY_INTERFACE_RE.search(stripped):
            in_readonly_interface = True
            brace_depth = 0

        if in_readonly_interface:
            brace_depth += stripped.count("{") - stripped.count("}")
            if MUTABLE_IN_READONLY_RE.search(stripped):
                findings.append({
                    "rule": "MSV_READONLY_LEAK",
                    "severity": "error",
                    "file": rel,
                    "line": line_no,
                    "message": "IReadOnly*Model must expose read-only interfaces (IReadOnlyBindableProperty/List/Dictionary, IReadOnlyList/Dictionary), not mutable types.",
                })
            if brace_depth <= 0 and "}" in stripped:
                in_readonly_interface = False

        if is_view_file and re.search(r"\bGetModel\s*<", stripped):
            findings.append({
                "rule": "MSV_VIEW_MUTABLE_MODEL",
                "severity": "error",
                "file": rel,
                "line": line_no,
                "message": "View/Panel must call GetReadOnlyModel<T>() instead of mutable GetModel<T>().",
            })

        if re.search(r"\bResources\.Load(?:Async|All)?\s*[<(]", stripped) or "AssetBundle.LoadFromFile" in stripped:
            findings.append({
                "rule": "RESKIT_BYPASS",
                "severity": "warning",
                "file": rel,
                "line": line_no,
                "message": "Prefer loading assets through ResKit / ResScope instead of calling Resources.Load or AssetBundle.LoadFromFile directly.",
            })

        if re.search(r"\basync\s+void\b", stripped):
            findings.append({
                "rule": "ASYNC_VOID",
                "severity": "warning",
                "file": rel,
                "line": line_no,
                "message": "Avoid 'async void'; use UniTask or UniTaskVoid so exceptions are not silently swallowed.",
            })

        for token in REMOVED_V1_TOKENS:
            if re.search(r"\b" + re.escape(token) + r"\b", stripped):
                findings.append({
                    "rule": "REMOVED_V1_API",
                    "severity": "error",
                    "file": rel,
                    "line": line_no,
                    "message": f"Removed StellarFramework v1 API detected: '{token}'. Use StellarFramework 2.0 equivalent.",
                })

    return findings


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--project-root", default=".", help="Unity project root")
    parser.add_argument("--target", default="Assets", help="Subdirectory under project root to audit")
    args = parser.parse_args()

    project_root = Path(args.project_root).resolve()
    scan_root = (project_root / args.target).resolve()
    findings: List[Dict[str, object]] = []
    scanned = 0

    if scan_root.is_dir():
        for cs_file in sorted(scan_root.rglob("*.cs")):
            rel = cs_file.relative_to(project_root).as_posix()
            if should_skip(rel):
                continue
            scanned += 1
            findings.extend(audit_file(cs_file, project_root))

    errors = sum(1 for item in findings if item["severity"] == "error")
    warnings = sum(1 for item in findings if item["severity"] == "warning")
    report = {
        "status": "FAIL" if errors > 0 else "PASS",
        "scannedFiles": scanned,
        "errorCount": errors,
        "warningCount": warnings,
        "findings": findings,
    }
    print(json.dumps(report, ensure_ascii=False, indent=2))
    return 1 if errors > 0 else 0


if __name__ == "__main__":
    raise SystemExit(main())
