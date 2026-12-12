#!/usr/bin/env python3
"""StellarFramework.Dev ResKit 2.0 & HotUpdate helper, AssetsMap lookup, and auditor.

Python 3 stdlib only. Anchored to StellarFramework.Dev's ResKit architecture:
  - ResKit.CreateScope / CreateCustomScope / RegisterLoader / UnregisterLoader
  - AssetsMap.cs canonical backend-neutral asset keys
  - Loaders: Resources, AssetBundle, Addressables, YooAsset
  - Providers: IResContentUpdateProvider (YooAsset), IResCodeUpdateProvider (HybridCLR)
"""

from __future__ import annotations

import argparse
import json
import re
from pathlib import Path
from typing import Dict, List


ASSETS_MAP_REL = Path("Assets/StellarFramework/Generated/AssetMap/AssetsMap.cs")
ASSETS_MAP_CONST_RE = re.compile(r'public const string\s+(@?\w+)\s*=\s*"(Assets/[^"\r\n]+)";')
IDENTIFIER_RE = re.compile(r"^[A-Za-z_][A-Za-z0-9_]*$")
NAMESPACE_RE = re.compile(r"^[A-Za-z_][A-Za-z0-9_]*(\.[A-Za-z_][A-Za-z0-9_]*)*$")

REMOVED_V1_RESKIT = (
    "RegisterCustomLoader",
    "UnregisterCustomLoader",
    "RegisterLoaderFactory",
    "HybridCLRKit",
)


def should_skip_business_file(rel_posix: str) -> bool:
    skip_prefixes = (
        "Assets/StellarFramework/",
        "Assets/StellarFrameworkVerification/",
        "Assets/StellarFrameworkBootstrap/",
        "Assets/Editor/StellarFramework/",
        "Assets/Plugins/",
    )
    return rel_posix.startswith(skip_prefixes)


def collect_upm_ids(root: Path) -> set:
    ids = set()
    for rel in ("Packages/manifest.json", "Packages/packages-lock.json"):
        p = root / rel
        if p.is_file():
            try:
                ids.update((json.loads(p.read_text(encoding="utf-8-sig")).get("dependencies") or {}).keys())
            except (OSError, json.JSONDecodeError):
                pass
    return ids


def is_asmdef_active(data: dict, upm_ids: set) -> bool:
    constraints = [str(c).strip() for c in (data.get("defineConstraints") or []) if str(c).strip()]
    if not constraints:
        return True
    vd_map: Dict[str, List[str]] = {}
    for vd in (data.get("versionDefines") or []):
        if isinstance(vd, dict) and vd.get("define") and vd.get("name"):
            vd_map.setdefault(str(vd["define"]), []).append(str(vd["name"]))
    for c in constraints:
        if c.startswith("!"):
            continue
        pkgs = vd_map.get(c)
        if pkgs and not any(pkg in upm_ids for pkg in pkgs):
            return False
    return True


def read_asmdef_names(root: Path) -> List[str]:
    names: List[str] = []
    upm_ids = collect_upm_ids(root)
    search_roots = [p for p in (root / "Assets", root / "Packages/com.starrdream.stellarframework") if p.is_dir()]
    pc = root / "Library/PackageCache"
    if pc.is_dir():
        search_roots.extend(sorted(p for p in pc.glob("com.starrdream.stellarframework*") if p.is_dir()))
    for sr in search_roots:
        for path in sr.rglob("*.asmdef"):
            try:
                data = json.loads(path.read_text(encoding="utf-8-sig"))
                name = str(data.get("name", "")).strip()
                if name.startswith("StellarFramework.ResKit") and is_asmdef_active(data, upm_ids):
                    names.append(name)
            except (OSError, json.JSONDecodeError):
                continue
    return sorted(set(names))


def check_define_enabled(root: Path, define: str) -> bool:
    ps = root / "ProjectSettings" / "ProjectSettings.asset"
    if not ps.is_file():
        return False
    text = ps.read_text(encoding="utf-8", errors="replace")
    return re.search(rf"\b{re.escape(define)}\b", text) is not None


