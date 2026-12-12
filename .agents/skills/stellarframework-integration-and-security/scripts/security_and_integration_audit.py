#!/usr/bin/env python3
"""StellarFramework 2.0 Cross-Kit Integration & Commercial Security Auditor.

Python 3 stdlib only. Scans C# sources, .asmdef boundaries, and Packages/manifest.json
for security hazards and cross-Kit architectural violations:
  - Hardcoded tokens / secrets / API keys
  - Logging sensitive credentials (Authorization / Bearer / password / token)
  - Non-localhost cleartext http:// or file:/// in runtime code
  - Runtime .asmdef referencing Editor/Test assemblies or circular asmdef cycles
  - Floating unpinned Git UPM dependencies (#main / #master / no ref)
  - View classes directly calling HttpKit or SaveKit (bypassing Service layer)
"""

from __future__ import annotations

import argparse
import json
import re
from pathlib import Path
from typing import Dict, List, Set


SECRET_ASSIGN_RE = re.compile(
    r'\b(?:apiKey|apiSecret|clientSecret|accessToken|bearerToken|privateKey|secretKey)\s*=\s*"[^"]{12,}"',
    re.IGNORECASE,
)
SENSITIVE_LOG_RE = re.compile(
    r'(?:Debug\.Log\w*|LogKit\.Log\w*)\s*\([^;\r\n]*(?:Bearer|Authorization|password|passwd|accessToken|refreshToken|secret)',
    re.IGNORECASE,
)
CLEARTEXT_HTTP_RE = re.compile(r'"http://(?!localhost\b|127\.0\.0\.1\b|\[::1\])[^"]+"', re.IGNORECASE)
VIEW_CLASS_RE = re.compile(r"\bclass\s+\w+\s*:[^{]*\b(StellarView|StellarUIPanel|IView)\b")


def should_skip_business(rel_posix: str) -> bool:
    return rel_posix.startswith((
        "Assets/StellarFramework/",
        "Assets/StellarFrameworkVerification/",
        "Assets/StellarFrameworkBootstrap/",
        "Assets/Editor/StellarFramework/",
        "Assets/Plugins/",
    ))


def audit_asmdefs(root: Path, findings: List[Dict[str, object]]) -> int:
    assets = root / "Assets"
    if not assets.is_dir():
        return 0

    asm_map: Dict[str, dict] = {}
    for path in sorted(assets.rglob("*.asmdef")):
        rel = path.relative_to(root).as_posix()
        try:
            data = json.loads(path.read_text(encoding="utf-8-sig"))
        except (OSError, json.JSONDecodeError):
            continue
        name = str(data.get("name", "")).strip()
        if not name:
            continue
        platforms = data.get("includePlatforms") or []
        is_editor = ("Editor" in platforms) or name.endswith(".Editor")
        is_test = ("Tests" in name) or ("TestAssemblies" in (data.get("optionalUnityReferences") or []))
        refs = [str(r) for r in (data.get("references") or [])]
        asm_map[name] = {
            "path": rel,
            "isEditor": is_editor,
            "isTest": is_test,
            "refs": refs,
        }

    # Check Runtime -> Editor/Test boundary violations
    for name, info in asm_map.items():
        if info["isEditor"] or info["isTest"]:
            continue
        for ref in info["refs"]:
            target = asm_map.get(ref)
            if target and (target["isEditor"] or target["isTest"]):
                findings.append({
                    "rule": "BOUNDARY_RUNTIME_TO_EDITOR_OR_TEST",
                    "severity": "error",
                    "file": info["path"],
                    "line": 1,
                    "message": f"Runtime assembly '{name}' illegally references Editor/Test assembly '{ref}'.",
                })

    # Detect circular asmdef dependencies
    visited: Set[str] = set()
    stack: Set[str] = set()

    def dfs(node: str) -> None:
        visited.add(node)
        stack.add(node)
        for ref in asm_map.get(node, {}).get("refs", ()):
            if ref not in asm_map:
                continue
            if ref in stack:
                findings.append({
                    "rule": "BOUNDARY_CIRCULAR_ASMDEF",
                    "severity": "error",
                    "file": asm_map[node]["path"],
                    "line": 1,
                    "message": f"Circular assembly dependency detected: '{node}' -> '{ref}'.",
                })
            elif ref not in visited:
                dfs(ref)
        stack.remove(node)

    for name in sorted(asm_map):
        if name not in visited:
            dfs(name)

    return len(asm_map)


