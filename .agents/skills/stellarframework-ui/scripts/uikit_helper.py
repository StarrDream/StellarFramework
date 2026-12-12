#!/usr/bin/env python3
"""StellarFramework.Dev UIKit 2.0 helper, YAML UGUI layout auditor, and scaffolder.

Python 3 standard library only. Anchored to StellarFramework.Dev's real UIKit
architecture: UIKit, StellarUIPanel, UIPanelBase, UISubViewBase, UIAutoBind,
UIKitCodeGen (Panel.Designer.cs / Panel.cs), ResKitUILoadStrategy, UIKitSettings,
and UIAdaptationKit (SafeAreaRoot / FullScreenRoot).
"""

from __future__ import annotations

import argparse
import json
import re
import time
import urllib.error
import urllib.request
from pathlib import Path
from typing import Dict, List, Optional, Tuple


IDENTIFIER_RE = re.compile(r"^[A-Za-z_][A-Za-z0-9_]*$")
NAMESPACE_RE = re.compile(r"^[A-Za-z_][A-Za-z0-9_]*(\.[A-Za-z_][A-Za-z0-9_]*)*$")
PANEL_CLASS_RE = re.compile(r"\bclass\s+(\w+)\s*:[^{]*\b(StellarUIPanel|UIPanelBase)\b")
RAW_CANVAS_RE = re.compile(
    r"AddComponent\s*<\s*Canvas\s*>|new\s+GameObject\s*\(\s*\"[^\"]*Canvas",
    re.IGNORECASE,
)
DESIGNER_FIELD_RE = re.compile(r"\[SerializeField\]\s+private\s+\S+\s+(m_\w+);")


def should_skip_business_file(rel_posix: str) -> bool:
    skip_prefixes = (
        "Assets/StellarFramework/",
        "Assets/StellarFrameworkVerification/",
        "Assets/StellarFrameworkBootstrap/",
        "Assets/Editor/StellarFramework/",
        "Assets/Plugins/",
    )
    return rel_posix.startswith(skip_prefixes)


def find_assets_by_name(root: Path, filename: str, require_resources: bool = False) -> List[str]:
    assets = root / "Assets"
    if not assets.is_dir():
        return []
    found = []
    for path in assets.rglob(filename):
        rel = path.relative_to(root).as_posix()
        if require_resources and "/Resources/" not in rel:
            continue
        found.append(rel)
    return sorted(found)


# ---------------------------------------------------------------------------
# Lightweight Unity YAML Prefab Parser (RectTransform + GameObject + Layout)
# ---------------------------------------------------------------------------

def parse_unity_yaml_docs(text: str) -> List[Tuple[str, str, str]]:
    """Return list of (class_id, file_id, body_text) for Unity YAML documents."""
    docs: List[Tuple[str, str, str]] = []
    parts = re.split(r"^--- !u!(\d+) &(-?\d+).*$", text, flags=re.MULTILINE)
    # parts[0] is header; then triples (class_id, file_id, body)
    i = 1
    while i + 2 < len(parts):
        docs.append((parts[i], parts[i + 1], parts[i + 2]))
        i += 3
    return docs


def extract_vec2(body: str, key: str, default: Tuple[float, float]) -> Tuple[float, float]:
    m = re.search(rf"{re.escape(key)}:\s*\{{x:\s*([-0-9.eE]+),\s*y:\s*([-0-9.eE]+)\}}", body)
    if not m:
        return default
    return float(m.group(1)), float(m.group(2))


def extract_float(body: str, key: str, default: float = 0.0) -> float:
    m = re.search(rf"{re.escape(key)}:\s*([-0-9.eE]+)", body)
    return float(m.group(1)) if m else default


def extract_str(body: str, key: str, default: str = "") -> str:
    m = re.search(rf"^\s*{re.escape(key)}:\s*(.*)$", body, flags=re.MULTILINE)
    return m.group(1).strip() if m else default