def cmd_inspect(root: Path) -> int:
    assemblies = read_asmdef_names(root)
    assets_map = root / ASSETS_MAP_REL
    asset_key_count = 0
    if assets_map.is_file():
        asset_key_count = len(ASSETS_MAP_CONST_RE.findall(assets_map.read_text(encoding="utf-8-sig", errors="replace")))

    res_settings = [
        p.relative_to(root).as_posix()
        for p in (root / "Assets").rglob("ResKitRuntimeSettings*.asset")
    ] if (root / "Assets").is_dir() else []
    hot_settings = [
        p.relative_to(root).as_posix()
        for p in (root / "Assets").rglob("HotUpdateSettings*.asset")
    ] if (root / "Assets").is_dir() else []

    report = {
        "projectRoot": str(root),
        "installedResKitAssemblies": assemblies,
        "backends": {
            "resources": "StellarFramework.ResKit.Resources" in assemblies,
            "assetBundle": "StellarFramework.ResKit.AssetBundle" in assemblies,
            "addressables": "StellarFramework.ResKit.Addressables" in assemblies,
            "yooAssetLoader": "StellarFramework.ResKit.YooAsset" in assemblies,
            "yooAssetContentUpdate": "StellarFramework.ResKit.ContentUpdate.YooAsset" in assemblies,
            "hybridClrCodeUpdate": "StellarFramework.ResKit.CodeUpdate.HybridCLR" in assemblies,
        },
        "assetsMapExists": assets_map.is_file(),
        "assetsMapKeyCount": asset_key_count,
        "resKitRuntimeSettings": sorted(res_settings),
        "hotUpdateSettings": sorted(hot_settings),
        "hybridClrSettingsExists": (root / "ProjectSettings/HybridCLRSettings.asset").is_file(),
        "hybridClrEnableDefine": check_define_enabled(root, "HYBRIDCLR_ENABLE"),
        "streamingAssetBundlesExists": (root / "Assets/StreamingAssets/AssetBundles").is_dir(),
        "streamingYooExists": (root / "Assets/StreamingAssets/yoo").is_dir(),
    }
    print(json.dumps(report, ensure_ascii=False, indent=2))
    return 0


def cmd_lookup_key(root: Path, query: str, limit: int) -> int:
    assets_map = root / ASSETS_MAP_REL
    if not assets_map.is_file():
        print(json.dumps({"found": 0, "error": f"AssetsMap not found at {ASSETS_MAP_REL.as_posix()}"}, indent=2))
        return 1

    text = assets_map.read_text(encoding="utf-8-sig", errors="replace")
    q = query.strip().lower()
    matches = []
    for const_name, asset_path in ASSETS_MAP_CONST_RE.findall(text):
        if not q or q in const_name.lower() or q in asset_path.lower():
            matches.append({"const": const_name, "path": asset_path})
            if len(matches) >= limit:
                break

    print(json.dumps({"query": query, "found": len(matches), "matches": matches}, ensure_ascii=False, indent=2))
    return 0


