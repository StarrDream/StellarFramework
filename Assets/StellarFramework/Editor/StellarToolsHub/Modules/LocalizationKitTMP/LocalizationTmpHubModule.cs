using System.Linq;
using StellarFramework.Localization.Editor;
using StellarFramework.Localization.TMP.Editor;
using StellarFramework.Localization.UnityUGUI;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace StellarFramework.Editor.Modules
{
    [StellarTool("Localization TMP", "框架核心", 8,
        RequiredAssemblyNames = new[]
        {
            "StellarFramework.LocalizationKit.TMP.Editor",
            "StellarFramework.LocalizationKit.TMPAdapter"
        })]
    public sealed class LocalizationTmpHubModule : ToolModule
    {
        private LocalizationWorkspaceAsset _workspace;
        private GameObject _prefab;
        private LocalizationTableAsset _sourceTable;
        private string _sourceLocale = "zh-CN";
        private LocalizationTmpScanResult _scanResult;
        private Vector2 _scroll;

        public override string Icon => "d_TextMesh Icon";
        public override string Description =>
            L("TextMeshPro 可选本地化扫描与稳定 BindingId 绑定；不让 Localization Core/UGUI 强依赖 TMP。",
                "Optional TextMeshPro localization scanning and stable BindingId binding without coupling Localization Core/UGUI to TMP.");

        public override void OnGUI()
        {
            DrawTmpEnvironmentStatus();
            Section(L("TMP 扫描与绑定 (TMP Scan & Bind)", "TMP Scan & Bind"));
            _workspace = (LocalizationWorkspaceAsset)EditorGUILayout.ObjectField(
                L("工作区", "Workspace"),
                _workspace,
                typeof(LocalizationWorkspaceAsset),
                false);
            if (_workspace != null)
            {
                _sourceLocale = _workspace.SourceLocale;
                if (_workspace.TryGetSourceTable(out LocalizationTableAsset table, out _))
                {
                    _sourceTable = table;
                }
            }

            _prefab = (GameObject)EditorGUILayout.ObjectField(
                L("UI 预制体", "UI Prefab"),
                _prefab,
                typeof(GameObject),
                false);
            _sourceTable = (LocalizationTableAsset)EditorGUILayout.ObjectField(
                L("源语言表", "Source Table"),
                _sourceTable,
                typeof(LocalizationTableAsset),
                false);
            _sourceLocale = EditorGUILayout.TextField(L("源语言", "Source Locale"), _sourceLocale);

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(_prefab == null))
                {
                    if (PrimaryButton(L("扫描 TMP Prefab", "Scan TMP Prefab"), GUILayout.Height(30)))
                    {
                        Scan();
                    }
                }
                using (new EditorGUI.DisabledScope(_scanResult == null || _sourceTable == null))
                {
                    if (GUILayout.Button(L("应用选中项", "Apply Selected"), GUILayout.Height(30)))
                    {
                        Apply();
                    }
                }
            }

            if (_scanResult == null)
            {
                return;
            }

            EditorGUILayout.LabelField(
                L("TMP 扫描：{0} 项 | Variant={1}",
                    "TMP Scan: {0} items | Variant={1}",
                    _scanResult.Candidates.Count,
                    _scanResult.IsVariant),
                EditorStyles.miniBoldLabel);
            _scroll = EditorGUILayout.BeginScrollView(
                _scroll,
                GUILayout.MinHeight(180),
                GUILayout.MaxHeight(480));
            foreach (LocalizationTmpScanCandidate candidate in _scanResult.Candidates)
            {
                DrawCandidate(candidate);
            }
            EditorGUILayout.EndScrollView();
        }

        private void DrawTmpEnvironmentStatus()
        {
            Section(L("TMP 环境状态", "TMP Environment"));
            TMP_Settings settings = TMP_Settings.instance;
            if (settings != null)
            {
                EditorGUILayout.HelpBox(
                    L("TextMeshPro package 与 TMP Settings 已就绪。StellarFramework 只分发 Adapter/Scanner，不复制 Unity 官方 TMP Essential Resources。",
                        "TextMeshPro package and TMP Settings are ready. StellarFramework distributes only the Adapter/Scanner and does not bundle Unity's official TMP Essential Resources."),
                    MessageType.Info);
                return;
            }

            EditorGUILayout.HelpBox(
                L("已安装 com.unity.textmeshpro，但当前项目没有可用的 TMP Settings。请使用 Unity 官方入口 Window -> TextMeshPro -> Import TMP Essential Resources 完成项目级初始化；这些第三方资源不会被 StellarFramework 导出包复制。",
                    "com.unity.textmeshpro is installed, but no TMP Settings asset is available in this project. Use Window -> TextMeshPro -> Import TMP Essential Resources to initialize the project; third-party resources are not bundled by StellarFramework."),
                MessageType.Warning);
        }

        private static void DrawCandidate(LocalizationTmpScanCandidate candidate)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUI.DisabledScope(candidate.Status == LocalizationUiScanStatus.Conflict))
                {
                    candidate.Selected = EditorGUILayout.ToggleLeft(
                        $"{candidate.Status}  {candidate.SourceText}",
                        candidate.Selected,
                        EditorStyles.boldLabel);
                }
                EditorGUILayout.LabelField(candidate.Key, EditorStyles.wordWrappedMiniLabel);
                EditorGUILayout.LabelField(candidate.HierarchyPath, EditorStyles.wordWrappedMiniLabel);
                if (!string.IsNullOrWhiteSpace(candidate.Message))
                {
                    EditorGUILayout.HelpBox(
                        candidate.Message,
                        candidate.Status == LocalizationUiScanStatus.Synced
                            ? MessageType.None
                            : MessageType.Warning);
                }
            }
        }

        private void Scan()
        {
            LocalizationSourceRegistry registry = LocalizationSourceRegistry.LoadOrCreate();
            if (!LocalizationTmpUiScanner.TryScanPrefab(
                    _prefab,
                    _sourceLocale,
                    registry,
                    out _scanResult,
                    out string error))
            {
                _scanResult = null;
                EditorUtility.DisplayDialog(L("TMP 本地化扫描", "TMP Localization Scan"), error, L("确定", "OK"));
            }
        }

        private void Apply()
        {
            LocalizationSourceRegistry registry = LocalizationSourceRegistry.LoadOrCreate();
            if (!LocalizationTmpUiScanner.TryApply(
                    _scanResult,
                    _sourceTable,
                    registry,
                    out string error))
            {
                EditorUtility.DisplayDialog(L("TMP 本地化应用", "TMP Localization Apply"), error, L("确定", "OK"));
                return;
            }

            int applied = _scanResult.Candidates.Count(candidate => candidate.Selected);
            EditorUtility.DisplayDialog(
                L("TMP 本地化应用", "TMP Localization Apply"),
                L("已应用 {0} 个 TMP 本地化绑定。", "Applied {0} TMP localization bindings.", applied),
                L("确定", "OK"));
            Scan();
        }
    }
}
