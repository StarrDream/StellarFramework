using System.Linq;
using StellarFramework.Localization.Editor;
using StellarFramework.Localization.UnityUGUI;
using UnityEditor;
using UnityEngine;

namespace StellarFramework.Editor.Modules
{
    [StellarTool("Localization 本地化", "框架核心", 7,
        RequiredAssemblyNames = new[]
        {
            "StellarFramework.LocalizationKit.Editor",
            "StellarFramework.LocalizationKit.UnityUGUIAdapter"
        })]
    public sealed class LocalizationKitHubModule : ToolModule
    {
        private LocalizationCatalogAsset _catalog;
        private LocalizationWorkspaceAsset _workspace;
        private GameObject _scanPrefab;
        private LocalizationTableAsset _sourceTable;
        private string _sourceLocale = "zh-CN";
        private LocalizationUiScanResult _scanResult;
        private Vector2 _scanScroll;
        private Vector2 _translationScroll;
        private string _translationSearch = string.Empty;
        private bool _showOnlyMissing;

        public override string Icon => "d_UnityEditor.InspectorWindow";
        public override string Description =>
            L("LocalizationKit 的 UI 扫描/绑定、Catalog 校验、覆盖率检查与示例字体维护入口。运行时 Core 保持独立，不依赖 ToolsHub。",
                "UI scanning/binding, Catalog validation, translation coverage inspection, and sample font maintenance for LocalizationKit. Runtime Core remains standalone without ToolsHub.");

        public override void OnEnable()
        {
            SyncCatalogFromSelection();
        }

        public override void OnSelectionChange()
        {
            SyncCatalogFromSelection();
        }

        public override void OnGUI()
        {
            DrawWorkspace();
            DrawScanAndBind();
            DrawTranslationMatrix();
            DrawTranslationExchange();

            Section(L("Catalog 校验", "Catalog Validation"));
            EditorGUILayout.HelpBox(
                L("选择一个 LocalizationCatalogAsset 后执行校验。Validator 会检查缺失 Key、空值、重复项、Fallback 与跨语言 Placeholder Contract。",
                    "Select a LocalizationCatalogAsset to validate. The validator checks missing keys, empty values, duplicates, fallbacks, and cross-locale placeholder contracts."),
                MessageType.Info);

            _catalog = (LocalizationCatalogAsset)EditorGUILayout.ObjectField(
                L("当前选择", "Selected Catalog"),
                _catalog,
                typeof(LocalizationCatalogAsset),
                false);

            using (new EditorGUI.DisabledScope(_catalog == null))
            {
                if (PrimaryButton(L("校验当前 Localization Catalog", "Validate Selected Localization Catalog"), GUILayout.Height(32)))
                {
                    LocalizationCatalogValidator.ValidateAndShowReport(_catalog);
                }
            }

            Section(L("示例字体", "Sample Font"));
            bool installed = SourceHanSansExampleFontInstaller.TryVerifyInstalled(out string verifyError);
            EditorGUILayout.HelpBox(
                installed
                    ? L("Source Han Sans 示例字体与 License 校验通过。", "Source Han Sans sample font and license verification passed.")
                    : L("示例字体未安装或校验未通过：{0}",
                        "Sample font is not installed or failed verification: {0}",
                        string.IsNullOrWhiteSpace(verifyError) ? L("未知原因", "Unknown reason") : verifyError),
                installed ? MessageType.Info : MessageType.Warning);

            if (PrimaryButton(
                    installed
                        ? L("重新校验 / 安装示例字体", "Re-verify / Reinstall Sample Font")
                        : L("安装示例字体", "Install Sample Font"),
                    GUILayout.Height(30)))
            {
                SourceHanSansExampleFontInstaller.Install();
            }
        }

