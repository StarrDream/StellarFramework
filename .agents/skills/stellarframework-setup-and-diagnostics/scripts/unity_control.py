#!/usr/bin/env python3
"""Zero-dependency Unity Editor controller via UnitySkills REST API.

Helps AI agents reliably check /health, refresh & wait for domain reload, read
console errors, invoke Unity menu items (like StellarFramework/Tools Hub), and
run EditMode/PlayMode tests without brittle shell quoting.
"""

from __future__ import annotations

import argparse
import json
import sys
import time
import urllib.error
import urllib.request
from typing import Any, Optional


def http_json(url: str, payload: Optional[dict] = None, timeout: float = 30.0) -> Any:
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


def wait_ready(base: str, min_reloads: Optional[int] = None, timeout_sec: int = 60) -> dict:
    deadline = time.time() + timeout_sec
    last_health: dict = {}
    while time.time() < deadline:
        try:
            health = http_json(f"{base}/health", timeout=5.0)
            last_health = health
            comp = health.get("compilation") or {}
            reloads = (health.get("domainReload") or {}).get("count", 0)
            idle = (
                health.get("live")
                and not comp.get("isCompiling")
                and not comp.get("isUpdating")
                and not comp.get("domainReloadPending")
            )
            if idle and (min_reloads is None or reloads >= min_reloads):
                return health
        except (urllib.error.URLError, TimeoutError, OSError, json.JSONDecodeError):
            pass
        time.sleep(2.0)
    return last_health


def cmd_health(base: str) -> int:
    health = http_json(f"{base}/health", timeout=10.0)
    summary = {
        "projectName": health.get("projectName"),
        "unityVersion": health.get("unityVersion"),
        "instanceId": health.get("instanceId"),
        "port": health.get("port"),
        "live": health.get("live"),
        "compilation": health.get("compilation"),
        "domainReloadCount": (health.get("domainReload") or {}).get("count"),
    }
    print(json.dumps(summary, ensure_ascii=False, indent=2))
    return 0


def cmd_refresh(base: str, wait_sec: int) -> int:
    before = (http_json(f"{base}/health", timeout=5.0).get("domainReload") or {}).get("count", 0)
    resp = http_json(f"{base}/skill/asset_refresh", payload={}, timeout=30.0)
    triggered = bool((resp.get("result") or {}).get("compileTriggered"))
    time.sleep(3.0 if triggered else 1.0)
    health = wait_ready(base, min_reloads=(before + 1) if triggered else None, timeout_sec=wait_sec)
    print(json.dumps({
        "compileTriggered": triggered,
        "domainReloadCount": (health.get("domainReload") or {}).get("count"),
        "live": health.get("live"),
    }, ensure_ascii=False, indent=2))
    return 0


def cmd_console(base: str, log_filter: str, limit: int) -> int:
    body = {"limit": limit}
    if log_filter and log_filter.lower() != "all":
        body["filter"] = log_filter
    resp = http_json(f"{base}/skill/console_get_logs", payload=body, timeout=15.0)
    result = resp.get("result") or {}
    logs = [{"type": item.get("type"), "message": item.get("message")} for item in (result.get("logs") or [])]
    print(json.dumps({"count": result.get("count", len(logs)), "logs": logs}, ensure_ascii=False, indent=2))
    return 0


def cmd_menu(base: str, menu_path: str) -> int:
    resp = http_json(f"{base}/skill/editor_execute_menu", payload={"menuPath": menu_path}, timeout=30.0)
    print(json.dumps(resp, ensure_ascii=False, indent=2))
    return 0


def cmd_test(base: str, mode: str, test_filter: Optional[str]) -> int:
    wait_ready(base, timeout_sec=30)
    payload: dict = {"testMode": mode, "refreshAssets": False}
    if test_filter:
        payload["filter"] = test_filter

    # Prefer stellar_test_run_safe when available, fallback to test_run in consumer projects.
    endpoint = f"{base}/skill/stellar_test_run_safe"
    try:
        resp = http_json(endpoint, payload=payload, timeout=30.0)
        if (resp.get("result") or {}).get("retryRequired"):
            time.sleep(3.0)
            resp = http_json(endpoint, payload=payload, timeout=30.0)
    except urllib.error.HTTPError:
        resp = http_json(f"{base}/skill/test_run", payload=payload, timeout=30.0)

    job_id = (resp.get("result") or {}).get("jobId")
    if not job_id:
        print(json.dumps(resp, ensure_ascii=False, indent=2))
        return 1

    deadline = time.time() + 180
    while time.time() < deadline:
        try:
            job = http_json(f"{base}/jobs/{job_id}?wait=15", timeout=25.0)
            if job.get("terminal") or job.get("status") in ("completed", "failed"):
                break
        except (urllib.error.URLError, TimeoutError, OSError):
            time.sleep(3.0)

    detail = http_json(f"{base}/skill/test_get_result", payload={"jobId": job_id}, timeout=20.0)
    result = detail.get("result") or {}
    print(json.dumps({
        "jobId": job_id,
        "totalTests": result.get("totalTests"),
        "passedTests": result.get("passedTests"),
        "failedTests": result.get("failedTests"),
        "failedTestDetails": result.get("failedTestDetails"),
    }, ensure_ascii=False, indent=2))
    return 0 if (result.get("failedTests") or 0) == 0 else 1


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--port", type=int, default=8090, help="UnitySkills HTTP port (default: 8090)")
    sub = parser.add_subparsers(dest="command", required=True)

    sub.add_parser("health")

    p_refresh = sub.add_parser("refresh")
    p_refresh.add_argument("--wait", type=int, default=60)

    p_console = sub.add_parser("console")
    p_console.add_argument("--filter", default="Error")
    p_console.add_argument("--limit", type=int, default=20)

    p_menu = sub.add_parser("menu")
    p_menu.add_argument("--path", required=True)

    p_test = sub.add_parser("test")
    p_test.add_argument("--mode", choices=("EditMode", "PlayMode"), default="EditMode")
    p_test.add_argument("--filter", default=None)

    args = parser.parse_args()
    base = f"http://localhost:{args.port}"

    if args.command == "health":
        return cmd_health(base)
    if args.command == "refresh":
        return cmd_refresh(base, args.wait)
    if args.command == "console":
        return cmd_console(base, args.filter, args.limit)
    if args.command == "menu":
        return cmd_menu(base, args.path)
    if args.command == "test":
        return cmd_test(base, args.mode, args.filter)
    return 1


if __name__ == "__main__":
    raise SystemExit(main())