def inspect_prefab_yaml(prefab_path: Path, ref_w: float = 1920.0, ref_h: float = 1080.0) -> dict:
    """Analyze a UIKit Panel .prefab for structure, anchors, and sibling overlap."""
    text = prefab_path.read_text(encoding="utf-8-sig", errors="replace")
    docs = parse_unity_yaml_docs(text)

    go_names: Dict[str, str] = {}
    rt_info: Dict[str, dict] = {}
    go_to_rt: Dict[str, str] = {}
    has_canvas_group = False
    layout_issues: List[dict] = []

    for class_id, file_id, body in docs:
        if class_id == "1":  # GameObject
            go_names[file_id] = extract_str(body, "m_Name", f"GO_{file_id}")
        elif class_id == "225":  # CanvasGroup
            has_canvas_group = True
        elif class_id == "224":  # RectTransform
            go_m = re.search(r"m_GameObject:\s*\{fileID:\s*(-?\d+)\}", body)
            father_m = re.search(r"m_Father:\s*\{fileID:\s*(-?\d+)\}", body)
            go_id = go_m.group(1) if go_m else ""
            father_id = father_m.group(1) if father_m else "0"
            anchor_min = extract_vec2(body, "m_AnchorMin", (0.5, 0.5))
            anchor_max = extract_vec2(body, "m_AnchorMax", (0.5, 0.5))
            anchored_pos = extract_vec2(body, "m_AnchoredPosition", (0.0, 0.0))
            size_delta = extract_vec2(body, "m_SizeDelta", (100.0, 100.0))
            pivot = extract_vec2(body, "m_Pivot", (0.5, 0.5))
            rt_info[file_id] = {
                "fileId": file_id,
                "goId": go_id,
                "fatherId": father_id,
                "anchorMin": anchor_min,
                "anchorMax": anchor_max,
                "anchoredPos": anchored_pos,
                "sizeDelta": size_delta,
                "pivot": pivot,
            }
            if go_id:
                go_to_rt[go_id] = file_id

    # Compute top-level child rects relative to reference resolution (1920x1080 and 1280x720)
    root_rts = [rt for rt in rt_info.values() if rt["fatherId"] == "0"]
    has_root_child = any(
        go_names.get(rt["goId"], "").lower() == "root"
        for rt in rt_info.values()
        if rt["fatherId"] != "0"
    )

    if root_rts:
        root_id = root_rts[0]["fileId"]
        # Inspect direct children of root (or of 'root' child if present)
        container_id = root_id
        for rt in rt_info.values():
            if rt["fatherId"] == root_id and go_names.get(rt["goId"], "").lower() == "root":
                container_id = rt["fileId"]
                break

        children = [rt for rt in rt_info.values() if rt["fatherId"] == container_id]
        for width, height in ((ref_w, ref_h), (1280.0, 720.0)):
            boxes: List[Tuple[str, float, float, float, float]] = []
            for rt in children:
                name = go_names.get(rt["goId"], rt["fileId"])
                amin_x, amin_y = rt["anchorMin"]
                amax_x, amax_y = rt["anchorMax"]
                px, py = rt["anchoredPos"]
                sx, sy = rt["sizeDelta"]
                piv_x, piv_y = rt["pivot"]

                is_full_stretch = (
                    abs(amin_x) < 0.01 and abs(amin_y) < 0.01
                    and abs(amax_x - 1.0) < 0.01 and abs(amax_y - 1.0) < 0.01
                )
                if is_full_stretch:
                    continue

                w = (amax_x - amin_x) * width + sx
                h = (amax_y - amin_y) * height + sy
                anchor_cx = (amin_x + amax_x) * 0.5 * width
                anchor_cy = (amin_y + amax_y) * 0.5 * height
                min_x = anchor_cx + px - piv_x * w
                min_y = anchor_cy + py - piv_y * h
                max_x = min_x + w
                max_y = min_y + h

                if min_x < -4.0 or max_x > width + 4.0 or min_y < -4.0 or max_y > height + 4.0:
                    layout_issues.append({
                        "rule": "UGUI_VIEWPORT_OVERFLOW",
                        "severity": "warning",
                        "resolution": f"{int(width)}x{int(height)}",
                        "node": name,
                        "message": f"Node '{name}' extends outside {int(width)}x{int(height)} bounds: [{min_x:.0f}..{max_x:.0f}, {min_y:.0f}..{max_y:.0f}].",
                    })

                boxes.append((name, min_x, min_y, max_x, max_y))

            for i in range(len(boxes)):
                n1, x1a, y1a, x1b, y1b = boxes[i]
                for j in range(i + 1, len(boxes)):
                    n2, x2a, y2a, x2b, y2b = boxes[j]
                    ox = min(x1b, x2b) - max(x1a, x2a)
                    oy = min(y1b, y2b) - max(y1a, y2a)
                    if ox > 6.0 and oy > 6.0:
                        layout_issues.append({
                            "rule": "UGUI_SIBLING_OVERLAP",
                            "severity": "error",
                            "resolution": f"{int(width)}x{int(height)}",
                            "nodes": [n1, n2],
                            "message": f"Sibling nodes '{n1}' and '{n2}' overlap by {ox:.0f}x{oy:.0f}px at {int(width)}x{int(height)}.",
                        })

    return {
        "hasCanvasGroup": has_canvas_group,
        "hasRootChild": has_root_child,
        "nodeCount": len(go_names),
        "layoutIssues": layout_issues,
    }