def cmd_audit(root: Path) -> int:
    findings: List[Dict[str, object]] = []
    assets = root / "Assets"
    scanned = 0

    if assets.is_dir():
        for cs in sorted(assets.rglob("*.cs")):
            rel = cs.relative_to(root).as_posix()
            if should_skip_business_file(rel) or "/Editor/" in rel or "/Tests/" in rel:
                continue
            scanned += 1
            text = cs.read_text(encoding="utf-8-sig", errors="replace")
            lines = text.splitlines()

            # File-level lifecycle symmetry checks
            uses_scope = bool(re.search(r"ResKit\.(CreateScope|CreateCustomScope)\s*\(", text))
            disposes_scope = ("Dispose(" in text) or ("RegisterCleanup(" in text) or ("using (" in text) or ("using var " in text)
            if uses_scope and not disposes_scope:
                findings.append({
                    "rule": "RESKIT_SCOPE_LEAK",
                    "severity": "error",
                    "file": rel,
                    "line": 1,
                    "message": "File creates a ResScope via ResKit.CreateScope/CreateCustomScope without Dispose() or RegisterCleanup().",
                })

            uses_allocate = bool(re.search(r"ResKit\.Allocate\s*\(", text))
            uses_recycle = "ResKit.Recycle(" in text
            if uses_allocate and not uses_recycle:
                findings.append({
                    "rule": "RESKIT_ALLOCATE_WITHOUT_RECYCLE",
                    "severity": "error",
                    "file": rel,
                    "line": 1,
                    "message": "ResKit.Allocate() called without matching ResKit.Recycle() in the same file. Prefer ResScope + Dispose().",
                })

            for idx, raw in enumerate(lines, start=1):
                stripped = raw.strip()
                if stripped.startswith("//") or stripped.startswith("*"):
                    continue

                if re.search(r"\b(Resources\.Load(?:Async|All)?|AssetBundle\.LoadFromFile(?:Async)?|Addressables\.LoadAssetAsync|YooAssets\.LoadAssetAsync)\s*[<(]", stripped):
                    findings.append({
                        "rule": "RESKIT_DIRECT_BACKEND_BYPASS",
                        "severity": "warning",
                        "file": rel,
                        "line": idx,
                        "message": "Business code bypasses ResKit by calling a resource backend directly. Route through ResScope.",
                    })

                if "file:///" in stripped:
                    findings.append({
                        "rule": "RESKIT_LOCAL_FILE_URL_IN_RUNTIME",
                        "severity": "warning",
                        "file": rel,
                        "line": idx,
                        "message": "file:/// URL detected in runtime code. Never ship PC local disk paths to mobile/production builds.",
                    })

                for token in REMOVED_V1_RESKIT:
                    if re.search(rf"\b{re.escape(token)}\b", stripped):
                        findings.append({
                            "rule": "RESKIT_REMOVED_V1_API",
                            "severity": "error",
                            "file": rel,
                            "line": idx,
                            "message": f"Removed v1 ResKit API '{token}'. Use ResKit.RegisterLoader/UnregisterLoader or IResCodeUpdateProvider.",
                        })

    errors = sum(1 for f in findings if f["severity"] == "error")
    warnings = sum(1 for f in findings if f["severity"] == "warning")
    print(json.dumps({
        "status": "FAIL" if errors > 0 else ("WARN" if warnings > 0 else "PASS"),
        "scannedFiles": scanned,
        "errorCount": errors,
        "warningCount": warnings,
        "findings": findings,
    }, ensure_ascii=False, indent=2))
    return 1 if errors > 0 else 0


def validate_assets_dir(root: Path, rel_dir: str) -> Path:
    norm = rel_dir.replace("\\", "/").strip("/")
    if not norm or (norm != "Assets" and not norm.startswith("Assets/")):
        raise ValueError("--out must be inside Assets/")
    if any(part in ("", ".", "..") for part in norm.split("/")):
        raise ValueError("--out contains invalid path segment")
    target = (root / norm).resolve()
    assets_root = (root / "Assets").resolve()
    if target != assets_root and assets_root not in target.parents:
        raise ValueError("--out escapes Assets/")
    return target


