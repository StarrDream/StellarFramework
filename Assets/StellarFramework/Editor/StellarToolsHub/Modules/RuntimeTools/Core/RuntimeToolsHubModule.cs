using System.Collections.Generic;
using StellarFramework.RuntimeTools;
using UnityEditor;
using UnityEngine;

namespace StellarFramework.Editor.Modules
{
    /// <summary>
    /// RuntimeTools 的轻量 ToolsHub 入口。
    /// 只提供高频 authoring/diagnostics，不复制 Runtime 行为，也不让 Runtime 依赖 Editor。
    /// </summary>
    [StellarTool("Runtime Tools", "框架核心", 12,
        RequiredAssemblyNames = new[] { "StellarFramework.Runtime.Tools" })]
    public sealed class RuntimeToolsHubModule : ToolModule
    {
        private GameObject _target;
        private TransformSnapshot _snapshot;
        private bool _hasSnapshot;
        private int _snapshotTargetId;
        private string _boundsResult;
        private readonly List<Material> _materialScratch = new List<Material>(4);

        public override string Icon => "d_ToolHandleGlobal";
        public override string Description => L(
            "RuntimeTools 快速挂载与诊断：Transform 快照、Bounds 检查、常用独立组件快速添加。",
            "RuntimeTools quick attach & diagnostics: Transform snapshots, Bounds inspection, and quick component attachment.");

        public override void OnEnable()
        {
            if (Selection.activeGameObject != null)
            {
                _target = Selection.activeGameObject;
            }
        }

        public override void OnSelectionChange()
        {
            if (Selection.activeGameObject != null)
            {
                _target = Selection.activeGameObject;
            }
        }

        public override void OnGUI()
        {
            DrawTargetSection();
            DrawTransformSection();
            DrawComponentSection();
            DrawBoundsSection();
            DrawRuntimeDiagnosticsSection();
            DrawValidationSection();
        }

        private void DrawTargetSection()
        {
            Section(L("目标对象", "Target"));
            _target = (GameObject)EditorGUILayout.ObjectField(
                L("目标 GameObject", "GameObject"),
                _target,
                typeof(GameObject),
                true);

            if (_target == null)
            {
                EditorGUILayout.HelpBox(L("选择一个 Scene GameObject 后可使用 RuntimeTools 快捷操作。", "Select a Scene GameObject to use RuntimeTools quick actions."), MessageType.Info);
            }
        }

        private void DrawTransformSection()
        {
            Section(L("Transform 快照", "Transform Snapshot"));
            using (new EditorGUI.DisabledScope(_target == null))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(L("捕获当前 Transform", "Capture Current Transform")))
                    {
                        _snapshot = TransformSnapshot.Capture(_target.transform);
                        _hasSnapshot = true;
                        _snapshotTargetId = _target.GetInstanceID();
                    }

                    bool canRestore = _hasSnapshot &&
                                      _target != null &&
                                      _target.GetInstanceID() == _snapshotTargetId;
                    using (new EditorGUI.DisabledScope(!canRestore))
                    {
                        if (GUILayout.Button(L("恢复快照", "Restore Snapshot")))
                        {
                            Undo.RecordObject(_target.transform, "Restore RuntimeTools Transform Snapshot");
                            _snapshot.Restore(_target.transform);
                            EditorUtility.SetDirty(_target.transform);
                        }
                    }
                }