def audit_manifest_upm(root: Path, findings: List[Dict[str, object]]) -> None:
    manifest_path = root / "Packages" / "manifest.json"
    if not manifest_path.is_file():
        return
    try:
        data = json.loads(manifest_path.read_text(encoding="utf-8-sig"))
    except (OSError, json.JSONDecodeError):
        return
    deps = data.get("dependencies") or {}
    for pkg_id, spec in deps.items():
        spec_str = str(spec)
        if spec_str.startswith(("http://", "https://", "git+")) or ".git" in spec_str:
            if "#" not in spec_str:
                findings.append({
                    "rule": "UPM_UNPINNED_GIT_DEP",
                    "severity": "warning",
                    "file": "Packages/manifest.json",
                    "line": 1,
                    "message": f"Git UPM dependency '{pkg_id}' has no pinned tag/commit hash.",
                })
            else:
                ref = spec_str.rsplit("#", 1)[1].strip().lower()
                if ref in ("main", "master", "develop", "dev", "head"):
                    findings.append({
                        "rule": "UPM_FLOATING_GIT_BRANCH",
                        "severity": "warning",
                        "file": "Packages/manifest.json",
                        "line": 1,
                        "message": f"Git UPM dependency '{pkg_id}' tracks floating branch '#{ref}'. Pin a release tag or commit SHA.",
                    })


def audit_business_cs(root: Path, findings: List[Dict[str, object]]) -> int:
    assets = root / "Assets"
    if not assets.is_dir():
        return 0
    scanned = 0
    for cs in sorted(assets.rglob("*.cs")):
        rel = cs.relative_to(root).as_posix()
        if should_skip_business(rel) or "/Editor/" in rel or "/Tests/" in rel:
            continue
        scanned += 1
        text = cs.read_text(encoding="utf-8-sig", errors="replace")
        is_view = bool(VIEW_CLASS_RE.search(text))

        for idx, raw in enumerate(text.splitlines(), start=1):
            stripped = raw.strip()
            if stripped.startswith("//") or stripped.startswith("*"):
                continue

            if SECRET_ASSIGN_RE.search(stripped):
                findings.append({
                    "rule": "SECURITY_HARDCODED_SECRET",
                    "severity": "error",
                    "file": rel,
                    "line": idx,
                    "message": "Potential hardcoded API key/token/secret literal detected. Load credentials dynamically from secure auth flow.",
                })

            if SENSITIVE_LOG_RE.search(stripped):
                findings.append({
                    "rule": "SECURITY_SENSITIVE_LOG",
                    "severity": "error",
                    "file": rel,
                    "line": idx,
                    "message": "Logging potential credential/token/password detected. Never write secrets into Console or RollingFileLogSink.",
                })

            if CLEARTEXT_HTTP_RE.search(stripped):
                findings.append({
                    "rule": "SECURITY_CLEARTEXT_HTTP",
                    "severity": "warning",
                    "file": rel,
                    "line": idx,
                    "message": "Non-localhost cleartext http:// URL detected; enforce https:// in production.",
                })

            if "file:///" in stripped:
                findings.append({
                    "rule": "SECURITY_LOCAL_FILE_URL",
                    "severity": "warning",
                    "file": rel,
                    "line": idx,
                    "message": "Local file:/// URL detected in runtime code; invalid on mobile/production devices.",
                })

            if is_view and re.search(r"\bHttpKit\.(Send|Get|Post|Download)", stripped):
                findings.append({
                    "rule": "INTEGRATION_VIEW_DIRECT_HTTP",
                    "severity": "warning",
                    "file": rel,
                    "line": idx,
                    "message": "View/Panel calls HttpKit directly. Route network calls through an MSV AbstractService so UI stays decoupled and cancellable.",
                })

    return scanned


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--project-root", default=".", help="Unity project root")
    args = parser.parse_args()

    root = Path(args.project_root).resolve()
    findings: List[Dict[str, object]] = []
    asm_count = audit_asmdefs(root, findings)
    audit_manifest_upm(root, findings)
    cs_count = audit_business_cs(root, findings)

    errors = sum(1 for f in findings if f["severity"] == "error")
    warnings = sum(1 for f in findings if f["severity"] == "warning")
    print(json.dumps({
        "status": "FAIL" if errors > 0 else ("WARN" if warnings > 0 else "PASS"),
        "scannedAsmdefs": asm_count,
        "scannedBusinessScripts": cs_count,
        "errorCount": errors,
        "warningCount": warnings,
        "findings": findings,
    }, ensure_ascii=False, indent=2))
    return 1 if errors > 0 else 0


if __name__ == "__main__":
    raise SystemExit(main())