        private void DrawWorkspace()
        {
            Section(L("工作区 (Workspace)", "Workspace"));
            EditorGUILayout.HelpBox(
                L("Workspace 只存在于 Editor，用来配置源语言、目标语言和对应 Table。Runtime Core 不依赖它。",
                    "Workspace is Editor-only and configures source locale, target locales, and their tables. Runtime Core does not depend on it."),
                MessageType.Info);

            _workspace = (LocalizationWorkspaceAsset)EditorGUILayout.ObjectField(
                L("本地化工作区", "Localization Workspace"),
                _workspace,
                typeof(LocalizationWorkspaceAsset),
                false);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(L("新建 Workspace", "Create Workspace"), GUILayout.Height(26)))
                {
                    string path = EditorUtility.SaveFilePanelInProject(
                        L("创建本地化工作区", "Create Localization Workspace"),
                        "LocalizationWorkspace",
                        "asset",
                        L("选择 Workspace 保存位置", "Choose a save location for the Workspace"));
                    if (!string.IsNullOrWhiteSpace(path))
                    {
                        LocalizationWorkspaceAsset workspace =
                            ScriptableObject.CreateInstance<LocalizationWorkspaceAsset>();
                        AssetDatabase.CreateAsset(workspace, path);
                        AssetDatabase.SaveAssets();
                        _workspace = workspace;
                        Selection.activeObject = workspace;
                        EditorGUIUtility.PingObject(workspace);
                    }
                }

                using (new EditorGUI.DisabledScope(_workspace == null))
                {
                    if (GUILayout.Button(L("定位 Workspace", "Ping Workspace"), GUILayout.Height(26)))
                    {
                        Selection.activeObject = _workspace;
                        EditorGUIUtility.PingObject(_workspace);
                    }
                }
            }

            if (_workspace == null)
            {
                return;
            }

            EditorGUILayout.LabelField(L("源语言", "Source Locale"), _workspace.SourceLocale);
            LocalizationWorkspaceLanguage[] enabledLanguages = _workspace.GetEnabledLanguages();
            EditorGUILayout.LabelField(
                L("已启用语言", "Enabled Languages"),
                enabledLanguages.Length == 0
                    ? L("(未配置)", "(Not configured)")
                    : string.Join(", ", System.Array.ConvertAll(enabledLanguages, language => language.Locale)));

