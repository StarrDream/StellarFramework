#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace StellarFramework.Editor.Modules
{
    /// <summary>
    /// 新项目一键脚手架配置项。
    /// </summary>
    public sealed class ProjectSetupOptions
    {
        public string ProjectName = "MyGame";
        public string RootNamespace = "MyGame";
        public string OutputFolder = "Assets/_Project/Scripts/Bootstrap";
        public string SceneOutputFolder = "Assets/_Project/Scenes";
        public bool IncludeHomePanel = true;
        public bool CreatePlayableScene = true;
        public bool UseHotUpdateTemplate;
        public bool OverwriteExisting;
    }

    /// <summary>
    /// 待生成的单个脚手架脚本描述。
    /// </summary>
    public sealed class GeneratedScriptFile
    {
        public string AssetRelativePath;
        public string FileName;
        public string Content;
    }

    /// <summary>
    /// 新项目脚手架写入结果。
    /// </summary>
    public sealed class ProjectSetupResult
    {
        public bool Success;
        public string ErrorMessage = string.Empty;
        public readonly List<string> CreatedFiles = new List<string>();
        public readonly List<string> SkippedFiles = new List<string>();
        public bool SceneQueued;
        public string PendingScenePath = string.Empty;
    }

    /// <summary>
    /// 无痛上手脚手架生成器：生成符合 StellarFramework 2.0 MSV 契约与 StellarBootstrapBase 黄金路径的最小可运行模板，
    /// 并支持在脚本编译完成后自动装配并打开可直接点 Play 体验交互的启动场景。
    /// </summary>
    [InitializeOnLoad]
    public static class ProjectSetupScaffolder
    {
        private const string PendingScenePathKey = "StellarFramework.ProjectSetup.PendingScenePath";
        private const string PendingBootstrapTypeKey = "StellarFramework.ProjectSetup.PendingBootstrapType";
        private const string PendingProjectNameKey = "StellarFramework.ProjectSetup.PendingProjectName";

        private static readonly Regex IdentifierPattern = new Regex("^[A-Za-z_][A-Za-z0-9_]*$", RegexOptions.Compiled);
        private static readonly Regex NamespacePattern = new Regex("^[A-Za-z_][A-Za-z0-9_]*(\\.[A-Za-z_][A-Za-z0-9_]*)*$", RegexOptions.Compiled);

        static ProjectSetupScaffolder()
        {
            EditorApplication.delayCall -= TryCompletePendingSceneCreation;
            EditorApplication.delayCall += TryCompletePendingSceneCreation;
        }

        /// <summary>
        /// 校验配置并规范化目标目录（必须位于 Assets/ 之下且禁止路径穿越）。
        /// </summary>
        public static bool TryValidateOptions(ProjectSetupOptions options, out string normalizedFolder, out string error)
        {
            normalizedFolder = string.Empty;
            error = string.Empty;

            if (options == null)
            {
                error = ToolsHubLocalization.T("配置为空。", "Options cannot be null.");
                return false;
            }

            string projectName = (options.ProjectName ?? string.Empty).Trim();
            if (!IdentifierPattern.IsMatch(projectName))
            {
                error = ToolsHubLocalization.T(
                    "项目名称必须是合法的 C# 标识符（仅限字母、数字与下划线，且不能以数字开头）。",
                    "Project name must be a valid C# identifier (letters, digits, and underscores only; cannot start with a digit).");
                return false;
            }

            string rootNamespace = (options.RootNamespace ?? string.Empty).Trim();
            if (!NamespacePattern.IsMatch(rootNamespace))
            {
                error = ToolsHubLocalization.T(
                    "命名空间格式非法（例如 MyGame 或 Studio.MyGame）。",
                    "Invalid namespace format (e.g. MyGame or Studio.MyGame).");
                return false;
            }

            if (!TryValidateAssetsRelativeFolder(
                    options.OutputFolder,
                    ToolsHubLocalization.T("脚本输出目录", "Script output folder"),
                    out normalizedFolder,
                    out error))
            {
                return false;
            }

            if (options.CreatePlayableScene &&
                !TryValidateAssetsRelativeFolder(
                    options.SceneOutputFolder,
                    ToolsHubLocalization.T("场景输出目录", "Scene output folder"),
                    out _,
                    out error))
            {
                return false;
            }

            return true;
        }

        private static bool TryValidateAssetsRelativeFolder(
            string rawFolder,
            string fieldLabel,
            out string normalizedFolder,
            out string error)
        {
            normalizedFolder = string.Empty;
            error = string.Empty;

            string folder = (rawFolder ?? string.Empty).Trim().Replace('\\', '/').TrimEnd('/');
            if (string.IsNullOrEmpty(folder))
            {
                error = ToolsHubLocalization.T("{0}不能为空。", "{0} cannot be empty.", fieldLabel);
                return false;
            }

            if (Path.IsPathRooted(folder))
            {
                error = ToolsHubLocalization.T(
                    "{0}必须是项目内相对路径（以 Assets/ 开头），禁止使用绝对路径。",
                    "{0} must be a project-relative path starting with Assets/ (absolute paths are not allowed).",
                    fieldLabel);
                return false;
            }

            if (!string.Equals(folder, "Assets", StringComparison.Ordinal) &&
                !folder.StartsWith("Assets/", StringComparison.Ordinal))
            {
                error = ToolsHubLocalization.T("{0}必须位于 Assets/ 目录之内。", "{0} must be inside the Assets/ folder.", fieldLabel);
                return false;
            }

            string[] segments = folder.Split('/');
            for (int i = 0; i < segments.Length; i++)
            {
                if (string.IsNullOrEmpty(segments[i]) || segments[i] == "." || segments[i] == "..")
                {
                    error = ToolsHubLocalization.T(
                        "{0}包含非法路径段（禁止空段、. 或 ..）。",
                        "{0} contains invalid path segments (empty, '.', or '..' are not allowed).",
                        fieldLabel);
                    return false;
                }
            }

            normalizedFolder = folder;
            return true;
        }

        /// <summary>
        /// 在内存中构造脚手架脚本集合（纯函数，无磁盘副作用）。
        /// </summary>
        public static IReadOnlyList<GeneratedScriptFile> BuildScriptFiles(ProjectSetupOptions options)
        {
            if (!TryValidateOptions(options, out string folder, out string error))
            {
                throw new ArgumentException(error, nameof(options));
            }

            string projectName = options.ProjectName.Trim();
            string ns = options.RootNamespace.Trim();

            var files = new List<GeneratedScriptFile>
            {
                new GeneratedScriptFile
                {
                    FileName = $"{projectName}App.cs",
                    AssetRelativePath = $"{folder}/{projectName}App.cs",
                    Content = BuildAppTemplate(projectName, ns)
                },
                new GeneratedScriptFile
                {
                    FileName = $"{projectName}Bootstrap.cs",
                    AssetRelativePath = $"{folder}/{projectName}Bootstrap.cs",
                    Content = BuildBootstrapTemplate(
                        projectName,
                        ns,
                        options.UseHotUpdateTemplate,
                        options.IncludeHomePanel,
                        options.CreatePlayableScene)
                }
            };

            if (options.IncludeHomePanel)
            {
                files.Add(new GeneratedScriptFile
                {
                    FileName = $"{projectName}HomePanel.cs",
                    AssetRelativePath = $"{folder}/{projectName}HomePanel.cs",
                    Content = BuildHomePanelTemplate(projectName, ns)
                });
            }

            return files;
        }

        /// <summary>
        /// 将脚手架脚本写入指定 Unity 工程根目录，默认不覆盖已存在文件。
        /// </summary>
        public static ProjectSetupResult WriteToProject(
            ProjectSetupOptions options,
            string projectRootPath = null,
            bool refreshAssetDatabase = true)
        {
            var result = new ProjectSetupResult();
            if (!TryValidateOptions(options, out _, out string error))
            {
                result.Success = false;
                result.ErrorMessage = error;
                return result;
            }

            string root = string.IsNullOrWhiteSpace(projectRootPath)
                ? Directory.GetParent(Application.dataPath)?.FullName ?? Application.dataPath
                : projectRootPath;

            IReadOnlyList<GeneratedScriptFile> files = BuildScriptFiles(options);
            UTF8Encoding utf8WithoutBom = new UTF8Encoding(false);

            for (int i = 0; i < files.Count; i++)
            {
                GeneratedScriptFile file = files[i];
                string absolutePath = Path.GetFullPath(Path.Combine(root, file.AssetRelativePath.Replace('/', Path.DirectorySeparatorChar)));
                string normalizedRoot = Path.GetFullPath(root);
                if (!absolutePath.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase))
                {
                    result.Success = false;
                    result.ErrorMessage = ToolsHubLocalization.T("拒绝写入项目根目录以外的路径: {0}", "Refused to write outside the project root: {0}", file.AssetRelativePath);
                    return result;
                }

                string directory = Path.GetDirectoryName(absolutePath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                if (File.Exists(absolutePath) && !options.OverwriteExisting)
                {
                    result.SkippedFiles.Add(file.AssetRelativePath);
                    continue;
                }

                File.WriteAllText(absolutePath, file.Content, utf8WithoutBom);
                result.CreatedFiles.Add(file.AssetRelativePath);
            }

            if (refreshAssetDatabase && options.CreatePlayableScene && string.IsNullOrWhiteSpace(projectRootPath))
            {
                string sceneFolder = options.SceneOutputFolder.Trim().Replace('\\', '/').TrimEnd('/');
                string projectName = options.ProjectName.Trim();
                string ns = options.RootNamespace.Trim();
                string scenePath = $"{sceneFolder}/{projectName}Start.unity";

                SessionState.SetString(PendingScenePathKey, scenePath);
                SessionState.SetString(PendingBootstrapTypeKey, $"{ns}.{projectName}Bootstrap");
                SessionState.SetString(PendingProjectNameKey, projectName);
                result.SceneQueued = true;
                result.PendingScenePath = scenePath;
            }

            if (refreshAssetDatabase)
            {
                if (result.CreatedFiles.Count > 0)
                {
                    AssetDatabase.Refresh();
                }

                if (result.SceneQueued)
                {
                    EditorApplication.delayCall -= TryCompletePendingSceneCreation;
                    EditorApplication.delayCall += TryCompletePendingSceneCreation;
                }
            }

            result.Success = true;
            return result;
        }

        private static void TryCompletePendingSceneCreation()
        {
            string scenePath = SessionState.GetString(PendingScenePathKey, string.Empty);
            string bootstrapTypeName = SessionState.GetString(PendingBootstrapTypeKey, string.Empty);
            string projectName = SessionState.GetString(PendingProjectNameKey, "MyGame");
            if (string.IsNullOrWhiteSpace(scenePath) || string.IsNullOrWhiteSpace(bootstrapTypeName))
            {
                return;
            }

            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += TryCompletePendingSceneCreation;
                return;
            }

            Type bootstrapType = FindCompiledType(bootstrapTypeName);
            if (bootstrapType == null)
            {
                // 若脚本有编译错误，取消挂起避免无限重试。
                ClearPendingSceneState();
                Debug.LogWarning($"[ProjectSetup] 未找到已编译的启动类型 {bootstrapTypeName}，已跳过自动建场景。请检查 Console 编译状态。");
                return;
            }

            ClearPendingSceneState();

            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName ?? Application.dataPath;
            string absoluteScenePath = Path.Combine(projectRoot, scenePath.Replace('/', Path.DirectorySeparatorChar));
            string sceneDir = Path.GetDirectoryName(absoluteScenePath);
            if (!string.IsNullOrEmpty(sceneDir) && !Directory.Exists(sceneDir))
            {
                Directory.CreateDirectory(sceneDir);
            }

            Scene newScene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var bootstrapGo = new GameObject($"{projectName}Bootstrap");
            bootstrapGo.AddComponent(bootstrapType);
            Selection.activeGameObject = bootstrapGo;

            EditorSceneManager.SaveScene(newScene, scenePath);
            AssetDatabase.Refresh();
            Debug.Log($"[ProjectSetup] 已创建并打开可直接运行的启动场景：{scenePath}。现在直接点击 Play 即可体验 MSV 闭环！");
        }

        private static Type FindCompiledType(string fullName)
        {
            return AppDomain.CurrentDomain.GetAssemblies()
                .Select(assembly => assembly.GetType(fullName, false))
                .FirstOrDefault(type => type != null);
        }

        private static void ClearPendingSceneState()
        {
            SessionState.EraseString(PendingScenePathKey);
            SessionState.EraseString(PendingBootstrapTypeKey);
            SessionState.EraseString(PendingProjectNameKey);
        }

        private static string BuildAppTemplate(string projectName, string ns)
        {
            return $@"using StellarFramework;
using StellarFramework.Bindable;

namespace {ns}
{{
    /// <summary>
    /// 只读状态契约：View / UI 仅允许依赖此接口读取状态，禁止直接修改 Model。
    /// </summary>
    public interface IReadOnly{projectName}Model : IReadOnlyModel
    {{
        IReadOnlyBindableProperty<int> CoinCount {{ get; }}
    }}

    /// <summary>
    /// 可写业务状态：仅由 Service 持有并驱动修改。
    /// </summary>
    public sealed class {projectName}Model : AbstractModel, IReadOnly{projectName}Model
    {{
        private readonly BindableProperty<int> _coinCount = new BindableProperty<int>(0);
        public IReadOnlyBindableProperty<int> CoinCount => _coinCount;

        public void SetCoins(int amount)
        {{
            _coinCount.Value = amount < 0 ? 0 : amount;
        }}
    }}

    /// <summary>
    /// 核心业务服务：承载所有写操作与规则校验。
    /// </summary>
    public sealed class {projectName}Service : AbstractService
    {{
        private {projectName}Model _model;

        public override void Init()
        {{
            _model = GetModel<{projectName}Model>();
        }}

        public void AddCoins(int delta)
        {{
            if (delta <= 0)
            {{
                return;
            }}

            _model.SetCoins(_model.CoinCount.Value + delta);
        }}

        public void ResetCoins()
        {{
            _model.SetCoins(0);
        }}
    }}

    /// <summary>
    /// 游戏 MSV 架构容器入口。
    /// RegisterModel 会自动提取该 Model 实现的所有 IReadOnlyModel 子接口供 View 只读查询。
    /// </summary>
    public sealed class {projectName}App : Architecture<{projectName}App>
    {{
        protected override void InitModules()
        {{
            RegisterModel(new {projectName}Model());
            RegisterService(new {projectName}Service());
        }}
    }}
}}
";
        }

        private static string BuildBootstrapTemplate(
            string projectName,
            string ns,
            bool useHotUpdateTemplate,
            bool includeHomePanel,
            bool createPlayableScene)
        {
            string hotUpdateSnippet = useHotUpdateTemplate
                ? @"
            // 商业热更管线接入点（顺序不可颠倒）：
            // 1. 若使用 YooAsset 内容热更：先通过 IResContentUpdateProvider 完成版本检查与补丁下载。
            // 2. 若使用 HybridCLR 代码热更：再通过 ResKit.CodeUpdate.HybridCLR 的 IResCodeUpdateProvider 加载热更程序集。
            // 3. 如需接入鉴权接口，可在此或 OnConfigureServices 配置 HttpKit.BaseUrl 与 IHttpInterceptor。
            yield break;"
                : @"
            // 本地 / 标准项目可直接跳过远端热更，或在此预加载首屏关键资源：
            yield break;";

            string playableOverlay = createPlayableScene
                ? $@"
        private int _displayCoins;
        private StellarFramework.Event.IUnRegister _coinSub;

        private void BindStarterOverlay()
        {{
            IReadOnly{projectName}Model model = {projectName}App.Interface.GetReadOnlyModel<IReadOnly{projectName}Model>();
            if (model != null)
            {{
                _coinSub = model.CoinCount.RegisterWithInitValue(value => _displayCoins = value);
            }}
        }}

        protected override void OnShutdown()
        {{
            _coinSub?.UnRegister();
            _coinSub = null;
        }}

        private void OnGUI()
        {{
            if (State != StellarBootstrapState.Running)
            {{
                return;
            }}

            GUILayout.BeginArea(new Rect(24, 24, 340, 170), ""{projectName} · StellarFramework 2.0 最小闭环"", GUI.skin.window);
            GUILayout.Space(6);
            GUILayout.Label($""启动状态: {{State}}   |   当前金币 (IReadOnlyModel): {{_displayCoins}}"");
            GUILayout.Space(10);
            if (GUILayout.Button(""+10 金币（调用 Service 修改 Model）"", GUILayout.Height(34)))
            {{
                {projectName}App.Interface.GetService<{projectName}Service>()?.AddCoins(10);
            }}
            GUILayout.Space(6);
            if (GUILayout.Button(""重置金币"", GUILayout.Height(28)))
            {{
                {projectName}App.Interface.GetService<{projectName}Service>()?.ResetCoins();
            }}
            GUILayout.EndArea();
        }}"
                : string.Empty;

            string launchSnippet = createPlayableScene
                ? @"
            BindStarterOverlay();
            Debug.Log(""[Bootstrap] StellarFramework 2.0 五阶段启动完成，屏幕左上角可直接交互体验 MSV 单向数据流。"");
            yield break;"
                : includeHomePanel
                    ? $@"
            // 将 UIRoot 与 {projectName}HomePanel 预制体准备好后，通过 UIKit 统一打开首屏：
            // UIKit.Open<{projectName}HomePanel>();
            yield break;"
                    : @"
            // 在此打开你的首屏 UI 或切换主场景：
            yield break;";

            return $@"using System;
using System.Collections;
using StellarFramework;
using UnityEngine;

namespace {ns}
{{
    /// <summary>
    /// {projectName} 统一启动入口：挂载到启动场景的唯一常驻物体上即可自动按 5 个阶段有序完成框架引导。
    /// </summary>
    public sealed class {projectName}Bootstrap : StellarBootstrapBase
    {{
        protected override void OnConfigureLogging()
        {{
            // 需要真机落盘日志时按需启用：
            // LogKit.EnableFileLogging();
        }}

        protected override void OnConfigureServices()
        {{
            // 在此集中配置基础 Kit（ResKit / SaveKit / SettingsKit / AudioKit / HttpKit）：
            // SettingsKit.QuickStart();
            // SaveKit.RegisterSimple(""player"", () => new PlayerSaveData(), data => {{ }});
        }}

        protected override IEnumerator OnInitializeResources()
        {{{hotUpdateSnippet}
        }}

        protected override IDisposable OnCreateAndInitArchitecture()
        {{
            {projectName}App app = {projectName}App.Interface;
            app.Init();
            return app;
        }}

        protected override IEnumerator OnGameReady()
        {{{launchSnippet}
        }}

        protected override void OnBootstrapFailed(string stageName, Exception exception)
        {{
            Debug.LogError($""[{projectName}Bootstrap] 启动失败于阶段 {{stageName}}: {{exception}}"");
        }}{playableOverlay}
    }}
}}
";
        }

        private static string BuildHomePanelTemplate(string projectName, string ns)
        {
            return $@"using StellarFramework;
using StellarFramework.Event;
using StellarFramework.UI;
using UnityEngine;

namespace {ns}
{{
    /// <summary>
    /// 遵循 StellarFramework 2.0 黄金路径的首屏面板示例：
    /// 继承 StellarUIPanel 即可同时具备 UIKit 生命周期与 MSV 只读自动绑定/防泄漏清理能力。
    /// </summary>
    public sealed class {projectName}HomePanel : StellarUIPanel
    {{
        private IReadOnly{projectName}Model _model;
        private {projectName}Service _service;

        public override IReadOnlyArchitecture Architecture => {projectName}App.Interface;

        public override void OnBind()
        {{
            _model = this.GetReadOnlyModel<IReadOnly{projectName}Model>();
            _service = this.GetService<{projectName}Service>();

            IUnRegister subscription = _model.CoinCount.RegisterWithInitValue(OnCoinChanged);
            RegisterCleanup(subscription.UnRegister);
        }}

        public override void OnUnbind()
        {{
        }}

        public void OnClickClaimBonus()
        {{
            _service?.AddCoins(10);
        }}

        private void OnCoinChanged(int currentCoins)
        {{
            // 在此更新 UI 文本或视图表现
            Debug.Log($""[{projectName}HomePanel] CoinCount = {{currentCoins}}"");
        }}
    }}
}}
";
        }
    }

    /// <summary>
    /// ToolsHub 新项目一键脚手架模块（已合并嵌入 QuickStartHubModule 的「新项目向导」页签，避免侧边栏重复入口）。
    /// </summary>
    public sealed class ProjectSetupHubModule : ToolModule
    {
        private static Color CardBg => EditorGUIUtility.isProSkin ? new Color(0.16f, 0.17f, 0.20f) : new Color(0.96f, 0.97f, 0.98f);
        private static Color CardBorder => EditorGUIUtility.isProSkin ? new Color(0.24f, 0.26f, 0.31f) : new Color(0.80f, 0.82f, 0.85f);
        private static Color TextPrimary => EditorGUIUtility.isProSkin ? new Color(0.93f, 0.94f, 0.96f) : new Color(0.12f, 0.13f, 0.16f);
        private static Color TextMuted => EditorGUIUtility.isProSkin ? new Color(0.68f, 0.71f, 0.77f) : new Color(0.38f, 0.41f, 0.46f);

        private readonly ProjectSetupOptions _options = new ProjectSetupOptions();
        private Label _statusLabel;
        private Label _previewLabel;

        public override string Icon => "d_CreateAddNew";
        public override string Description => L(
            "一键生成符合 2.0 黄金路径的 Architecture + Bootstrap + HomePanel 起步代码与可直接点 Play 的演示场景。",
            "Generate 2.0 golden-path Architecture + Bootstrap + HomePanel starter scripts and a ready-to-play demo scene in one click.");

        public override void OnGUI()
        {
        }

        public override VisualElement CreateView()
        {
            var root = new ScrollView
            {
                style =
                {
                    flexGrow = 1f,
                    paddingLeft = 16,
                    paddingRight = 16,
                    paddingTop = 14,
                    paddingBottom = 16
                }
            };

            VisualElement introCard = CreateCard();
            introCard.Add(CreateHeading(L("30 秒无痛启动一个新项目", "Start a New Project in 30 Seconds")));
            introCard.Add(CreateBody(L(
                "填写项目名与输出目录，点击下方按钮即可自动生成标准 MSV 架构与 5 阶段启动脚本；" +
                "勾选「自动创建可运行演示场景」后，脚本编译完会自动打开场景，直接点 Play 即可体验交互闭环。",
                "Enter a project name and output folders, then click Generate to create a standard MSV architecture and 5-stage bootstrap script. " +
                "With \"Auto-create playable demo scene\" enabled, the scene will be created and opened automatically after scripts compile — just press Play.")));
            root.Add(introCard);

            VisualElement formCard = CreateCard();
            formCard.Add(CreateHeading(L("基础配置", "Basic Configuration")));

            var projectNameField = new TextField(L("项目名称 (ProjectName)", "Project Name")) { value = _options.ProjectName };
            projectNameField.RegisterValueChangedCallback(evt =>
            {
                _options.ProjectName = evt.newValue;
                RefreshPreview();
            });
            formCard.Add(projectNameField);

            var namespaceField = new TextField(L("命名空间 (Namespace)", "Root Namespace")) { value = _options.RootNamespace };
            namespaceField.RegisterValueChangedCallback(evt =>
            {
                _options.RootNamespace = evt.newValue;
                RefreshPreview();
            });
            formCard.Add(namespaceField);

            var folderField = new TextField(L("脚本输出目录 (Assets/...)", "Script Output Folder (Assets/...)")) { value = _options.OutputFolder };
            folderField.RegisterValueChangedCallback(evt =>
            {
                _options.OutputFolder = evt.newValue;
                RefreshPreview();
            });
            formCard.Add(folderField);

            var sceneFolderField = new TextField(L("启动场景目录 (Assets/...)", "Start Scene Folder (Assets/...)")) { value = _options.SceneOutputFolder };
            sceneFolderField.RegisterValueChangedCallback(evt =>
            {
                _options.SceneOutputFolder = evt.newValue;
                RefreshPreview();
            });
            formCard.Add(sceneFolderField);

            var playableToggle = new Toggle(L("自动创建并打开可直接点 Play 的演示场景（推荐）", "Auto-create and open a playable demo scene (Recommended)")) { value = _options.CreatePlayableScene };
            playableToggle.style.marginTop = 8;
            playableToggle.RegisterValueChangedCallback(evt =>
            {
                _options.CreatePlayableScene = evt.newValue;
                RefreshPreview();
            });
            formCard.Add(playableToggle);

            var includePanelToggle = new Toggle(L("同时生成 StellarUIPanel 首屏面板模板", "Also generate StellarUIPanel home panel template")) { value = _options.IncludeHomePanel };
            includePanelToggle.RegisterValueChangedCallback(evt =>
            {
                _options.IncludeHomePanel = evt.newValue;
                RefreshPreview();
            });
            formCard.Add(includePanelToggle);

            var hotUpdateToggle = new Toggle(L("启用热更项目模板注释 (YooAsset + HybridCLR)", "Include hot-update template comments (YooAsset + HybridCLR)")) { value = _options.UseHotUpdateTemplate };
            hotUpdateToggle.RegisterValueChangedCallback(evt =>
            {
                _options.UseHotUpdateTemplate = evt.newValue;
                RefreshPreview();
            });
            formCard.Add(hotUpdateToggle);

            var overwriteToggle = new Toggle(L("覆盖已存在的同名文件", "Overwrite existing files with the same name")) { value = _options.OverwriteExisting };
            overwriteToggle.RegisterValueChangedCallback(evt => _options.OverwriteExisting = evt.newValue);
            formCard.Add(overwriteToggle);
            root.Add(formCard);

            VisualElement actionCard = CreateCard();
            actionCard.Add(CreateHeading(L("输出预览与生成", "Output Preview & Generation")));

            _previewLabel = new Label
            {
                style =
                {
                    marginTop = 4,
                    marginBottom = 10,
                    whiteSpace = WhiteSpace.Normal,
                    color = TextMuted,
                    fontSize = 11
                }
            };
            actionCard.Add(_previewLabel);

            var generateButton = new Button(OnClickGenerate)
            {
                text = L("一键生成新项目骨架", "Generate Project Scaffold"),
                style =
                {
                    height = 36,
                    unityFontStyleAndWeight = FontStyle.Bold,
                    marginBottom = 8
                }
            };
            actionCard.Add(generateButton);

            _statusLabel = new Label
            {
                style =
                {
                    whiteSpace = WhiteSpace.Normal,
                    color = new Color(0.65f, 0.92f, 0.72f),
                    fontSize = 11
                }
            };
            actionCard.Add(_statusLabel);
            root.Add(actionCard);

            RefreshPreview();
            return root;
        }

        private void RefreshPreview()
        {
            if (_previewLabel == null)
            {
                return;
            }

            if (!ProjectSetupScaffolder.TryValidateOptions(_options, out string folder, out string error))
            {
                _previewLabel.text = L("配置提示: {0}", "Configuration Error: {0}", error);
                _previewLabel.style.color = new Color(1.0f, 0.62f, 0.56f);
                return;
            }

            string projectName = _options.ProjectName.Trim();
            string sceneFolder = _options.SceneOutputFolder.Trim().Replace('\\', '/').TrimEnd('/');
            var sb = new StringBuilder();
            sb.AppendLine(L("将生成以下文件：", "Files to be generated:"));
            sb.AppendLine($"• {folder}/{projectName}App.cs");
            sb.AppendLine($"• {folder}/{projectName}Bootstrap.cs");
            if (_options.IncludeHomePanel)
            {
                sb.AppendLine($"• {folder}/{projectName}HomePanel.cs");
            }

            if (_options.CreatePlayableScene)
            {
                sb.AppendLine(L(
                    "• {0}/{1}Start.unity（脚本编译完成后自动装配并打开，点 Play 即可运行）",
                    "• {0}/{1}Start.unity (auto-created and opened after compile; press Play to run)",
                    sceneFolder, projectName));
            }

            _previewLabel.text = sb.ToString().TrimEnd();
            _previewLabel.style.color = TextMuted;
        }

        private void OnClickGenerate()
        {
            ProjectSetupResult result = ProjectSetupScaffolder.WriteToProject(_options);
            if (!result.Success)
            {
                _statusLabel.style.color = new Color(1.0f, 0.55f, 0.50f);
                _statusLabel.text = L("生成失败: {0}", "Generation failed: {0}", result.ErrorMessage);
                return;
            }

            var sb = new StringBuilder();
            sb.AppendLine(L("生成完成：新建 {0} 个，跳过 {1} 个。", "Done: {0} created, {1} skipped.", result.CreatedFiles.Count, result.SkippedFiles.Count));
            for (int i = 0; i < result.CreatedFiles.Count; i++)
            {
                sb.AppendLine(L("[已创建] {0}", "[Created] {0}", result.CreatedFiles[i]));
            }

            for (int i = 0; i < result.SkippedFiles.Count; i++)
            {
                sb.AppendLine(L("[已跳过] {0}", "[Skipped] {0}", result.SkippedFiles[i]));
            }

            if (result.SceneQueued)
            {
                sb.AppendLine(L(
                    "[自动装配] 编译完成后将自动创建并打开 {0}，随后直接点击 Play 即可体验！",
                    "[Auto Setup] {0} will be created and opened after script compilation — press Play to try it!",
                    result.PendingScenePath));
            }

            _statusLabel.style.color = new Color(0.65f, 0.92f, 0.72f);
            _statusLabel.text = sb.ToString().TrimEnd();
        }

        private static VisualElement CreateCard()
        {
            return new VisualElement
            {
                style =
                {
                    backgroundColor = CardBg,
                    borderTopColor = CardBorder,
                    borderRightColor = CardBorder,
                    borderBottomColor = CardBorder,
                    borderLeftColor = CardBorder,
                    borderTopWidth = 1,
                    borderRightWidth = 1,
                    borderBottomWidth = 1,
                    borderLeftWidth = 1,
                    borderTopLeftRadius = 8,
                    borderTopRightRadius = 8,
                    borderBottomLeftRadius = 8,
                    borderBottomRightRadius = 8,
                    paddingLeft = 14,
                    paddingRight = 14,
                    paddingTop = 12,
                    paddingBottom = 12,
                    marginBottom = 12
                }
            };
        }

        private static Label CreateHeading(string text)
        {
            return new Label(text)
            {
                style =
                {
                    unityFontStyleAndWeight = FontStyle.Bold,
                    fontSize = 13,
                    color = TextPrimary,
                    marginBottom = 6
                }
            };
        }

        private static Label CreateBody(string text)
        {
            return new Label(text)
            {
                style =
                {
                    whiteSpace = WhiteSpace.Normal,
                    color = TextMuted,
                    fontSize = 11
                }
            };
        }
    }
}
#endif
