using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace StellarFramework.Editor.ResourceBuild
{
    [StellarTool("YooAsset 资源构建", "资源管理", 1, RequiredAssemblyNames = new[] { "YooAsset.Editor" })]
    public sealed class YooAssetBuildHubModule : ToolModule
    {
        private static readonly BuildTarget[] Targets =
        {
            BuildTarget.StandaloneWindows64, BuildTarget.Android, BuildTarget.iOS,
            BuildTarget.WebGL, BuildTarget.StandaloneOSX, BuildTarget.StandaloneLinux64
        };
        private static List<string> GetTargetLabels() => new List<string>
        {
            L("Windows（64 位）", "Windows (64-bit)"),
            "Android",
            "iOS",
            "WebGL",
            "macOS",
            L("Linux（64 位）", "Linux (64-bit)")
        };
        private static string EmptyPackageLabel => L("（尚无资源包）", "(No packages yet)");
        private string PrefsKey => "StellarFramework.ResourceBuild." + Application.dataPath;
        private YooAssetResourceBuildRequest _request = new YooAssetResourceBuildRequest();
        private YooAssetResourceBuildResult _result;
        private VisualElement _form;
        private DropdownField _packages;
        private Label _packageSummary;
        private Label _outputPreview;
        private Label _resultSummary;
        private TextField _resultPath;
        private TextField _diagnostics;
        private HelpBox _validation;
        private Button _build;
        private Button _openOutput;
        private bool _hasPackages;
        private bool _queued;
        private bool _wasBusy;

        public override string Description => L(
            "选择资源包、平台和版本，构建本地 YooAsset 资源并查看产物。",
            "Select a package, platform, and version to build local YooAsset bundles and inspect output.");
        public override string Icon => "d_PreMatCube";

        [MenuItem("Tools/StellarFramework/资源构建/YooAsset")]
        private static void Open() => StellarFrameworkTools.OpenModule<YooAssetBuildHubModule>();

        public override void OnEnable()
        {
            try
            {
                _request = JsonUtility.FromJson<YooAssetResourceBuildRequest>(EditorPrefs.GetString(PrefsKey + ".request", "")) ?? new YooAssetResourceBuildRequest();
                _result = JsonUtility.FromJson<YooAssetResourceBuildResult>(EditorPrefs.GetString(PrefsKey + ".result", ""));
            }
            catch { _request = new YooAssetResourceBuildRequest(); _result = null; }
            EditorApplication.projectChanged += RefreshPackages;
        }

        public override void OnDisable() => EditorApplication.projectChanged -= RefreshPackages;
        public override void OnGUI() { }

        public override VisualElement CreateView()
        {
            var root = new ScrollView();
            root.style.paddingLeft = root.style.paddingRight = 12;
            root.style.paddingBottom = 16;
            root.style.maxWidth = 1120;
            var intro = Card(
                L("构建资源包", "Build Resource Package"),
                L("使用项目现有的 YooAsset 采集配置。完成后可将资源产物用于 ResKit 的加载或内容更新。",
                  "Uses the project's existing YooAsset collector settings. Built artifacts can be used by ResKit for loading or content updates."));
            root.Add(intro);
            _form = Card(
                L("构建设置", "Build Settings"),
                L("按顺序确认资源包、目标平台和版本。", "Confirm package, target platform, and version in order."));
            root.Add(_form);
            _packages = new DropdownField(L("资源包", "Package"), new List<string> { EmptyPackageLabel }, 0) { name = "resource-package" };
            _packages.RegisterValueChangedCallback(evt => { _request.PackageName = _hasPackages ? evt.newValue : ""; Changed(); });
            _form.Add(_packages);
            _packageSummary = Hint("");
            _form.Add(_packageSummary);
            var collectorActions = new VisualElement();
            collectorActions.style.flexDirection = FlexDirection.Row;
            collectorActions.Add(new Button(() => EditorApplication.ExecuteMenuItem("YooAsset/AssetBundle Collector")) { text = L("配置采集规则", "Configure Collector") });
            collectorActions.Add(new Button(RefreshPackages) { text = L("刷新资源包", "Refresh Packages") });
            _form.Add(collectorActions);
            int targetIndex = Math.Max(0, Array.IndexOf(Targets, _request.Target));
            _request.Target = Targets[targetIndex];
            var platform = new DropdownField(L("目标平台", "Target Platform"), GetTargetLabels(), targetIndex) { name = "resource-platform" };
            platform.RegisterValueChangedCallback(_ =>
            {
                if (platform.index >= 0 && platform.index < Targets.Length)
                {
                    _request.Target = Targets[platform.index];
                    Changed();
                }
            });
            _form.Add(platform);
            var version = new TextField(L("资源版本", "Package Version")) { value = _request.Version, name = "resource-version", isDelayed = true };
            version.RegisterValueChangedCallback(evt => { _request.Version = evt.newValue; Changed(); });
            _form.Add(version);
            _form.Add(Hint(L(
                "版本区分同一资源包的不同内容，例如 1.0.0、1.0.1。已有版本不会被覆盖。",
                "Version identifies content revisions of the same package, e.g. 1.0.0 or 1.0.1. Existing versions are not overwritten.")));
            var outputRow = new VisualElement();
            outputRow.style.flexDirection = FlexDirection.Row;
            var output = new TextField(L("输出目录", "Output Directory")) { value = _request.OutputRoot, name = "resource-output-root", isDelayed = true };
            output.style.flexGrow = 1;
            output.RegisterValueChangedCallback(evt => { _request.OutputRoot = evt.newValue; Changed(); });
            outputRow.Add(output);
            outputRow.Add(new Button(() =>
            {
                string selected = EditorUtility.OpenFolderPanel(
                    L("选择资源构建输出目录", "Select Resource Build Output Directory"),
                    Directory.GetParent(Application.dataPath).FullName,
                    "");
                if (!string.IsNullOrEmpty(selected)) output.value = selected;
            }) { text = L("选择…", "Browse...") });
            _form.Add(outputRow);
            var advanced = new Foldout { text = L("高级设置", "Advanced Settings"), value = false };
            var compression = new DropdownField(
                L("压缩方式", "Compression"),
                new List<string> { L("LZ4（推荐）", "LZ4 (Recommended)"), "LZMA", L("不压缩", "Uncompressed") },
                _request.Compression == YooAsset.Editor.ECompressOption.LZMA ? 1 : _request.Compression == YooAsset.Editor.ECompressOption.Uncompressed ? 2 : 0);
            compression.RegisterValueChangedCallback(_ =>
            {
                _request.Compression = compression.index == 1 ? YooAsset.Editor.ECompressOption.LZMA :
                    compression.index == 2 ? YooAsset.Editor.ECompressOption.Uncompressed : YooAsset.Editor.ECompressOption.LZ4;
                Changed();
            });
            advanced.Add(compression);
            advanced.Add(Hint(L(
                "采用 YooAsset BuiltinBuildPipeline，保留构建缓存并校验产物。此页面仅生成本地资源，不修改 StreamingAssets。加密、内置资源拷贝和其他管线请使用 YooAsset 原生构建器。",
                "Uses YooAsset BuiltinBuildPipeline, preserves build cache, and validates output. Generates local artifacts only without modifying StreamingAssets. Use YooAsset's native Builder for encryption, built-in copy, or other pipelines.")));
            advanced.Add(new Button(() => EditorApplication.ExecuteMenuItem("YooAsset/AssetBundle Builder")) { text = L("打开 YooAsset 原生构建器", "Open YooAsset Native Builder") });
            _form.Add(advanced);
            var actions = Card(
                L("确认并构建", "Confirm & Build"),
                L("最终目录按平台 / 资源包 / 版本组织。", "Final output is organized by Platform / Package / Version."));
            _outputPreview = Hint("");
            _outputPreview.name = "resource-output-preview";
            actions.Add(_outputPreview);
            _validation = new HelpBox("", HelpBoxMessageType.Info);
            actions.Add(_validation);
            _build = new Button(QueueBuild) { text = L("开始构建资源", "Build Resources"), name = "resource-build-button" };
            _build.style.height = 38;
            _build.style.marginTop = 8;
            _build.style.backgroundColor = new Color(0.16f, 0.42f, 0.8f);
            _build.style.color = Color.white;
            _build.style.unityFontStyleAndWeight = FontStyle.Bold;
            actions.Add(_build);
            root.Add(actions);
            var results = Card(
                L("上次构建", "Last Build"),
                L("结果保存在当前项目的本机编辑器设置中。", "Results are stored in local editor preferences for this project."));
            _resultSummary = Hint("");
            results.Add(_resultSummary);
            _resultPath = new TextField(L("产物目录", "Output Directory")) { isReadOnly = true, name = "resource-result-path" };
            results.Add(_resultPath);
            _openOutput = new Button(() => { if (_result != null && Directory.Exists(_result.OutputDirectory)) EditorUtility.RevealInFinder(_result.OutputDirectory); }) { text = L("打开产物目录", "Reveal Output") };
            results.Add(_openOutput);
            _diagnostics = new TextField(L("错误详情", "Error Details")) { isReadOnly = true, multiline = true, name = "resource-build-diagnostics" };
            results.Add(_diagnostics);
            root.Add(results);
            RefreshPackages();
            RefreshResult();
            root.schedule.Execute(() => { if (IsEditorBusy() != _wasBusy) RefreshValidation(); }).Every(1500);
            return root;
        }

        private void Changed()
        {
            EditorPrefs.SetString(PrefsKey + ".request", JsonUtility.ToJson(_request));
            RefreshValidation();
        }

        private void RefreshPackages()
        {
            if (_packages == null || _queued || YooAssetResourceBuilder.IsBuilding) return;
            try
            {
                var setting = YooAssetResourceBuilder.FindCollectorSetting();
                List<string> names = setting?.Packages?.Where(package => package != null).Select(package => package.PackageName).ToList() ?? new List<string>();
                _hasPackages = names.Count > 0;
                _packages.choices = _hasPackages ? names : new List<string> { EmptyPackageLabel };
                if (!names.Contains(_request.PackageName)) _request.PackageName = names.FirstOrDefault() ?? "";
                _packages.SetValueWithoutNotify(_hasPackages ? _request.PackageName : EmptyPackageLabel);
                var selected = setting?.Packages?.FirstOrDefault(package => package != null && package.PackageName == _request.PackageName);
                int groups = selected?.Groups?.Count ?? 0;
                int collectors = selected?.Groups?.Where(group => group?.Collectors != null).Sum(group => group.Collectors.Count) ?? 0;
                _packageSummary.text = selected == null
                    ? L("打开采集规则，创建资源包并添加资源目录后保存。", "Open the Collector, create a package, add asset folders, and save.")
                    : L("{0} 个分组 · {1} 个采集项", "{0} groups · {1} collectors", groups, collectors);
            }
            catch (Exception exception) { _packageSummary.text = exception.Message; }
            Changed();
        }

        private void RefreshValidation()
        {
            if (_build == null) return;
            bool busy = IsEditorBusy();
            _wasBusy = busy;
            _form.SetEnabled(!busy);
            string issue = busy
                ? L("正在处理，请等待完成。YooAsset 的构建阶段进度会显示在 Unity 进度窗口。", "Busy, please wait. YooAsset build stage progress is shown in Unity's progress window.")
                : YooAssetResourceBuilder.Validate(_request);
            _validation.text = string.IsNullOrEmpty(issue) ? L("设置已就绪，可以开始构建。", "Settings are ready. You can start building.") : issue;
            _validation.messageType = string.IsNullOrEmpty(issue) || busy ? HelpBoxMessageType.Info : HelpBoxMessageType.Warning;
            _build.SetEnabled(!busy && string.IsNullOrEmpty(issue));
            try { _outputPreview.text = YooAssetResourceBuilder.GetOutputDirectory(_request); }
            catch { _outputPreview.text = L("填写有效的资源包、版本和输出目录后显示完整路径。", "Enter a valid package, version, and output directory to preview the full path."); }
        }

        private bool IsEditorBusy() => _queued || YooAssetResourceBuilder.IsBuilding || EditorApplication.isCompiling || EditorApplication.isUpdating ||
            EditorApplication.isPlayingOrWillChangePlaymode || UnityEditor.BuildPipeline.isBuildingPlayer;

        private void QueueBuild()
        {
            if (_queued || YooAssetResourceBuilder.IsBuilding) return;
            var snapshot = JsonUtility.FromJson<YooAssetResourceBuildRequest>(JsonUtility.ToJson(_request));
            _queued = true;
            _build.text = L("正在构建…", "Building...");
            RefreshValidation();
            EditorApplication.delayCall += () =>
            {
                try
                {
                    _result = YooAssetResourceBuilder.Build(snapshot);
                    EditorPrefs.SetString(PrefsKey + ".result", JsonUtility.ToJson(_result));
                    if (_result.Success) Debug.Log($"[资源构建] 完成：{_result.OutputDirectory}");
                    else Debug.LogError("[资源构建] " + _result.Error);
                }
                finally
                {
                    _queued = false;
                    _build.text = L("开始构建资源", "Build Resources");
                    RefreshResult();
                    RefreshValidation();
                }
            };
        }

        private void RefreshResult()
        {
            _resultSummary.text = _result == null
                ? L("尚未构建。", "No builds yet.")
                : _result.Success
                    ? L("构建成功 · {0} 个 Bundle · {1} · {2:F1} 秒",
                        "Build succeeded · {0} bundles · {1} · {2:F1}s",
                        _result.BundleCount, EditorUtility.FormatBytes(_result.TotalBytes), _result.ElapsedSeconds)
                    : L("构建失败，请查看下方错误详情。", "Build failed. See error details below.");
            _resultPath.SetValueWithoutNotify(_result?.OutputDirectory ?? "");
            _openOutput.SetEnabled(_result?.Success == true && Directory.Exists(_result.OutputDirectory));
            _diagnostics.SetValueWithoutNotify(_result?.Error ?? "");
            _diagnostics.style.display = string.IsNullOrEmpty(_result?.Error) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private static VisualElement Card(string title, string description)
        {
            var card = new VisualElement();
            card.style.marginTop = 12;
            card.style.paddingLeft = card.style.paddingRight = 16;
            card.style.paddingTop = card.style.paddingBottom = 14;
            card.style.borderTopLeftRadius = card.style.borderTopRightRadius = card.style.borderBottomLeftRadius = card.style.borderBottomRightRadius = 6;
            card.style.backgroundColor = EditorGUIUtility.isProSkin ? new Color(0.14f, 0.16f, 0.19f) : new Color(0.91f, 0.92f, 0.94f);
            card.style.borderLeftWidth = 3;
            card.style.borderLeftColor = new Color(0.24f, 0.52f, 0.86f);
            var heading = new Label(title);
            heading.style.fontSize = 15;
            heading.style.unityFontStyleAndWeight = FontStyle.Bold;
            heading.style.marginBottom = 6;
            card.Add(heading);
            card.Add(Hint(description));
            return card;
        }

        private static Label Hint(string text)
        {
            var label = new Label(text);
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.marginBottom = 8;
            return label;
        }
    }
}