# ---------------------------------------------------------------------------
# Subcommands
# ---------------------------------------------------------------------------

def cmd_inspect(root: Path) -> int:
    ui_roots = find_assets_by_name(root, "UIRoot.prefab", require_resources=True)
    settings = find_assets_by_name(root, "UIKitSettings.asset")
    adaptation_profiles = [
        p.relative_to(root).as_posix()
        for p in (root / "Assets").rglob("*.asset")
        if "UIAdaptationProfile" in p.name or "AdaptationProfile" in p.name
    ] if (root / "Assets").is_dir() else []

    framework_roots = [root / "Assets/StellarFramework", root / "Packages/com.starrdream.stellarframework"]
    pkg_cache = root / "Library/PackageCache"
    if pkg_cache.is_dir():
        framework_roots.extend(sorted(p for p in pkg_cache.glob("com.starrdream.stellarframework*") if p.is_dir()))

    has_reskit_adapter = any(
        (fr / "Runtime/Kits/UIKit/Adapters/ResKit/ResKitUILoadStrategy.cs").is_file()
        for fr in framework_roots
    )
    has_codegen = any(
        (fr / "Editor/StellarToolsHub/Modules/UIKit/UIKitCodeGen.cs").is_file()
        for fr in framework_roots
    )

    panels: List[Dict[str, object]] = []
    assets = root / "Assets"
    if assets.is_dir():
        for cs in sorted(assets.rglob("*.cs")):
            rel = cs.relative_to(root).as_posix()
            if should_skip_business_file(rel) or rel.endswith(".Designer.cs"):
                continue
            text = cs.read_text(encoding="utf-8-sig", errors="replace")
            for match in PANEL_CLASS_RE.finditer(text):
                cls_name = match.group(1)
                base_cls = match.group(2)
                prefabs = find_assets_by_name(root, f"{cls_name}.prefab")
                designer_path = cs.with_name(f"{cls_name}.Designer.cs")
                designer_fields = (
                    DESIGNER_FIELD_RE.findall(designer_path.read_text(encoding="utf-8-sig", errors="replace"))
                    if designer_path.is_file() else []
                )
                panels.append({
                    "panelName": cls_name,
                    "baseClass": base_cls,
                    "scriptPath": rel,
                    "hasDesignerCs": designer_path.is_file(),
                    "designerFieldCount": len(designer_fields),
                    "prefabPaths": prefabs,
                    "prefabReady": len(prefabs) > 0,
                })

    report = {
        "projectRoot": str(root),
        "uiRootReady": len(ui_roots) > 0,
        "uiRootPaths": ui_roots,
        "uiKitSettingsPaths": settings,
        "resKitUILoadStrategyAvailable": has_reskit_adapter,
        "uiKitCodeGenAvailable": has_codegen,
        "adaptationProfilePaths": sorted(adaptation_profiles),
        "panelCount": len(panels),
        "panels": panels,
        "missingPrefabs": [p["panelName"] for p in panels if not p["prefabReady"]],
    }
    print(json.dumps(report, ensure_ascii=False, indent=2))
    return 0