                if (GUILayout.Button(L("重置本地 Transform", "Reset Local Transform")))
                {
                    Undo.RecordObject(_target.transform, "Reset Local Transform");
                    _target.transform.ResetLocal();
                    EditorUtility.SetDirty(_target.transform);
                }
            }
        }

        private void DrawComponentSection()
        {
            Section(L("快速添加组件", "Quick Add Components"));
            if (_target == null)
            {
                return;
            }

            DrawAddButton<FollowTarget>("Follow Target");
            DrawAddButton<Rotator>("Rotator");
            DrawAddButton<UniversalBillboard>("Universal Billboard");
            DrawAddButton<GroundChecker>("Ground Checker");
            DrawAddButton<TriggerRelay>("Trigger Relay");
            DrawAddButton<CollisionRelay>("Collision Relay");
            DrawAddButton<TransformShake>("Transform Shake");
            DrawAddButton<FrameRateMonitor>("Frame Rate Monitor");

            Renderer renderer = _target.GetComponent<Renderer>();
            bool hasPropertyBlock = _target.GetComponent<RendererPropertyBlockController>() != null;
            using (new EditorGUI.DisabledScope(renderer == null || hasPropertyBlock))
            {
                string label = renderer == null
                    ? L("Property Block Controller  (需要 Renderer)", "Property Block Controller  (Requires Renderer)")
                    : hasPropertyBlock
                        ? "Property Block Controller  ✓"
                        : L("添加 Property Block Controller", "Add Property Block Controller");
                if (GUILayout.Button(label))
                {
                    Undo.AddComponent<RendererPropertyBlockController>(_target);
                }
            }
        }

        private void DrawBoundsSection()
        {
            Section(L("包围盒诊断", "Bounds Diagnostics"));
            using (new EditorGUI.DisabledScope(_target == null))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(L("渲染器包围盒", "Renderer Bounds")))
                    {
                        _boundsResult = BoundsUtility.TryCalculateRendererBounds(
                            _target.transform,
                            true,
                            out Bounds bounds)
                            ? FormatBounds(bounds)
                            : L("未找到 Renderer", "No Renderer found");
                    }

                    if (GUILayout.Button(L("碰撞体包围盒", "Collider Bounds")))
                    {
                        _boundsResult = BoundsUtility.TryCalculateColliderBounds(
                            _target.transform,
                            true,
                            out Bounds bounds)
                            ? FormatBounds(bounds)
                            : L("未找到 Collider", "No Collider found");
                    }
                }
            }

            EditorGUILayout.HelpBox(string.IsNullOrEmpty(_boundsResult) ? L("尚未计算", "Not calculated yet") : _boundsResult, MessageType.None);
        }

        private void DrawRuntimeDiagnosticsSection()
        {
            Section(L("运行时诊断", "Runtime Diagnostics"));
            if (_target == null)
            {
                EditorGUILayout.HelpBox(L("选择目标后可查看 RuntimeTools 运行时诊断。", "Select a target to view RuntimeTools runtime diagnostics."), MessageType.Info);
                return;
            }

            FrameRateMonitor monitor = _target.GetComponent<FrameRateMonitor>();
            if (monitor == null)
            {
                EditorGUILayout.HelpBox(L("目标没有 FrameRateMonitor。需要帧率数据时可在上方快速添加。", "Target has no FrameRateMonitor. Add one above to inspect FPS data."), MessageType.Info);
                return;
            }

            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox(L("进入 PlayMode 后显示 Current / Avg / Min / Max FPS。", "Enter Play Mode to display Current / Avg / Min / Max FPS."), MessageType.Info);
                return;
            }

            FrameRateSnapshot snapshot = monitor.Snapshot;
            EditorGUILayout.LabelField(L("当前 FPS", "Current FPS"), snapshot.CurrentFps.ToString("F1"));
            EditorGUILayout.LabelField(L("平均 FPS", "Average FPS"), snapshot.AverageFps.ToString("F1"));
            EditorGUILayout.LabelField(L("最小 / 最大", "Min / Max"), $"{snapshot.MinFps:F1} / {snapshot.MaxFps:F1}");
            EditorGUILayout.LabelField(L("采样数", "Samples"), snapshot.SampleCount.ToString());
        }

        private void DrawValidationSection()
        {
            Section(L("选中项校验", "Selection Validation"));
            if (_target == null)
            {
                EditorGUILayout.HelpBox(L("未选择目标。", "No target selected."), MessageType.Info);
                return;
            }

            int issueCount = 0;
            FollowTarget[] followers = _target.GetComponents<FollowTarget>();
            for (int i = 0; i < followers.Length; i++)
            {
                if (followers[i].Target == null)
                {
                    issueCount++;
                    EditorGUILayout.HelpBox(L("FollowTarget 尚未指定 Target。", "FollowTarget has no Target assigned."), MessageType.Warning);
                }
            }

            if (_target.GetComponent<TriggerRelay>() != null)
            {
                Collider collider = _target.GetComponent<Collider>();
                if (collider == null || !collider.isTrigger)
                {
                    issueCount++;
                    EditorGUILayout.HelpBox(
                        L("TriggerRelay 通常需要同物体存在 isTrigger=true 的 Collider。",
                            "TriggerRelay typically requires a Collider with isTrigger=true on the same GameObject."),
                        MessageType.Warning);
                }
            }

            if (_target.GetComponent<CollisionRelay>() != null && _target.GetComponent<Collider>() == null)
            {
                issueCount++;
                EditorGUILayout.HelpBox(L("CollisionRelay 当前物体没有 Collider。", "CollisionRelay has no Collider on this GameObject."), MessageType.Warning);
            }

            RendererPropertyBlockController propertyBlock = _target.GetComponent<RendererPropertyBlockController>();
            if (propertyBlock != null)
            {
                Renderer renderer = propertyBlock.TargetRenderer;
                if (renderer == null)
                {
                    issueCount++;
                    EditorGUILayout.HelpBox(L("RendererPropertyBlockController 没有可用 Renderer。", "RendererPropertyBlockController has no available Renderer."), MessageType.Warning);
                }
                else if (propertyBlock.MaterialIndex >= 0)
                {
                    _materialScratch.Clear();
                    renderer.GetSharedMaterials(_materialScratch);
                    if (propertyBlock.MaterialIndex >= _materialScratch.Count)
                    {
                        issueCount++;
                        EditorGUILayout.HelpBox(
                            L("PropertyBlock MaterialIndex={0} 超出 Renderer 材质槽数量 {1}。",
                                "PropertyBlock MaterialIndex={0} exceeds Renderer material slot count {1}.",
                                propertyBlock.MaterialIndex,
                                _materialScratch.Count),
                            MessageType.Warning);
                    }
                }
            }

            if (issueCount == 0)
            {
                EditorGUILayout.HelpBox(L("当前选择未发现 RuntimeTools 基础配置风险。", "No basic RuntimeTools configuration issues found on the current selection."), MessageType.Info);
            }
        }

        private void DrawAddButton<T>(string label) where T : Component
        {
            bool exists = _target.GetComponent<T>() != null;
            using (new EditorGUI.DisabledScope(exists))
            {
                if (GUILayout.Button(exists ? $"{label}  ✓" : L("添加 {0}", "Add {0}", label)))
                {
                    Undo.AddComponent<T>(_target);
                }
            }
        }

        private static string FormatBounds(Bounds bounds)
        {
            return L(
                "中心: {0:F3}\n尺寸: {1:F3}\n最小: {2:F3}\n最大: {3:F3}",
                "Center: {0:F3}\nSize: {1:F3}\nMin: {2:F3}\nMax: {3:F3}",
                bounds.center,
                bounds.size,
                bounds.min,
                bounds.max);
        }
    }
}