            if (_workspace.Catalog != null)
            {
                _catalog = _workspace.Catalog;
            }
            _sourceLocale = _workspace.SourceLocale;
            if (_workspace.TryGetSourceTable(out LocalizationTableAsset sourceTable, out _))
            {
                _sourceTable = sourceTable;
            }
        }

        private void DrawScanAndBind()
        {
            Section(L("扫描与绑定 (Scan & Bind)", "Scan & Bind"));
            EditorGUILayout.HelpBox(
                L("扫描 UGUI Prefab 中已有文本，Preview 后再 Apply。首次扫描生成稳定 BindingId/Key；后续 Rename、Reparent、Reorder 不会自动改变 Key。",
                    "Scan existing text in a UGUI Prefab, preview results, then apply. Initial scan generates stable BindingId/Key pairs; later renames, reparenting, or reordering will not change keys automatically."),
                MessageType.Info);

            _scanPrefab = (GameObject)EditorGUILayout.ObjectField(
                L("UI 预制体", "UI Prefab"),
                _scanPrefab,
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
                using (new EditorGUI.DisabledScope(_scanPrefab == null))
                {
                    if (PrimaryButton(L("扫描 Prefab", "Scan Prefab"), GUILayout.Height(30)))
                    {
                        ScanPrefab();
                    }
                }

                using (new EditorGUI.DisabledScope(_scanResult == null || _sourceTable == null))
                {
                    if (GUILayout.Button(L("应用选中项", "Apply Selected"), GUILayout.Height(30)))
                    {
                        ApplyScan();
                    }
                }
            }

            if (_scanResult == null)
            {
                return;
            }

            EditorGUILayout.LabelField(
                L("扫描结果：{0} 项 | Prefab Variant={1}",
                    "Scan Results: {0} items | Prefab Variant={1}",
                    _scanResult.Candidates.Count,
                    _scanResult.IsVariant),
                EditorStyles.miniBoldLabel);
            _scanScroll = EditorGUILayout.BeginScrollView(
                _scanScroll,
                GUILayout.MinHeight(180),
                GUILayout.MaxHeight(420));
            foreach (LocalizationUiScanCandidate candidate in _scanResult.Candidates)
            {
                DrawScanCandidate(candidate);
            }
            EditorGUILayout.EndScrollView();
        }

        private void DrawTranslationMatrix()
        {
            Section(L("翻译矩阵 (Translation Matrix)", "Translation Matrix"));
            LocalizationTableAsset sourceTable = null;
            string sourceError = null;
            if (_workspace == null ||
                !_workspace.TryGetSourceTable(out sourceTable, out sourceError))
            {
                EditorGUILayout.HelpBox(
                    string.IsNullOrWhiteSpace(sourceError)
                        ? L("选择 Workspace 后可查看翻译矩阵。", "Select a Workspace to view the translation matrix.")
                        : sourceError,
                    MessageType.Info);
                return;
            }

            LocalizationWorkspaceLanguage[] targetLanguages = _workspace.GetEnabledLanguages()
                .Where(language =>
                    !string.Equals(
                        language.Locale,
                        _workspace.SourceLocale,
                        System.StringComparison.OrdinalIgnoreCase))
                .ToArray();

            using (new EditorGUILayout.HorizontalScope())
            {
                _translationSearch = EditorGUILayout.TextField(L("搜索", "Search"), _translationSearch);
                _showOnlyMissing = EditorGUILayout.ToggleLeft(
                    L("仅缺失", "Missing Only"),
                    _showOnlyMissing,
                    GUILayout.Width(100));
            }

            int missingCount = 0;
            foreach (LocalizationAuthoringEntry sourceEntry in sourceTable.Entries)
            {
                if (sourceEntry == null)
                {
                    continue;
                }

                foreach (LocalizationWorkspaceLanguage language in targetLanguages)
                {
                    if (language.Table == null ||
                        !TryGetTranslation(language.Table, sourceEntry.Key, out string value) ||
                        string.IsNullOrWhiteSpace(value))
                    {
                        missingCount++;
                    }
                }
            }

            EditorGUILayout.LabelField(
                L("源语言={0} | Key 数={1} | 缺失={2}",
                    "Source={0} | Keys={1} | Missing={2}",
                    _workspace.SourceLocale,
                    sourceTable.Entries.Count,
                    missingCount),
                EditorStyles.miniBoldLabel);

            _translationScroll = EditorGUILayout.BeginScrollView(
                _translationScroll,
                GUILayout.MinHeight(180),
                GUILayout.MaxHeight(520));
            foreach (LocalizationAuthoringEntry sourceEntry in sourceTable.Entries)
            {
                if (sourceEntry == null || string.IsNullOrWhiteSpace(sourceEntry.Key))
                {
                    continue;
                }

                bool matchesSearch =
                    string.IsNullOrWhiteSpace(_translationSearch) ||
                    sourceEntry.Key.IndexOf(
                        _translationSearch,
                        System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    sourceEntry.Value.IndexOf(
                        _translationSearch,
                        System.StringComparison.OrdinalIgnoreCase) >= 0;
                if (!matchesSearch)
                {
                    continue;
                }

                bool hasMissing = targetLanguages.Any(language =>
                    language.Table == null ||
                    !TryGetTranslation(language.Table, sourceEntry.Key, out string value) ||
                    string.IsNullOrWhiteSpace(value));
                if (_showOnlyMissing && !hasMissing)
                {
                    continue;
                }

                DrawTranslationRow(sourceEntry, targetLanguages, hasMissing);
            }
            EditorGUILayout.EndScrollView();
        }

        private static void DrawTranslationRow(
            LocalizationAuthoringEntry sourceEntry,
            LocalizationWorkspaceLanguage[] targetLanguages,
            bool hasMissing)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(sourceEntry.Key, EditorStyles.boldLabel);
                EditorGUILayout.LabelField(
                    L("源文本", "Source"),
                    sourceEntry.Value,
                    EditorStyles.wordWrappedLabel);

                foreach (LocalizationWorkspaceLanguage language in targetLanguages)
                {
                    if (language.Table == null)
                    {
                        EditorGUILayout.HelpBox(
                            L("{0}: 未配置 LocalizationTableAsset。",
                                "{0}: LocalizationTableAsset is not assigned.",
                                language.Locale),
                            MessageType.Warning);
                        continue;
                    }

                    TryGetTranslation(language.Table, sourceEntry.Key, out string current);
                    EditorGUI.BeginChangeCheck();
                    string next = EditorGUILayout.TextField(
                        string.IsNullOrWhiteSpace(language.DisplayName)
                            ? language.Locale
                            : $"{language.DisplayName} ({language.Locale})",
                        current ?? string.Empty);
                    if (EditorGUI.EndChangeCheck())
                    {
                        SetTranslation(language.Table, sourceEntry.Key, next);
                    }
                }

                if (hasMissing)
                {
                    EditorGUILayout.LabelField(
                        L("状态：缺失译文", "Status: Missing Translation"),
                        EditorStyles.miniLabel);
                }
            }
        }

        private static bool TryGetTranslation(
            LocalizationTableAsset table,
            string key,
            out string value)
        {
            value = null;
            if (table == null || string.IsNullOrWhiteSpace(key))
            {
                return false;
            }

            foreach (LocalizationAuthoringEntry entry in table.Entries)
            {
                if (entry != null &&
                    string.Equals(entry.Key, key, System.StringComparison.Ordinal))
                {
                    value = entry.Value;
                    return true;
                }
            }
            return false;
        }

        private static void SetTranslation(
            LocalizationTableAsset table,
            string key,
            string value)
        {
            var entries = new System.Collections.Generic.Dictionary<string, string>(
                System.StringComparer.Ordinal);
            foreach (LocalizationAuthoringEntry entry in table.Entries)
            {
                if (entry != null && !string.IsNullOrWhiteSpace(entry.Key))
                {
                    entries[entry.Key] = entry.Value;
                }
            }
            entries[key] = value ?? string.Empty;

            Undo.RecordObject(table, "Edit Localization Translation");
            table.Configure(
                table.Locale,
                entries
                    .OrderBy(pair => pair.Key, System.StringComparer.Ordinal)
                    .Select(pair => new LocalizationAuthoringEntry(pair.Key, pair.Value))
                    .ToArray());
            EditorUtility.SetDirty(table);
        }

        private void DrawTranslationExchange()
        {
            Section(L("导入 / 导出 (Import / Export)", "Import / Export"));
            EditorGUILayout.HelpBox(
                L("Unity 不调用任何 AI 服务。导出 JSON / CSV 后可交给人工或外部 AI 翻译；导入时会校验 sourceHash，源文本变化的旧翻译不会静默覆盖。",
                    "Unity does not call any AI service. Export JSON / CSV for human or external AI translation; import validates sourceHash so stale translations for modified source texts are never silently overwritten."),
                MessageType.Info);

            using (new EditorGUI.DisabledScope(_workspace == null))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(L("导出 JSON", "Export JSON"), GUILayout.Height(28)))
                    {
                        ExportTranslations(false);
                    }
                    if (GUILayout.Button(L("导出 CSV", "Export CSV"), GUILayout.Height(28)))
                    {
                        ExportTranslations(true);
                    }
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(L("导入 JSON", "Import JSON"), GUILayout.Height(28)))
                    {
                        ImportTranslations(false);
                    }
                    if (GUILayout.Button(L("导入 CSV", "Import CSV"), GUILayout.Height(28)))
                    {
                        ImportTranslations(true);
                    }
                }
            }
        }

        private void ExportTranslations(bool csv)
        {
            string extension = csv ? "csv" : "json";
            string path = EditorUtility.SaveFilePanel(
                L("导出本地化译文", "Export Localization Translations"),
                Application.dataPath,
                "LocalizationTranslations",
                extension);
            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            LocalizationSourceRegistry registry = LocalizationSourceRegistry.LoadOrCreate();
            bool success;
            string error;
            if (csv)
            {
                success = LocalizationTranslationExchange.TryExportCsv(
                    _workspace,
                    registry,
                    path,
                    out error);
            }
            else
            {
                success = LocalizationTranslationExchange.TryExportJson(
                    _workspace,
                    registry,
                    path,
                    out error);
            }

            if (!success)
            {
                EditorUtility.DisplayDialog(L("本地化导出", "Localization Export"), error, L("确定", "OK"));
                return;
            }

            EditorUtility.RevealInFinder(path);
        }

        private void ImportTranslations(bool csv)
        {
            string extension = csv ? "csv" : "json";
            string path = EditorUtility.OpenFilePanel(
                L("导入本地化译文", "Import Localization Translations"),
                Application.dataPath,
                extension);
            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            LocalizationSourceRegistry registry = LocalizationSourceRegistry.LoadOrCreate();
            bool success;
            LocalizationTranslationImportReport report;
            string error;
            if (csv)
            {
                success = LocalizationTranslationExchange.TryImportCsv(
                    _workspace,
                    registry,
                    path,
                    out report,
                    out error);
            }
            else
            {
                success = LocalizationTranslationExchange.TryImportJson(
                    _workspace,
                    registry,
                    path,
                    out report,
                    out error);
            }

            if (!success)
            {
                EditorUtility.DisplayDialog(L("本地化导入", "Localization Import"), error, L("确定", "OK"));
                return;
            }

            string issueSummary = report.Issues.Count == 0
                ? L("无冲突。", "No conflicts.")
                : L("发现 {0} 个需处理项（例如 SourceChanged / 缺少目标语言表）。",
                    "Found {0} items requiring attention (e.g., SourceChanged / missing target table).",
                    report.Issues.Count);
            EditorUtility.DisplayDialog(
                L("本地化导入", "Localization Import"),
                L("已写入 {0} 条译文，跳过 {1} 条。\n{2}",
                    "Applied {0} translations, skipped {1}.\n{2}",
                    report.AppliedCount,
                    report.SkippedCount,
                    issueSummary),
                L("确定", "OK"));
        }

        private static void DrawScanCandidate(LocalizationUiScanCandidate candidate)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                bool selectable = candidate.Status != LocalizationUiScanStatus.Conflict;
                using (new EditorGUI.DisabledScope(!selectable))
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
                    MessageType messageType =
                        candidate.Status == LocalizationUiScanStatus.Conflict ||
                        candidate.Status == LocalizationUiScanStatus.DynamicCandidate
                            ? MessageType.Warning
                            : MessageType.None;
                    EditorGUILayout.HelpBox(candidate.Message, messageType);
                }
            }
        }

        private void ScanPrefab()
        {
            LocalizationSourceRegistry registry = LocalizationSourceRegistry.LoadOrCreate();
            if (!LocalizationUiScanner.TryScanPrefab(
                    _scanPrefab,
                    _sourceLocale,
                    registry,
                    out _scanResult,
                    out string error))
            {
                _scanResult = null;
                EditorUtility.DisplayDialog(L("本地化扫描", "Localization Scan"), error, L("确定", "OK"));
                return;
            }

            if (_sourceTable == null && _catalog != null)
            {
                foreach (LocalizationTableAsset table in _catalog.Tables)
                {
                    if (table != null &&
                        string.Equals(
                            table.Locale,
                            _scanResult.SourceLocale,
                            System.StringComparison.OrdinalIgnoreCase))
                    {
                        _sourceTable = table;
                        break;
                    }
                }
            }
        }

        private void ApplyScan()
        {
            LocalizationSourceRegistry registry = LocalizationSourceRegistry.LoadOrCreate();
            if (!LocalizationUiScanner.TryApply(_scanResult, _sourceTable, registry, out string error))
            {
                EditorUtility.DisplayDialog(L("本地化应用", "Localization Apply"), error, L("确定", "OK"));
                return;
            }

            EditorUtility.DisplayDialog(
                L("本地化应用", "Localization Apply"),
                L("已更新 Prefab Binding、源语言表与 LocalizationSourceRegistry。",
                    "Updated Prefab bindings, source table, and LocalizationSourceRegistry."),
                L("确定", "OK"));
            ScanPrefab();
        }

        private void SyncCatalogFromSelection()
        {
            if (Selection.activeObject is LocalizationCatalogAsset selectedCatalog)
            {
                _catalog = selectedCatalog;
            }
        }
    }
}
