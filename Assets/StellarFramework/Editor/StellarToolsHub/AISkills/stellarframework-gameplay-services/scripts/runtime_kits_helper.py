#!/usr/bin/env python3
"""StellarFramework 2.0 Runtime Kits helper & auditor:
AudioKit, PoolKit, FSMKit, TimeKit, ActionKit, EventKit, BindableKit, SingletonKit.

Python 3 stdlib only. Detects installed kits, audits common lifecycle bugs
(un-unregistered GlobalTypeEvent, missing FSM.Clear(), raw AudioSource bypasses,
removed v1 ActionEngine/GlobalEnumEvent), and scaffolds 2.0 gameplay patterns.
"""

from __future__ import annotations

import argparse
import json
import re
from pathlib import Path
from typing import Dict, List


IDENTIFIER_RE = re.compile(r"^[A-Za-z_][A-Za-z0-9_]*$")
NAMESPACE_RE = re.compile(r"^[A-Za-z_][A-Za-z0-9_]*(\.[A-Za-z_][A-Za-z0-9_]*)*$")
RUNTIME_KIT_TOKENS = (
    "AudioKit", "PoolKit", "FSMKit", "TimeKit",
    "ActionKit", "EventKit", "BindableKit", "SingletonKit",
)


def should_skip(rel_posix: str) -> bool:
    return rel_posix.startswith((
        "Assets/StellarFramework/",
        "Assets/StellarFrameworkVerification/",
        "Assets/StellarFrameworkBootstrap/",
        "Assets/Editor/StellarFramework/",
        "Assets/Plugins/",
    ))


def _scan_active_runtime_asmdefs(root: Path) -> List[str]:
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
                if any(tok in name for tok in RUNTIME_KIT_TOKENS):
                    names.append(name)
            except (OSError, json.JSONDecodeError):
                pass
    return sorted(set(names))


def cmd_inspect(root: Path) -> int:
    asmdefs = _scan_active_runtime_asmdefs(root)
    print(json.dumps({
        "projectRoot": str(root),
        "installedRuntimeKitAssemblies": asmdefs,
        "singletonRegisterExists": (root / "Assets/Generated/StellarFramework/SingletonRegister/SingletonRegister.cs").is_file(),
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
            text = cs.read_text(encoding="utf-8-sig", errors="replace")

            if "GlobalTypeEvent.Register<" in text and "UnRegister(" not in text and "UnRegisterWhenGameObjectDestroyed" not in text:
                findings.append({
                    "rule": "EVENTKIT_MISSING_UNREGISTER",
                    "severity": "error",
                    "file": rel,
                    "line": 1,
                    "message": "GlobalTypeEvent.Register<T>() called without matching UnRegister() or lifecycle cleanup.",
                })

            if "new FSM<" in text and ".Clear(" not in text:
                findings.append({
                    "rule": "FSMKIT_MISSING_CLEAR",
                    "severity": "warning",
                    "file": rel,
                    "line": 1,
                    "message": "FSM<T> created without Clear() in OnDestroy/Deinit; clear FSMs on owner teardown.",
                })

            for idx, raw in enumerate(text.splitlines(), start=1):
                stripped = raw.strip()
                if stripped.startswith("//") or stripped.startswith("*"):
                    continue
                if "AudioSource.PlayClipAtPoint(" in stripped:
                    findings.append({
                        "rule": "AUDIOKIT_DIRECT_PLAY_BYPASS",
                        "severity": "warning",
                        "file": rel,
                        "line": idx,
                        "message": "Prefer AudioKit (AudioHandle, cooldown, concurrency caps, mixer routing) over AudioSource.PlayClipAtPoint.",
                    })
                if "GlobalEnumEvent" in stripped or "ActionEngine" in stripped:
                    findings.append({
                        "rule": "RUNTIME_KIT_REMOVED_V1_API",
                        "severity": "error",
                        "file": rel,
                        "line": idx,
                        "message": "GlobalEnumEvent and ActionEngine were removed in 2.0. Use GlobalTypeEvent and UniActionChain.",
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

    if args.kind == "fsm":
        filename = f"{args.name}FsmController.cs"
        content = f"""using StellarFramework.FSM;
using UnityEngine;

namespace {args.namespace}
{{
    public sealed class {args.name}FsmController : MonoBehaviour
    {{
        private FSM<{args.name}FsmController> _fsm;

        private void Awake()
        {{
            _fsm = new FSM<{args.name}FsmController>(this);
            _fsm.AddState<IdleState>();
            _fsm.AddState<ActiveState>();
            _fsm.ChangeState<IdleState>();
        }}

        private void Update() => _fsm?.OnUpdate();

        private void OnDestroy()
        {{
            _fsm?.Clear();
            _fsm = null;
        }}

        private sealed class IdleState : FSMState<{args.name}FsmController>
        {{
            public override void OnEnter() {{ }}
        }}

        private sealed class ActiveState : FSMState<{args.name}FsmController>
        {{
            public override void OnEnter() {{ }}
        }}
    }}
}}
"""
    else:
        filename = f"{args.name}PoolSpawner.cs"
        content = f"""using StellarFramework.Pool;
using UnityEngine;

namespace {args.namespace}
{{
    public sealed class {args.name}PoolSpawner : MonoBehaviour
    {{
        [SerializeField] private GameObject prefab;
        [SerializeField] private int prewarmCount = 16;

        private void Start()
        {{
            if (prefab != null)
            {{
                PoolKit.PrewarmPrefab(prefab, prewarmCount);
            }}
        }}

        public GameObject SpawnOne(Vector3 position, Quaternion rotation)
        {{
            return prefab != null ? PoolKit.Spawn(prefab, position, rotation) : null;
        }}

        public void DespawnOne(GameObject instance)
        {{
            if (instance != null) PoolKit.Despawn(instance);
        }}

        private void OnDestroy()
        {{
            if (prefab != null) PoolKit.ClearPrefabPool(prefab);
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
    p_scaf.add_argument("--kind", required=True, choices=("fsm", "pool-spawner"))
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