def cmd_scaffold(args: argparse.Namespace) -> int:
    if not IDENTIFIER_RE.match(args.name):
        raise SystemExit(f"Invalid --name: {args.name}")
    if not NAMESPACE_RE.match(args.namespace):
        raise SystemExit(f"Invalid --namespace: {args.namespace}")

    root = Path(args.project_root).resolve()
    out_dir = validate_assets_dir(root, args.out)
    out_dir.mkdir(parents=True, exist_ok=True)

    if args.kind == "scope":
        filename = f"{args.name}AssetHost.cs"
        content = f"""using Cysharp.Threading.Tasks;
using StellarFramework.Res;
using UnityEngine;

namespace {args.namespace}
{{
    /// <summary>
    /// 基于 ResKit 2.0 ResScope 的确定性资源加载宿主：销毁时自动释放全部已加载资源。
    /// </summary>
    public sealed class {args.name}AssetHost : MonoBehaviour
    {{
        private ResScope _scope;

        public async UniTask<T> LoadAssetAsync<T>(string assetKey) where T : Object
        {{
            if (_scope == null)
            {{
                _scope = ResKit.CreateScope(ResLoadBackend.Resources, nameof({args.name}AssetHost));
            }}

            return await _scope.LoadAsync<T>(assetKey, destroyCancellationToken);
        }}

        private void OnDestroy()
        {{
            _scope?.Dispose();
            _scope = null;
        }}
    }}
}}
"""
    elif args.kind == "custom-loader":
        filename = f"{args.name}ResKitInstaller.cs"
        content = f"""using StellarFramework.Res;

namespace {args.namespace}
{{
    /// <summary>
    /// 使用 ResKit 2.0 统一 RegisterLoader / UnregisterLoader 接入第三方或自定义资源后端。
    /// </summary>
    public static class {args.name}ResKitInstaller
    {{
        public const string BackendKey = "{args.name}";

        public static void Install(System.Func<ResLoaderRequest, IResLoader> factory)
        {{
            ResKit.RegisterLoader(BackendKey, factory);
        }}

        public static void Uninstall()
        {{
            ResKit.UnregisterLoader(BackendKey);
        }}
    }}
}}
"""
    else:
        filename = f"{args.name}HotUpdatePipeline.cs"
        content = f"""using System.Threading;
using Cysharp.Threading.Tasks;
using StellarFramework.Res;
using UnityEngine;

namespace {args.namespace}
{{
    /// <summary>
    /// 商业级内容热更 + 代码热更顺序编排模板：
    /// 1) 注册 YooAsset Loader 与 IResContentUpdateProvider
    /// 2) 执行内容更新（确保 Manifest / DLL / AOT metadata 来自同一版本）
    /// 3) 创建 ResScope 并交给 IResCodeUpdateProvider (HybridCLR) 加载热更程序集
    /// </summary>
    public static class {args.name}HotUpdatePipeline
    {{
        public static async UniTask<bool> RunAsync(string customBackendKey, CancellationToken ct)
        {{
            if (!ResKit.TryGetContentUpdateProvider(out IResContentUpdateProvider contentProvider))
            {{
                Debug.LogWarning("[HotUpdate] 未注册 IResContentUpdateProvider，跳过远端内容热更。");
            }}
            else
            {{
                var contentResult = await contentProvider.UpdateAsync(default, ct);
                if (!contentResult.Success)
                {{
                    Debug.LogError($"[HotUpdate] 内容更新失败: {{contentResult.ErrorMessage}}");
                    return false;
                }}
            }}

            if (!ResKit.TryGetCodeUpdateProvider(out IResCodeUpdateProvider codeProvider))
            {{
                Debug.LogWarning("[HotUpdate] 未注册 IResCodeUpdateProvider，跳过代码热更。");
                return true;
            }}

            using (ResScope codeScope = ResKit.CreateCustomScope(customBackendKey, nameof({args.name}HotUpdatePipeline)))
            {{
                var codeResult = await codeProvider.LoadAndEnterAsync(codeScope, ct);
                if (!codeResult.Success)
                {{
                    Debug.LogError($"[HotUpdate] 代码热更失败: {{codeResult.ErrorMessage}}");
                    return false;
                }}
            }}

            return true;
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

    p_inspect = sub.add_parser("inspect")
    p_inspect.add_argument("--project-root", default=".")

    p_lookup = sub.add_parser("lookup-key")
    p_lookup.add_argument("--project-root", default=".")
    p_lookup.add_argument("--query", default="")
    p_lookup.add_argument("--limit", type=int, default=30)

    p_audit = sub.add_parser("audit")
    p_audit.add_argument("--project-root", default=".")

    p_scaf = sub.add_parser("scaffold")
    p_scaf.add_argument("--project-root", default=".")
    p_scaf.add_argument("--kind", required=True, choices=("scope", "custom-loader", "hotupdate"))
    p_scaf.add_argument("--name", required=True)
    p_scaf.add_argument("--namespace", required=True)
    p_scaf.add_argument("--out", required=True)
    p_scaf.add_argument("--overwrite", action="store_true")

    args = parser.parse_args()
    root = Path(args.project_root).resolve()
    if args.command == "inspect":
        return cmd_inspect(root)
    if args.command == "lookup-key":
        return cmd_lookup_key(root, args.query, args.limit)
    if args.command == "audit":
        return cmd_audit(root)
    if args.command == "scaffold":
        return cmd_scaffold(args)
    return 1


if __name__ == "__main__":
    raise SystemExit(main())