def cmd_audit_layout(root: Path, include_framework: bool) -> int:
    findings: List[Dict[str, object]] = []
    assets = root / "Assets"
    scanned_cs = 0
    scanned_prefabs = 0

    if assets.is_dir():
        # 1. Scan business C# for raw Canvas creation bypassing UIKit
        for cs in sorted(assets.rglob("*.cs")):
            rel = cs.relative_to(root).as_posix()
            if (not include_framework and should_skip_business_file(rel)) or "/Editor/" in rel or "/Tests/" in rel:
                continue
            scanned_cs += 1
            lines = cs.read_text(encoding="utf-8-sig", errors="replace").splitlines()
            for idx, raw in enumerate(lines, start=1):
                stripped = raw.strip()
                if stripped.startswith("//") or stripped.startswith("*"):
                    continue
                if RAW_CANVAS_RE.search(stripped):
                    findings.append({
                        "rule": "UIKIT_RAW_CANVAS_BYPASS",
                        "severity": "error",
                        "file": rel,
                        "line": idx,
                        "message": "Avoid creating raw runtime Canvas in business code. Use UIKitCodeGen Prefab + StellarUIPanel + UIKit.OpenAsync.",
                    })

        # 2. Scan Panel prefabs for RectTransform overlap/overflow/CanvasGroup
        for prefab in sorted(assets.rglob("*.prefab")):
            rel = prefab.relative_to(root).as_posix()
            if not include_framework and should_skip_business_file(rel):
                continue
            name = prefab.stem
            if not (name.startswith("Panel_") or name.endswith("Panel")):
                continue
            scanned_prefabs += 1
            info = inspect_prefab_yaml(prefab)
            if not info["hasCanvasGroup"]:
                findings.append({
                    "rule": "UIKIT_MISSING_CANVAS_GROUP",
                    "severity": "error",
                    "file": rel,
                    "message": f"Panel prefab '{name}' is missing required CanvasGroup component.",
                })
            for issue in info["layoutIssues"]:
                issue_copy = dict(issue)
                issue_copy["file"] = rel
                findings.append(issue_copy)

    errors = sum(1 for f in findings if f["severity"] == "error")
    warnings = sum(1 for f in findings if f["severity"] == "warning")
    print(json.dumps({
        "status": "FAIL" if errors > 0 else ("WARN" if warnings > 0 else "PASS"),
        "scannedScripts": scanned_cs,
        "scannedPanelPrefabs": scanned_prefabs,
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


def cmd_scaffold_panel(args: argparse.Namespace) -> int:
    if not IDENTIFIER_RE.match(args.name):
        raise SystemExit(f"Invalid --name: {args.name}")
    if not NAMESPACE_RE.match(args.namespace):
        raise SystemExit(f"Invalid --namespace: {args.namespace}")
    if not IDENTIFIER_RE.match(args.app):
        raise SystemExit(f"Invalid --app: {args.app}")

    root = Path(args.project_root).resolve()
    out_dir = validate_assets_dir(root, args.out)
    out_dir.mkdir(parents=True, exist_ok=True)

    panel_class = args.name if (args.name.startswith("Panel_") or args.name.endswith("Panel")) else f"Panel_{args.name}"
    data_class = f"{panel_class}Data"
    multi_prop = "\n        public override bool IsMultiInstance => true;\n" if args.multi_instance else ""

    logic_source = f"""using StellarFramework;
using StellarFramework.Event;
using StellarFramework.UI;
using UnityEngine;

namespace {args.namespace}
{{
    public sealed class {data_class} : UIPanelDataBase
    {{
    }}

    /// <summary>
    /// 遵循 StellarFramework 2.0 UIKit + MSV + UIAutoBind 规范的业务面板。
    /// 配合 {panel_class}.Designer.cs 与 Prefab (Assets/Resources/UIPanel/{panel_class}.prefab) 使用。
    /// </summary>
    public partial class {panel_class} : StellarUIPanel
    {{{multi_prop}
        public override IReadOnlyArchitecture Architecture => {args.app}.Interface;

        public override void OnOpen(UIPanelDataBase data)
        {{
            base.OnOpen(data);
            if (TryGetPanelData<{data_class}>(data, out {data_class} typedData))
            {{
                // 处理强类型打开参数
            }}
        }}

        public override void OnBind()
        {{
            // 仅读取 IReadOnly*Model，并通过 RegisterCleanup 托管注销
            // var model = this.GetReadOnlyModel<IReadOnlyYourModel>();
            // RegisterCleanup(model.SomeProp.RegisterWithInitValue(OnChanged).UnRegister);
        }}

        public override void OnUnbind()
        {{
        }}
    }}
}}
"""
    designer_source = f"""// Auto-generated placeholder for UIKitCodeGen ({panel_class}.Designer.cs).
// 在 Unity 中对 {panel_class}.prefab 执行 [Assets/UIKit/生成 UI 绑定代码] 将自动覆盖填充 UIAutoBind 字段。
using UnityEngine;
using UnityEngine.UI;

namespace {args.namespace}
{{
    public partial class {panel_class}
    {{
    }}
}}
"""
    created = []
    skipped = []
    for filename, content in ((f"{panel_class}.cs", logic_source), (f"{panel_class}.Designer.cs", designer_source)):
        target = out_dir / filename
        rel = target.relative_to(root).as_posix()
        if target.exists() and not args.overwrite:
            skipped.append(rel)
        else:
            target.write_text(content.replace("\r\n", "\n"), encoding="utf-8", newline="\n")
            created.append(rel)

    print(json.dumps({
        "panelClass": panel_class,
        "recommendedLayer": args.layer,
        "recommendedCanvasRole": args.canvas_role,
        "recommendedLayoutRegion": args.region,
        "expectedPrefabPath": f"Assets/Resources/UIPanel/{panel_class}.prefab",
        "openSnippet": f"await UIKit.OpenAsync<{panel_class}>(new {data_class}());",
        "created": created,
        "skipped": skipped,
    }, ensure_ascii=False, indent=2))
    return 0


def cmd_guide() -> int:
    guide = {
        "workflow": [
            "1. Ensure UIRoot.prefab exists (ToolsHub -> UIKit 工具 -> 生成或覆盖 UIRoot).",
            "2. Create Prefab via UIKitCodeGen.CreateUIWorkspace or Panel Template with a 'root' child.",
            "3. Author layout visually in Prefab using non-overlapping anchored regions (Top/Bottom/Left/Right/Center) inside SafeAreaRoot for interactive HUDs.",
            "4. Attach UIAutoBind on dynamic controls (GameObject name == generated m_<Name> field) and run Generate & Bind.",
            "5. Inherit StellarUIPanel, read IReadOnlyModel in OnBind(), register every subscription with RegisterCleanup(), and open via UIKit.OpenAsync<T>().",
            "6. Run 'uikit_helper.py audit-layout' to verify 0 sibling overlaps and 0 viewport overflows at 1920x1080 and 1280x720.",
        ],
        "layers": ["Bottom", "Middle", "Top", "Popup", "System"],
        "canvasRoles": ["Dynamic", "Static"],
        "layoutRegions": ["FullScreen", "SafeArea"],
        "resKitIntegration": "UIKit.Instance.Configure(new ResKitUILoadStrategy(UIKitSettings.LoadOrCreateDefault())); await UIKit.Instance.InitAsync();",
    }
    print(json.dumps(guide, ensure_ascii=False, indent=2))
    return 0


def http_json(url: str, payload: Optional[dict] = None, timeout: float = 30.0):
    data = None
    headers = {}
    method = "GET"
    if payload is not None:
        data = json.dumps(payload).encode("utf-8")
        headers["Content-Type"] = "application/json"
        method = "POST"
    req = urllib.request.Request(url, data=data, headers=headers, method=method)
    with urllib.request.urlopen(req, timeout=timeout) as resp:
        return json.loads(resp.read().decode("utf-8"))


def cmd_setup_prefabs(port: int, menu_path: str) -> int:
    base = f"http://localhost:{port}"
    http_json(f"{base}/skill/asset_refresh", payload={})
    time.sleep(4.0)
    deadline = time.time() + 60
    while time.time() < deadline:
        try:
            h = http_json(f"{base}/health", timeout=5.0)
            comp = h.get("compilation") or {}
            if h.get("live") and not comp.get("isCompiling") and not comp.get("isUpdating"):
                break
        except (urllib.error.URLError, TimeoutError, OSError):
            pass
        time.sleep(2.0)

    res = http_json(f"{base}/skill/editor_execute_menu", payload={"menuPath": menu_path})
    print(json.dumps(res, ensure_ascii=False, indent=2))
    return 0


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    sub = parser.add_subparsers(dest="command", required=True)

    p_inspect = sub.add_parser("inspect")
    p_inspect.add_argument("--project-root", default=".")

    p_audit = sub.add_parser("audit-layout")
    p_audit.add_argument("--project-root", default=".")
    p_audit.add_argument("--include-framework", action="store_true")

    p_scaf = sub.add_parser("scaffold-panel")
    p_scaf.add_argument("--project-root", default=".")
    p_scaf.add_argument("--name", required=True)
    p_scaf.add_argument("--namespace", default="StellarFramework.UI")
    p_scaf.add_argument("--app", default="GameApp")
    p_scaf.add_argument("--out", required=True)
    p_scaf.add_argument("--layer", default="Middle", choices=("Bottom", "Middle", "Top", "Popup", "System"))
    p_scaf.add_argument("--canvas-role", default="Dynamic", choices=("Dynamic", "Static"))
    p_scaf.add_argument("--region", default="SafeArea", choices=("FullScreen", "SafeArea"))
    p_scaf.add_argument("--multi-instance", action="store_true")
    p_scaf.add_argument("--overwrite", action="store_true")

    sub.add_parser("guide")

    p_setup = sub.add_parser("setup-prefabs")
    p_setup.add_argument("--port", type=int, default=8090)
    p_setup.add_argument("--menu", required=True)

    args = parser.parse_args()
    if args.command == "inspect":
        return cmd_inspect(Path(args.project_root).resolve())
    if args.command == "audit-layout":
        return cmd_audit_layout(Path(args.project_root).resolve(), args.include_framework)
    if args.command == "scaffold-panel":
        return cmd_scaffold_panel(args)
    if args.command == "guide":
        return cmd_guide()
    if args.command == "setup-prefabs":
        return cmd_setup_prefabs(args.port, args.menu)
    return 1


if __name__ == "__main__":
    raise SystemExit(main())
