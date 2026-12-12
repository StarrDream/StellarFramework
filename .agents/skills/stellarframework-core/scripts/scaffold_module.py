#!/usr/bin/env python3
"""Deterministic StellarFramework 2.0 module & UI scaffolder.

Generates MSV modules, StellarUIPanel, UISubViewBase, ConfigTable rows, or
StellarBootstrapBase entry scripts strictly following 2.0 read-only contracts.
"""

from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path
from typing import Dict


IDENTIFIER_RE = re.compile(r"^[A-Za-z_][A-Za-z0-9_]*$")
NAMESPACE_RE = re.compile(r"^[A-Za-z_][A-Za-z0-9_]*(\.[A-Za-z_][A-Za-z0-9_]*)*$")


def validate_out_dir(project_root: Path, out_rel: str) -> Path:
    normalized = out_rel.replace("\\", "/").strip("/")
    if not normalized or (normalized != "Assets" and not normalized.startswith("Assets/")):
        raise ValueError("--out must be a relative path under Assets/ (e.g. Assets/_Project/Scripts/Inventory)")
    parts = normalized.split("/")
    if any(part in ("", ".", "..") for part in parts):
        raise ValueError("--out must not contain empty segments, '.', or '..'")
    target = (project_root / normalized).resolve()
    assets_root = (project_root / "Assets").resolve()
    if target != assets_root and assets_root not in target.parents:
        raise ValueError("--out resolved outside Assets/")
    return target


def build_msv_files(name: str, ns: str) -> Dict[str, str]:
    model_file = f"""using StellarFramework;
using StellarFramework.Bindable;

namespace {ns}
{{
    /// <summary>
    /// {name} 只读状态契约：View / UI 仅允许通过此接口读取数据。
    /// </summary>
    public interface IReadOnly{name}Model : IReadOnlyModel
    {{
        IReadOnlyBindableProperty<int> Count {{ get; }}
    }}

    /// <summary>
    /// {name} 可写状态模型：仅允许由 Service 修改。
    /// </summary>
    public sealed class {name}Model : AbstractModel, IReadOnly{name}Model
    {{
        private readonly BindableProperty<int> _count = new BindableProperty<int>(0);
        public IReadOnlyBindableProperty<int> Count => _count;

        public void SetCount(int value)
        {{
            _count.Value = value < 0 ? 0 : value;
        }}
    }}
}}
"""
    service_file = f"""using StellarFramework;

namespace {ns}
{{
    /// <summary>
    /// {name} 业务服务：承载所有写操作与规则校验。
    /// </summary>
    public sealed class {name}Service : AbstractService
    {{
        private {name}Model _model;

        public override void Init()
        {{
            _model = GetModel<{name}Model>();
        }}

        public void AddCount(int delta)
        {{
            if (delta <= 0)
            {{
                return;
            }}

            _model.SetCount(_model.Count.Value + delta);
        }}
    }}
}}
"""
    return {
        f"{name}Model.cs": model_file,
        f"{name}Service.cs": service_file,
    }


def build_panel_files(name: str, ns: str, app_name: str) -> Dict[str, str]:
    panel_file = f"""using StellarFramework;
using StellarFramework.Event;
using StellarFramework.UI;
using UnityEngine;

namespace {ns}
{{
    /// <summary>
    /// {name}Panel 打开参数载体。
    /// </summary>
    public sealed class {name}PanelData : UIPanelDataBase
    {{
    }}

    /// <summary>
    /// {name} 面板：继承 StellarUIPanel 自动获得 MSV 只读绑定与防泄漏清理能力。
    /// </summary>
    public sealed class {name}Panel : StellarUIPanel
    {{
        public override IReadOnlyArchitecture Architecture => {app_name}.Interface;

        public override void OnOpen(UIPanelDataBase data)
        {{
            base.OnOpen(data);
            if (TryGetPanelData<{name}PanelData>(data, out {name}PanelData typedData))
            {{
                // 按需处理打开参数
            }}
        }}

        public override void OnBind()
        {{
            // 示例：绑定只读模型并注册自动注销
            // var model = this.GetReadOnlyModel<IReadOnly{name}Model>();
            // RegisterCleanup(model.Count.RegisterWithInitValue(OnCountChanged).UnRegister);
        }}

        public override void OnUnbind()
        {{
        }}
    }}
}}
"""
    return {f"{name}Panel.cs": panel_file}


