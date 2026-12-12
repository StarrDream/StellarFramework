#!/usr/bin/env python3
"""StellarFramework 2.0 HttpKit helper & security auditor (Python 3 stdlib only).

Covers HttpKit 2.0: BaseUrl, DefaultHeaders, IHttpInterceptor, HttpRetryPolicy,
SendBytesAsync, DownloadFileAsync, HttpImageDownload, and account/token safety
(SetAuthContext, TryRefreshAuthToken, Logout, IsValidAuthToken).
"""

from __future__ import annotations

import argparse
import json
import re
from pathlib import Path
from typing import Dict, List


IDENTIFIER_RE = re.compile(r"^[A-Za-z_][A-Za-z0-9_]*$")
NAMESPACE_RE = re.compile(r"^[A-Za-z_][A-Za-z0-9_]*(\.[A-Za-z_][A-Za-z0-9_]*)*$")
CLEARTEXT_HTTP_RE = re.compile(r'"http://(?!localhost\b|127\.0\.0\.1\b|\[::1\])[^"]+"', re.IGNORECASE)


def should_skip(rel_posix: str) -> bool:
    return rel_posix.startswith((
        "Assets/StellarFramework/",
        "Assets/StellarFrameworkVerification/",
        "Assets/StellarFrameworkBootstrap/",
        "Assets/Editor/StellarFramework/",
        "Assets/Plugins/",
    ))


def _scan_active_asmdefs(root: Path) -> List[str]:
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
                if "HttpKit" in name:
                    names.append(name)
            except (OSError, json.JSONDecodeError):
                pass
    return sorted(set(names))


def cmd_inspect(root: Path) -> int:
    asmdefs = _scan_active_asmdefs(root)
    print(json.dumps({
        "projectRoot": str(root),
        "installedHttpKitAssemblies": asmdefs,
        "hasHttpKitCore": "StellarFramework.HttpKit" in asmdefs,
        "hasHttpKitUGUI": "StellarFramework.HttpKit.UGUI" in asmdefs,
    }, ensure_ascii=False, indent=2))
    return 0


def cmd_audit(root: Path) -> int:
    findings: List[Dict[str, object]] = []
    assets = root / "Assets"
    scanned = 0
    uses_set_auth_token = False
    uses_set_auth_context = False
    uses_logout = False

    if assets.is_dir():
        for cs in sorted(assets.rglob("*.cs")):
            rel = cs.relative_to(root).as_posix()
            if should_skip(rel) or "/Editor/" in rel or "/Tests/" in rel:
                continue
            scanned += 1
            text = cs.read_text(encoding="utf-8-sig", errors="replace")
            if "SetAuthToken(" in text:
                uses_set_auth_token = True
            if "SetAuthContext(" in text:
                uses_set_auth_context = True
            if "HttpKit.Logout(" in text or ".Logout(" in text:
                uses_logout = True

            is_interceptor = "IHttpInterceptor" in text
            for idx, raw in enumerate(text.splitlines(), start=1):
                stripped = raw.strip()
                if stripped.startswith("//") or stripped.startswith("*"):
                    continue

                if is_interceptor and "SetAuthToken(" in stripped and "TryRefreshAuthToken(" not in stripped:
                    findings.append({
                        "rule": "HTTPKIT_UNSAFE_TOKEN_REFRESH",
                        "severity": "error",
                        "file": rel,
                        "line": idx,
                        "message": "Inside IHttpInterceptor, use HttpKit.TryRefreshAuthToken(context.RequestScope, newToken) instead of blind SetAuthToken() to prevent Account A refresh overwriting Account B.",
                    })

                if CLEARTEXT_HTTP_RE.search(stripped):
                    findings.append({
                        "rule": "HTTPKIT_CLEARTEXT_HTTP_URL",
                        "severity": "warning",
                        "file": rel,
                        "line": idx,
                        "message": "Non-localhost cleartext http:// URL detected. Use https:// in production builds.",
                    })

                if "UnityWebRequest.Get(" in stripped or "UnityWebRequest.Post(" in stripped:
                    findings.append({
                        "rule": "HTTPKIT_RAW_UWR_BYPASS",
                        "severity": "warning",
                        "file": rel,
                        "line": idx,
                        "message": "Direct UnityWebRequest bypasses HttpKit interceptors, retry policy, and account session guards.",
                    })

    if uses_set_auth_token and not uses_set_auth_context:
        findings.append({
            "rule": "HTTPKIT_MISSING_AUTH_CONTEXT",
            "severity": "warning",
            "file": "<project>",
            "line": 0,
            "message": "Project calls SetAuthToken without SetAuthContext. Use HttpKit.SetAuthContext(\"account:\" + id, token) on login/switch to isolate sessions.",
        })
    if uses_set_auth_context and not uses_logout:
        findings.append({
            "rule": "HTTPKIT_MISSING_LOGOUT",
            "severity": "warning",
            "file": "<project>",
            "line": 0,
            "message": "Project sets auth context but never calls HttpKit.Logout(). Always call Logout() when signing out to cancel stale requests and bump session epoch.",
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

    filename = f"{args.name}AuthInterceptor.cs"
    content = f"""using System.Threading;
using Cysharp.Threading.Tasks;
using StellarFramework;

namespace {args.namespace}
{{
    /// <summary>
    /// 符合 HttpKit 2.0 账号会话隔离规范的 401 自动刷新拦截器。
    /// 始终使用 TryRefreshAuthToken(context.RequestScope, newToken) 防止多账号切换时串号。
    /// </summary>
    public sealed class {args.name}AuthInterceptor : IHttpInterceptor
    {{
        public UniTask OnBeforeSendAsync(HttpRequestContext context, CancellationToken ct)
        {{
            return UniTask.CompletedTask;
        }}

        public async UniTask<HttpResponse> OnAfterResponseAsync(
            HttpRequestContext context,
            HttpResponse response,
            CancellationToken ct)
        {{
            if (response.statusCode != 401 || context.HasRetriedAuth)
            {{
                return response;
            }}

            string refreshedToken = await RequestNewAccessTokenAsync(ct);
            if (!HttpKit.IsValidAuthToken(refreshedToken))
            {{
                return response;
            }}

            // CAS 保护：如果期间玩家已经切换账号或登出，则放弃覆盖并阻止重放旧账号请求。
            if (!HttpKit.TryRefreshAuthToken(context.RequestScope, refreshedToken))
            {{
                return response;
            }}

            return await context.ResendAsync(ct);
        }}

        private UniTask<string> RequestNewAccessTokenAsync(CancellationToken ct)
        {{
            // TODO: 调用实际刷新令牌接口并返回新 Token
            return UniTask.FromResult(string.Empty);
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