def build_subview_files(name: str, ns: str) -> Dict[str, str]:
    content = f"""using StellarFramework.UI;

namespace {ns}
{{
    /// <summary>
    /// {name} 托管子视图：通过宿主面板的 RegisterSubView / ShowSubView 统一管理生命周期。
    /// </summary>
    public sealed class {name}SubView : UISubViewBase
    {{
        protected override void OnShow()
        {{
        }}

        protected override void OnHide()
        {{
        }}

        protected override void OnDispose()
        {{
        }}
    }}
}}
"""
    return {f"{name}SubView.cs": content}


def build_config_files(name: str, ns: str) -> Dict[str, str]:
    content = f"""using System;
using System.Collections.Generic;
using StellarFramework;

namespace {ns}
{{
    [Serializable]
    public sealed class {name}Row
    {{
        public int Id;
        public string Name;
    }}

    /// <summary>
    /// {name} 强类型配置表（支持 O(1) 主键查询与原子热重载）。
    /// </summary>
    public sealed class {name}ConfigTable : ConfigTable<int, {name}Row>
    {{
        public {name}ConfigTable(IEnumerable<{name}Row> rows)
            : base("{name}Table", rows, row => row.Id)
        {{
        }}
    }}
}}
"""
    return {f"{name}ConfigTable.cs": content}


def build_bootstrap_files(name: str, ns: str, app_name: str) -> Dict[str, str]:
    content = f"""using System;
using System.Collections;
using StellarFramework;
using UnityEngine;

namespace {ns}
{{
    /// <summary>
    /// {name} 5 阶段标准启动入口（基于 StellarBootstrapBase）。
    /// </summary>
    public sealed class {name}Bootstrap : StellarBootstrapBase
    {{
        protected override void OnConfigureLogging()
        {{
        }}

        protected override void OnConfigureServices()
        {{
        }}

        protected override IEnumerator OnInitializeResources()
        {{
            yield break;
        }}

        protected override IDisposable OnCreateAndInitArchitecture()
        {{
            {app_name} app = {app_name}.Interface;
            app.Init();
            return app;
        }}

        protected override IEnumerator OnGameReady()
        {{
            yield break;
        }}

        protected override void OnBootstrapFailed(string stageName, Exception exception)
        {{
            Debug.LogError($"[{name}Bootstrap] 启动失败于阶段 {{stageName}}: {{exception}}");
        }}
    }}
}}
"""
    return {f"{name}Bootstrap.cs": content}


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--project-root", default=".", help="Unity project root")
    parser.add_argument("--kind", required=True, choices=("msv", "panel", "subview", "config", "bootstrap"))
    parser.add_argument("--name", required=True, help="PascalCase module name (e.g. Inventory)")
    parser.add_argument("--namespace", required=True, help="C# namespace (e.g. MyGame.Inventory)")
    parser.add_argument("--out", required=True, help="Target directory under Assets/")
    parser.add_argument("--app", default="GameApp", help="Architecture<T> class name for panel/bootstrap")
    parser.add_argument("--overwrite", action="store_true", help="Overwrite existing files")
    args = parser.parse_args()

    if not IDENTIFIER_RE.match(args.name):
        raise SystemExit(f"Invalid --name identifier: {args.name}")
    if not NAMESPACE_RE.match(args.namespace):
        raise SystemExit(f"Invalid --namespace: {args.namespace}")
    if not IDENTIFIER_RE.match(args.app):
        raise SystemExit(f"Invalid --app identifier: {args.app}")

    project_root = Path(args.project_root).resolve()
    out_dir = validate_out_dir(project_root, args.out)
    out_dir.mkdir(parents=True, exist_ok=True)

    if args.kind == "msv":
        files = build_msv_files(args.name, args.namespace)
    elif args.kind == "panel":
        files = build_panel_files(args.name, args.namespace, args.app)
    elif args.kind == "subview":
        files = build_subview_files(args.name, args.namespace)
    elif args.kind == "config":
        files = build_config_files(args.name, args.namespace)
    else:
        files = build_bootstrap_files(args.name, args.namespace, args.app)

    created = []
    skipped = []
    for filename, content in files.items():
        target = out_dir / filename
        rel = target.relative_to(project_root).as_posix()
        if target.exists() and not args.overwrite:
            skipped.append(rel)
            continue
        target.write_text(content.replace("\r\n", "\n"), encoding="utf-8", newline="\n")
        created.append(rel)

    result = {"created": created, "skipped": skipped}
    if args.kind == "msv":
        result["registerSnippet"] = (
            f"RegisterModel(new {args.name}Model());\nRegisterService(new {args.name}Service());"
        )
    print(json.dumps(result, ensure_ascii=False, indent=2))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
