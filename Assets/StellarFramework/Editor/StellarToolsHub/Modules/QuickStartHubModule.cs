#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace StellarFramework.Editor.Modules
{
    public enum QuickStartActionKind
    {
        OpenScene,
        OpenDoc,
        ValidateEnvironment,
        OpenModule
    }

    [Serializable]
    public sealed class QuickStartEntry
    {
        public string Title;
        public string TitleEn;
        public string Description;
        public QuickStartActionKind ActionKind;
        public string TargetPath;
        public string Group;
        public int Order;
    }

    public static class FrameworkQuickStartCatalog
    {
        public const string FrameworkDemoScenePath =
            "Assets/StellarFramework/Samples/TankArena/Scene/FrameworkDemo.unity";

        public const string QuickStartDocPath = "Assets/StellarFramework/FrameworkDoc/00-Overview/快速开始.md";
        public const string FrameworkDocIndexPath = "Assets/StellarFramework/FrameworkDoc/README.md";
        public const string UIKitGuidePath =
            "Assets/StellarFramework/FrameworkDoc/02-Kits/UIKit/UIKit-界面系统-说明文档-Guide.md";
        public const string ResKitGuidePath =
            "Assets/StellarFramework/FrameworkDoc/02-Kits/Reskit/ResKit-统一资源-说明文档-Guide.md";
        public const string HybridCLRGuidePath =
            "Assets/StellarFramework/FrameworkDoc/02-Kits/Reskit/CodeUpdate/HybridCLR/ResKit-CodeUpdate-HybridCLR-说明文档-Guide.md";

        public const string ProjectSetupModuleKey = "ProjectSetup";
        public const string DocumentationModuleKey = "Documentation";

        public static IReadOnlyList<QuickStartEntry> BuildDefaultEntries()
        {
            return new[]
            {
                new QuickStartEntry
                {
                    Title = ToolsHubLocalization.T("0. 一键生成新项目骨架 (New Game Setup)", "0. Generate New Project Scaffold (New Game Setup)"),
                    Description = ToolsHubLocalization.T(
                        "30 秒生成符合 2.0 黄金路径的 Architecture + StellarBootstrapBase + StellarUIPanel 起步代码，直接开始业务开发。",
                        "Generate 2.0 golden-path Architecture + StellarBootstrapBase + StellarUIPanel starter code in 30 seconds and start building."),
                    ActionKind = QuickStartActionKind.OpenModule,
                    TargetPath = ProjectSetupModuleKey,
                    Group = "30 分钟上手",
                    Order = -1
                },
                new QuickStartEntry
                {
                    Title = "1. 运行坦克大战 Framework Demo",
                    TitleEn = "1. Run Tank Arena Framework Demo",
                    Description = ToolsHubLocalization.T(
                        "体验战斗闭环，并在 SYSTEMS 面板查看配置、存档、状态机、事件、对象池、本地化、热更与屏幕适配。",
                        "Try the combat loop and inspect Config, Save, FSM, Events, Pool, Localization, Hot Update, and Screen Adaptation in the SYSTEMS panel."),
                    ActionKind = QuickStartActionKind.OpenScene,
                    TargetPath = FrameworkDemoScenePath,
                    Group = "30 分钟上手",
                    Order = 0
                },
                new QuickStartEntry
                {
                    Title = ToolsHubLocalization.T("2. 阅读快速开始", "2. Read Quick Start Guide"),
                    Description = ToolsHubLocalization.T(
                        "按业务需求选择 Kit，并通过 2.0 黄金路径最小代码片段快速接入。",
                        "Choose Kits for your project and integrate quickly using minimal 2.0 golden-path code snippets."),
                    ActionKind = QuickStartActionKind.OpenDoc,
                    TargetPath = QuickStartDocPath,
                    Group = "30 分钟上手",
                    Order = 1
                },
                new QuickStartEntry
                {
                    Title = ToolsHubLocalization.T("3. 打开内置文档中心 (Docs)", "3. Open Built-in Documentation Center (Docs)"),
                    Description = ToolsHubLocalization.T(
                        "在 Unity 内直接浏览当前工程已安装的全部 Kit 说明文档、源码文档与 ToolsHub 指南。",
                        "Browse all installed Kit guides, source docs, and ToolsHub manuals right inside Unity."),
                    ActionKind = QuickStartActionKind.OpenModule,
                    TargetPath = DocumentationModuleKey,
                    Group = "30 分钟上手",
                    Order = 2
                },
                new QuickStartEntry
                {
                    Title = ToolsHubLocalization.T("定位 FrameworkDoc 总索引", "Locate FrameworkDoc Master Index"),
                    Description = ToolsHubLocalization.T(
                        "查看完整 Kit / Adapter / ToolsHub 文档索引；各 Kit 不再维护独立 Sample 场景。",
                        "Open the complete Kit / Adapter / ToolsHub documentation index; individual Kits no longer maintain separate sample scenes."),
                    ActionKind = QuickStartActionKind.OpenDoc,
                    TargetPath = FrameworkDocIndexPath,
                    Group = "常用入口",
                    Order = 9
                },
                new QuickStartEntry
                {
                    Title = ToolsHubLocalization.T("环境检查", "Environment Check"),
                    Description = ToolsHubLocalization.T(
                        "按当前工程实际安装的 Kit 检查运行配置、AI Skills 与可选后端状态。",
                        "Check runtime settings, AI Skills, and optional backend status based on the Kits installed in this project."),
                    ActionKind = QuickStartActionKind.ValidateEnvironment,
                    Group = "常用入口",
                    Order = 10
                },
                new QuickStartEntry
                {
                    Title = ToolsHubLocalization.T("快速开始", "Quick Start"),
                    Description = ToolsHubLocalization.T(
                        "打开快速开始文档，按业务场景复制模板跑通框架。",
                        "Open the Quick Start guide and copy scenario templates to get up and running."),
                    ActionKind = QuickStartActionKind.OpenDoc,
                    TargetPath = QuickStartDocPath,
                    Group = "常用入口",
                    Order = 11
                },
                new QuickStartEntry
                {
                    Title = "UIKit Guide",
                    Description = ToolsHubLocalization.T(
                        "唯一 UI 门户、StellarUIPanel、多实例弹窗、子视图与堆栈管理。",
                        "Single UI entry point, StellarUIPanel, multi-instance popups, sub-views, and stack management."),
                    ActionKind = QuickStartActionKind.OpenDoc,
                    TargetPath = UIKitGuidePath,
                    Group = "常用入口",
                    Order = 12
                },
                new QuickStartEntry
                {
                    Title = "ResKit Guide",
                    Description = ToolsHubLocalization.T(
                        "统一资源门户、ResScope 生命周期与后端选择规则。",
                        "Unified resource portal, ResScope lifecycle, and backend selection rules."),
                    ActionKind = QuickStartActionKind.OpenDoc,
                    TargetPath = ResKitGuidePath,
                    Group = "常用入口",
                    Order = 13
                },
                new QuickStartEntry
                {
                    Title = "ResKit Code Update Guide",
                    Description = ToolsHubLocalization.T(
                        "可选代码热更扩展：通过 ResKit 读取 Manifest、DLL 与 AOT metadata，再进入 HybridCLR 热更程序集。",
                        "Optional code hot-update extension: load Manifest, DLLs, and AOT metadata via ResKit, then enter HybridCLR hot-update assemblies."),
                    ActionKind = QuickStartActionKind.OpenDoc,
                    TargetPath = HybridCLRGuidePath,
                    Group = "常用入口",
                    Order = 14
                }
            };
        }
    }

    [StellarTool("Quick Start", "Start Here", -1000)]
    public sealed class QuickStartHubModule : ToolModule
    {
        private sealed class EnvironmentCheckResult
        {
            public string Name;
            public bool Passed;
            public string Details;
        }

        private readonly List<QuickStartEntry> _entries = new List<QuickStartEntry>();
        private readonly List<EnvironmentCheckResult> _checks = new List<EnvironmentCheckResult>();
        private readonly ProjectSetupHubModule _projectSetup = new ProjectSetupHubModule();
        private ToolsHubLanguage _cachedLanguage;
        private bool _showWelcomePortal = true;
        private bool _hasFrameworkDemo;
        private int _activeTab;
        private Button _quickStartTabBtn;
        private Button _projectSetupTabBtn;
        private VisualElement _quickStartPane;
        private VisualElement _projectSetupPane;
        private EditorApplication.CallbackFunction _pendingEnvironmentRefreshAction;

        public override string Icon => "d_UnityEditor.ConsoleWindow";
        public override string Description => L(
            "快速上手与新项目向导二合一：30 秒生成 2.0 骨架与演示场景、体验 Tank Arena、检查环境并直达框架文档。",
            "Quick Start & New Project Setup combined: scaffold a 2.0 starter & demo scene in 30s, try Tank Arena, run diagnostics, and browse docs.");

        public override VisualElement CreateView()
        {
            _projectSetup.Initialize(Window);

            bool dark = EditorGUIUtility.isProSkin;
            Color barBg = dark ? new Color(0.13f, 0.14f, 0.16f) : new Color(0.92f, 0.93f, 0.95f);
            Color border = dark ? new Color(0.24f, 0.26f, 0.31f) : new Color(0.80f, 0.82f, 0.85f);

            var root = new VisualElement { style = { flexGrow = 1f, flexDirection = FlexDirection.Column } };

            var tabBar = new VisualElement
            {
                style =
                {
                    flexShrink = 0f,
                    flexDirection = FlexDirection.Row,
                    alignItems = Align.Center,
                    paddingLeft = 14,
                    paddingRight = 14,
                    paddingTop = 8,
                    paddingBottom = 8,
                    backgroundColor = barBg,
                    borderBottomColor = border,
                    borderBottomWidth = 1
                }
            };

            _quickStartTabBtn = new Button(() => SwitchTab(0))
            {
                text = L("快速开始 (Quick Start)", "Quick Start"),
                style = { height = 28, paddingLeft = 14, paddingRight = 14, marginRight = 8, borderTopLeftRadius = 6, borderTopRightRadius = 6, borderBottomLeftRadius = 6, borderBottomRightRadius = 6 }
            };
            _projectSetupTabBtn = new Button(() => SwitchTab(1))
            {
                text = L("新项目向导 (New Game Setup)", "New Project Setup"),
                style = { height = 28, paddingLeft = 14, paddingRight = 14, borderTopLeftRadius = 6, borderTopRightRadius = 6, borderBottomLeftRadius = 6, borderBottomRightRadius = 6 }
            };
            tabBar.Add(_quickStartTabBtn);
            tabBar.Add(_projectSetupTabBtn);
            root.Add(tabBar);

            var scroll = new ScrollView { style = { flexGrow = 1f } };
            var imgui = new IMGUIContainer(() =>
            {
                Window?.EnsureLegacyStyles();
                OnGUI();
            })
            {
                style = { flexGrow = 1f, paddingLeft = 16, paddingRight = 16, paddingTop = 14, paddingBottom = 16 }
            };
            scroll.Add(imgui);
            _quickStartPane = scroll;

            _projectSetupPane = _projectSetup.CreateView();
            _projectSetupPane.style.flexGrow = 1f;

            root.Add(_quickStartPane);
            root.Add(_projectSetupPane);

            ApplyTabVisuals();
            return root;
        }

        public void SwitchTab(int tabIndex)
        {
            _activeTab = tabIndex == 1 ? 1 : 0;
            ApplyTabVisuals();
        }

        private void ApplyTabVisuals()
        {
            if (_quickStartPane == null || _projectSetupPane == null) return;
            bool isSetup = _activeTab == 1;
            _quickStartPane.style.display = isSetup ? DisplayStyle.None : DisplayStyle.Flex;
            _projectSetupPane.style.display = isSetup ? DisplayStyle.Flex : DisplayStyle.None;

            bool dark = EditorGUIUtility.isProSkin;
            Color accent = dark ? new Color(0.36f, 0.61f, 1.00f) : new Color(0.15f, 0.39f, 0.85f);
            Color idleBg = dark ? new Color(0.19f, 0.20f, 0.24f) : new Color(0.86f, 0.88f, 0.91f);
            Color idleText = dark ? new Color(0.75f, 0.78f, 0.84f) : new Color(0.22f, 0.25f, 0.30f);

            StyleTabButton(_quickStartTabBtn, !isSetup, accent, idleBg, idleText);
            StyleTabButton(_projectSetupTabBtn, isSetup, accent, idleBg, idleText);
        }

        private static void StyleTabButton(Button btn, bool active, Color accent, Color idleBg, Color idleText)
        {
            if (btn == null) return;
            btn.style.backgroundColor = active ? accent : idleBg;
            btn.style.color = active ? Color.white : idleText;
            btn.style.unityFontStyleAndWeight = active ? FontStyle.Bold : FontStyle.Normal;
        }

        public override void OnEnable()
        {
            _cachedLanguage = ToolsHubLocalization.Current;
            _entries.Clear();
            _entries.AddRange(FrameworkQuickStartCatalog.BuildDefaultEntries().OrderBy(entry => entry.Order));
            _checks.Clear();
            _hasFrameworkDemo = !string.IsNullOrEmpty(ResolveSceneAssetPath(FrameworkQuickStartCatalog.FrameworkDemoScenePath));
            _showWelcomePortal = true;
        }

        public override void OnDisable()
        {
            if (_pendingEnvironmentRefreshAction != null)
            {
                EditorApplication.delayCall -= _pendingEnvironmentRefreshAction;
                _pendingEnvironmentRefreshAction = null;
            }
        }

        public override void OnGUI()
        {
            if (_cachedLanguage != ToolsHubLocalization.Current)
            {
                _cachedLanguage = ToolsHubLocalization.Current;
                _entries.Clear();
                _entries.AddRange(FrameworkQuickStartCatalog.BuildDefaultEntries().OrderBy(entry => entry.Order));
                if (_checks.Count > 0)
                {
                    RefreshEnvironmentChecks();
                }
            }

            if (_showWelcomePortal)
            {
                DrawWelcomePortal();
                return;
            }

            using (new GUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(L("返回欢迎页", "Back to Welcome"), GUILayout.Width(130), GUILayout.Height(24)))
                {
                    _showWelcomePortal = true;
                    GUI.FocusControl(null);
                    return;
                }
            }

            Section(L("快速上手", "Quick Start"));
            DrawGroupedEntries("30 分钟上手");

            Section(L("2.0 黄金路径速览", "2.0 Golden Path Overview"));
            EditorGUILayout.HelpBox(L(
                "启动编排：继承 StellarBootstrapBase，按 5 阶段有序初始化并自动销毁 Architecture<T>\n" +
                "架构边界：Model 仅暴露 IReadOnlyModel / IReadOnlyBindable* 给 View，所有写操作归 Service\n" +
                "UI 面板：优先继承 StellarUIPanel（自动 OnBind/OnUnbind + RegisterCleanup 防泄漏）\n" +
                "资源管理：业务统一走 ResKit / ResScope（Resources 本地、Addressables 常规、YooAsset 内容热更、HybridCLR 代码热更）\n" +
                "高频服务：SaveKit.RegisterSimple / SettingsKit.QuickStart / PoolKit.Spawn / LogKit.EnableFileLogging",
                "Bootstrap: Inherit StellarBootstrapBase for 5-stage ordered init and automatic Architecture<T> disposal\n" +
                "Boundaries: Models expose only IReadOnlyModel / IReadOnlyBindable* to Views; all writes belong in Services\n" +
                "UI Panels: Inherit StellarUIPanel (automatic OnBind/OnUnbind + RegisterCleanup to prevent leaks)\n" +
                "Resources: Route all loading via ResKit / ResScope (Resources, Addressables, YooAsset content update, HybridCLR code update)\n" +
                "Core Services: SaveKit.RegisterSimple / SettingsKit.QuickStart / PoolKit.Spawn / LogKit.EnableFileLogging"),
                MessageType.Info);

            Section(L("当前工程环境检查", "Environment Diagnostics"));
            DrawEnvironmentChecks();

            Section(L("当前工程可用文档与入口", "Available Docs & Shortcuts"));
            DrawGroupedEntries("常用入口");
        }

        private void DrawWelcomePortal()
        {
            GUILayout.FlexibleSpace();

            using (new GUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                using (new GUILayout.VerticalScope(EditorStyles.helpBox, GUILayout.MaxWidth(640), GUILayout.ExpandWidth(true)))
                {
                    GUIStyle titleStyle = new GUIStyle(EditorStyles.boldLabel)
                    {
                        fontSize = 22,
                        alignment = TextAnchor.MiddleCenter,
                        wordWrap = true
                    };
                    GUIStyle bodyStyle = new GUIStyle(EditorStyles.wordWrappedLabel)
                    {
                        fontSize = 12,
                        alignment = TextAnchor.MiddleCenter
                    };

                    GUILayout.Space(16f);
                    GUILayout.Label(L("欢迎使用 StellarFramework", "Welcome to StellarFramework"), titleStyle);
                    GUILayout.Space(10f);
                    GUILayout.Label(
                        _hasFrameworkDemo
                            ? L("当前为包含完整案例的框架工程：可先运行坦克大战 Framework Demo 体验 Kits 协作，也可直接用「新项目向导」生成 2.0 起步骨架。",
                                "This project includes the full Framework Demo: run Tank Arena to see Kits working together, or use New Project Setup to generate a 2.0 starter scaffold.")
                            : L("StellarFramework 2.0 已就绪！可点击下方「一键生成新项目骨架」30 秒创建可运行的 MSV + Bootstrap + UIPanel 起步项目，或进入上手页查看已安装模块与文档。",
                                "StellarFramework 2.0 is ready! Click \"Generate Project Scaffold\" below to create a runnable MSV + Bootstrap + UIPanel starter in 30 seconds, or open the guide to inspect installed modules and docs."),
                        bodyStyle);
                    GUILayout.Space(16f);

                    using (new GUILayout.HorizontalScope())
                    {
                        GUILayout.FlexibleSpace();
                        if (PrimaryButton(L("一键生成新项目骨架", "Generate Project Scaffold"), GUILayout.Width(210), GUILayout.Height(42)))
                        {
                            SwitchTab(1);
                            GUI.FocusControl(null);
                            return;
                        }

                        GUILayout.Space(12f);
                        if (PrimaryButton(L("进入 30 分钟上手", "Start 30-Min Guide"), GUILayout.Width(210), GUILayout.Height(42)))
                        {
                            _showWelcomePortal = false;
                            GUI.FocusControl(null);
                        }

                        GUILayout.FlexibleSpace();
                    }

                    GUILayout.Space(12f);
                    EditorGUILayout.HelpBox(
                        _hasFrameworkDemo
                            ? L("建议顺序：运行 Framework Demo -> 使用新项目向导 -> 在文档中心按需查阅 Kit Guide。",
                                "Recommended flow: Run Framework Demo -> Use New Project Setup -> Read Kit Guides in Documentation.")
                            : L("建议顺序：新项目向导生成骨架 -> 在场景挂载 Bootstrap 运行 -> 在文档中心查阅当前已安装 Kit 的 Guide。",
                                "Recommended flow: Generate scaffold in New Project Setup -> Attach Bootstrap in scene & Play -> Read installed Kit Guides in Documentation."),
                        MessageType.Info);
                    GUILayout.Space(8f);
                }

                GUILayout.FlexibleSpace();
            }

            GUILayout.FlexibleSpace();
        }

        private void DrawGroupedEntries(string group)
        {
            int renderedCount = 0;
            foreach (QuickStartEntry entry in _entries.Where(item => string.Equals(item.Group, group, StringComparison.Ordinal)))
            {
                bool targetMissing = false;
                if (entry.ActionKind == QuickStartActionKind.OpenScene)
                {
                    targetMissing = string.IsNullOrEmpty(ResolveSceneAssetPath(entry.TargetPath));
                }
                else if (entry.ActionKind == QuickStartActionKind.OpenDoc)
                {
                    targetMissing = !File.Exists(ToAbsoluteProjectPath(entry.TargetPath));
                }
                if (targetMissing)
                {
                    // 消费工程按需导入 Kit，未安装的 Sample 或可选 Kit 文档安静隐藏，避免满屏“入口缺失”误导新人。
                    continue;
                }

                renderedCount++;
                using (new GUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    string displayTitle = string.IsNullOrEmpty(entry.TitleEn) ? entry.Title : L(entry.Title, entry.TitleEn);
                    GUILayout.Label(displayTitle, EditorStyles.boldLabel);
                    GUILayout.Label(entry.Description, EditorStyles.wordWrappedMiniLabel);
                    GUILayout.Space(4f);

                    if (PrimaryButton(GetActionLabel(entry.ActionKind), GUILayout.Height(28)))
                    {
                        ExecuteEntry(entry);
                    }
                }
            }

            if (renderedCount == 0)
            {
                EditorGUILayout.HelpBox(
                    L("当前分组暂无额外本地文件入口，可点击「文档中心 (Docs)」浏览工程内所有文档。",
                      "No additional local file shortcuts in this group. Open Documentation (Docs) to browse all project docs."),
                    MessageType.Info);
            }
        }

        private void DrawEnvironmentChecks()
        {
            if (PrimaryButton(L("刷新环境检查", "Refresh Environment Check"), GUILayout.Height(28)))
            {
                QueueEnvironmentCheckRefresh();
            }

            GUILayout.Space(6f);

            if (_checks.Count == 0)
            {
                EditorGUILayout.HelpBox(
                    L("点击“刷新环境检查”，即可按当前工程实际安装的 Kits 执行只读体检（不会创建或修改任何资产）。",
                      "Click \"Refresh Environment Check\" to run a read-only diagnostic for installed Kits (no assets will be created or modified)."),
                    MessageType.Info);
                return;
            }

            foreach (EnvironmentCheckResult check in _checks)
            {
                MessageType messageType = check.Passed ? MessageType.Info : MessageType.Warning;
                string status = check.Passed ? L("就绪", "Ready") : L("待配置", "Needs Setup");
                EditorGUILayout.HelpBox($"[{status}] {check.Name}\n{check.Details}", messageType);
            }
        }

        private void ExecuteEntry(QuickStartEntry entry)
        {
            switch (entry.ActionKind)
            {
                case QuickStartActionKind.OpenModule:
                    if (string.Equals(entry.TargetPath, FrameworkQuickStartCatalog.ProjectSetupModuleKey, StringComparison.Ordinal))
                    {
                        SwitchTab(1);
                    }
                    else if (string.Equals(entry.TargetPath, FrameworkQuickStartCatalog.DocumentationModuleKey, StringComparison.Ordinal))
                    {
                        StellarFrameworkTools.OpenModule<DocumentationHubModule>();
                    }
                    return;

                case QuickStartActionKind.OpenScene:
                    if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    {
                        return;
                    }

                    string resolvedScenePath = ResolveSceneAssetPath(entry.TargetPath);
                    if (string.IsNullOrEmpty(resolvedScenePath))
                    {
                        Debug.LogError($"[QuickStart] 找不到场景: {entry.TargetPath}（如通过 UPM 安装，请先在 Package Manager -> StellarFramework -> Samples 导入 Tank Arena）");
                        return;
                    }

                    EditorSceneManager.OpenScene(resolvedScenePath, OpenSceneMode.Single);
                    return;

                case QuickStartActionKind.OpenDoc:
                    string resolvedDocPath = StellarFrameworkPathUtility.ResolveAssetPath(entry.TargetPath);
                    UnityEngine.Object docAsset = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(resolvedDocPath);
                    if (docAsset == null)
                    {
                        Debug.LogError($"[QuickStart] 找不到文档: {resolvedDocPath}");
                        return;
                    }

                    Selection.activeObject = docAsset;
                    EditorGUIUtility.PingObject(docAsset);
                    return;

                case QuickStartActionKind.ValidateEnvironment:
                    QueueEnvironmentCheckRefresh();
                    return;
            }
        }

        private void QueueEnvironmentCheckRefresh()
        {
            if (_pendingEnvironmentRefreshAction != null)
            {
                return;
            }

            _pendingEnvironmentRefreshAction = () =>
            {
                EditorApplication.delayCall -= _pendingEnvironmentRefreshAction;
                _pendingEnvironmentRefreshAction = null;
                RefreshEnvironmentChecks();
                Window.Repaint();
            };

            EditorApplication.delayCall += _pendingEnvironmentRefreshAction;
        }

        private void RefreshEnvironmentChecks()
        {
            _checks.Clear();

            string[] installedKits = AppDomain.CurrentDomain.GetAssemblies()
                .Select(assembly => assembly.GetName().Name)
                .Where(name => !string.IsNullOrEmpty(name) &&
                               name.StartsWith("StellarFramework", StringComparison.Ordinal) &&
                               !name.Contains("Editor", StringComparison.Ordinal) &&
                               !name.Contains("Tests", StringComparison.Ordinal))
                .OrderBy(name => name, StringComparer.Ordinal)
                .Distinct(StringComparer.Ordinal)
                .ToArray();

            _checks.Add(new EnvironmentCheckResult
            {
                Name = L("已安装 StellarFramework 运行时模块 ({0})", "Installed StellarFramework Runtime Modules ({0})", installedKits.Length),
                Passed = installedKits.Length > 0,
                Details = installedKits.Length > 0
                    ? string.Join(", ", installedKits.Select(name => name.Replace("StellarFramework.", string.Empty)))
                    : L("未检测到 StellarFramework 运行时程序集，请确认框架已正确导入并编译通过。",
                        "No StellarFramework runtime assemblies detected. Please verify the framework is imported and compiles cleanly.")
            });

            bool hasAgentsMd = File.Exists(ToAbsoluteProjectPath("AGENTS.md"));
            bool hasSkillsDir = Directory.Exists(ToAbsoluteProjectPath(".agents/skills"));
            _checks.Add(new EnvironmentCheckResult
            {
                Name = L("AI Skills 配置状态", "AI Skills Status"),
                Passed = true,
                Details = hasAgentsMd && hasSkillsDir
                    ? L("已检测到根目录 AGENTS.md 与 .agents/skills/，AI 编程助手将自动遵循 StellarFramework 2.0 契约。",
                        "Detected root AGENTS.md and .agents/skills/. AI coding assistants will automatically follow StellarFramework 2.0 contracts.")
                    : L("未检测到 .agents/skills/（可选）。如需让 AI 助手精准生成 2.0 代码，可将主仓库的 AGENTS.md 与 .agents/skills/ 复制到工程根目录。",
                        ".agents/skills/ not detected (optional). Deploy AGENTS.md and .agents/skills/ via AI Skills Assistant to guide AI assistants on 2.0 APIs.")
            });

            if (_hasFrameworkDemo)
            {
                AddPathCheck(
                    L("Framework Demo 已存在", "Framework Demo Present"),
                    FrameworkQuickStartCatalog.FrameworkDemoScenePath,
                    L("坦克大战 Demo 展示基础 Kits 的协作方式；热更交付另由发布验证门禁检查。",
                      "The Tank Arena demo showcases core Kit collaboration; hot-update delivery is validated separately by release gates."));
            }

            if (HasAssembly("StellarFramework.UIKit"))
            {
                string uiRootPath = FindResourcesAssetPath("UIRoot");
                bool hasUiRoot = !string.IsNullOrEmpty(uiRootPath) ||
                                 File.Exists(ToAbsoluteProjectPath("Assets/StellarFramework/Resources/UIPanel/UIRoot.prefab"));
                _checks.Add(new EnvironmentCheckResult
                {
                    Name = L("UIKit UIRoot 状态", "UIKit UIRoot Status"),
                    Passed = true,
                    Details = hasUiRoot
                        ? L("已检测到 UIRoot 预制体，可直接通过 UIKit.Open / OpenAsync 打开面板。",
                            "UIRoot prefab detected. You can open panels directly via UIKit.Open / OpenAsync.")
                        : L("当前工程尚未创建 Resources/.../UIRoot.prefab。若使用 UIKit，请先在项目 Resources 目录下准备 UIRoot 或通过 UIKit 工具初始化；不使用 UIKit 可忽略。",
                            "No Resources/.../UIRoot.prefab found. If using UIKit, prepare UIRoot under Resources or initialize via UIKit Tools; ignore if unused.")
                });
            }

            if (HasAssembly("StellarFramework.ResKit"))
            {
                string resKitSettingsAssetPath = FindResourcesAssetPath("ResKitRuntimeSettings");
                bool hasRuntimeSettingsAsset = !string.IsNullOrEmpty(resKitSettingsAssetPath);
                _checks.Add(new EnvironmentCheckResult
                {
                    Name = L("ResKit 运行时配置", "ResKit Runtime Settings"),
                    Passed = true,
                    Details = hasRuntimeSettingsAsset
                        ? L("已找到 {0}，将使用自定义 ResKit 默认配置。", "Found {0}; custom ResKit default settings will be used.", resKitSettingsAssetPath)
                        : L("未检测到自定义 Resources/ResKitRuntimeSettings.asset，ResKit 将自动使用内置默认配置（Resources 后端可直接运行）。",
                            "No custom Resources/ResKitRuntimeSettings.asset found. ResKit will use built-in defaults (Resources backend works out of the box).")
                });
            }

            if (HasAssembly("StellarFramework.ResKit.Addressables"))
            {
                bool addressablesAvailable = Type.GetType("UnityEngine.AddressableAssets.Addressables, Unity.Addressables") != null;
                _checks.Add(new EnvironmentCheckResult
                {
                    Name = L("Addressables 后端状态", "Addressables Backend Status"),
                    Passed = addressablesAvailable,
                    Details = addressablesAvailable
                        ? L("已检测到 Unity.Addressables，可作为 ResKit 的 Load/Release 后端使用。",
                            "Unity.Addressables detected and available as a ResKit Load/Release backend.")
                        : L("已安装 ResKit Addressables 适配器，但缺少 com.unity.addressables UPM 包。",
                            "ResKit Addressables adapter is installed, but the com.unity.addressables UPM package is missing.")
                });
            }

            if (HasAssembly("StellarFramework.ResKit.AssetBundle"))
            {
                string abPlatformFolder = GetCurrentAssetBundleOutputPath();
                bool hasAbOutput = Directory.Exists(ToAbsoluteProjectPath(abPlatformFolder));
                _checks.Add(new EnvironmentCheckResult
                {
                    Name = L("AssetBundle 产物目录", "AssetBundle Output Directory"),
                    Passed = hasAbOutput,
                    Details = hasAbOutput
                        ? L("已检测到 {0}，可直接验证 ResKit 的 AB 链路。", "Detected {0}; ready to verify the ResKit AssetBundle pipeline.", abPlatformFolder)
                        : L("尚未检测到 {0}。使用 AB 后端前请先在 Tools Hub「资源打包 (AssetBundle)」构建产物。",
                            "{0} not found yet. Build bundles in Tools Hub \"AssetBundle Tools\" before using the AB backend.", abPlatformFolder)
                });
            }

            if (HasAssembly("StellarFramework.ResKit.CodeUpdate.HybridCLR"))
            {
                string hotUpdateSettingsAssetPath = FindResourcesAssetPath("HotUpdateSettings");
                bool hasHotUpdateSettingsAsset = !string.IsNullOrEmpty(hotUpdateSettingsAssetPath);
                bool hybridClrEnabled = IsScriptingDefineEnabled("HYBRIDCLR_ENABLE");
                _checks.Add(new EnvironmentCheckResult
                {
                    Name = L("HybridCLR 代码热更状态", "HybridCLR Code Hot-Update Status"),
                    Passed = true,
                    Details = L(
                        "HotUpdateSettings={0} | HYBRIDCLR_ENABLE={1}",
                        "HotUpdateSettings={0} | HYBRIDCLR_ENABLE={1}",
                        hasHotUpdateSettingsAsset ? hotUpdateSettingsAssetPath : L("未配置", "Not Configured"),
                        hybridClrEnabled
                            ? L("已开启", "Enabled")
                            : L("未开启（开发期可关闭，发版热更前再开启）", "Disabled (can stay off during dev; enable before hot-update builds)"))
                });
            }
        }

        private static bool HasAssembly(string assemblyName)
        {
            return AppDomain.CurrentDomain.GetAssemblies()
                .Any(assembly => string.Equals(assembly.GetName().Name, assemblyName, StringComparison.Ordinal));
        }

        private void AddPathCheck(string name, string assetPath, string details)
        {
            bool exists = File.Exists(ToAbsoluteProjectPath(assetPath));
            _checks.Add(new EnvironmentCheckResult
            {
                Name = name,
                Passed = exists,
                Details = exists
                    ? $"{assetPath}\n{details}"
                    : L("{0}\n该入口缺失，请检查工程完整性或重新导入对应框架资产。",
                        "{0}\nThis entry is missing. Please verify project integrity or re-import the corresponding framework assets.",
                        assetPath)
            });
        }

        private static string GetActionLabel(QuickStartActionKind actionKind)
        {
            switch (actionKind)
            {
                case QuickStartActionKind.OpenModule:
                    return L("立即打开", "Open");
                case QuickStartActionKind.OpenScene:
                    return L("打开场景", "Open Scene");
                case QuickStartActionKind.OpenDoc:
                    return L("定位文档", "Locate Doc");
                case QuickStartActionKind.ValidateEnvironment:
                    return L("刷新检查", "Run Check");
                default:
                    return L("执行", "Run");
            }
        }

        private static string GetCurrentAssetBundleOutputPath()
        {
            BuildTarget target = EditorUserBuildSettings.activeBuildTarget;
            string platformFolder;
            switch (target)
            {
                case BuildTarget.Android:
                    platformFolder = "Android";
                    break;
                case BuildTarget.iOS:
                    platformFolder = "iOS";
                    break;
                case BuildTarget.StandaloneWindows:
                case BuildTarget.StandaloneWindows64:
                    platformFolder = "Windows";
                    break;
                case BuildTarget.StandaloneOSX:
                    platformFolder = "OSX";
                    break;
                case BuildTarget.WebGL:
                    platformFolder = "WebGL";
                    break;
                default:
                    platformFolder = "Unknown";
                    break;
            }

            return $"Assets/StreamingAssets/AssetBundles/{platformFolder}";
        }

        private static bool IsScriptingDefineEnabled(string define)
        {
            string defines = PlayerSettings.GetScriptingDefineSymbolsForGroup(EditorUserBuildSettings.selectedBuildTargetGroup);
            return defines.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)
                .Any(item => string.Equals(item.Trim(), define, StringComparison.Ordinal));
        }

        private static string ToAbsoluteProjectPath(string assetPath)
        {
            return StellarFrameworkPathUtility.ResolveAbsolutePath(assetPath);
        }

        private static string ResolveSceneAssetPath(string logicalScenePath)
        {
            if (File.Exists(ToAbsoluteProjectPath(logicalScenePath)))
            {
                return StellarFrameworkPathUtility.ResolveAssetPath(logicalScenePath);
            }

            if (string.Equals(logicalScenePath, FrameworkQuickStartCatalog.FrameworkDemoScenePath, StringComparison.Ordinal))
            {
                string[] guids = AssetDatabase.FindAssets("FrameworkDemo t:Scene");
                for (int i = 0; i < guids.Length; i++)
                {
                    string found = AssetDatabase.GUIDToAssetPath(guids[i]).Replace('\\', '/');
                    if (found.EndsWith("/Scene/FrameworkDemo.unity", StringComparison.Ordinal))
                    {
                        return found;
                    }
                }
            }

            return string.Empty;
        }

        private static string FindResourcesAssetPath(string assetNameWithoutExtension)
        {
            if (string.IsNullOrWhiteSpace(assetNameWithoutExtension))
            {
                return string.Empty;
            }

            string[] guids = AssetDatabase.FindAssets(assetNameWithoutExtension);
            for (int i = 0; i < guids.Length; i++)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (string.IsNullOrWhiteSpace(assetPath))
                {
                    continue;
                }

                string normalizedPath = assetPath.Replace('\\', '/');
                if (!normalizedPath.Contains("/Resources/", StringComparison.Ordinal))
                {
                    continue;
                }

                if (!string.Equals(
                        Path.GetFileNameWithoutExtension(normalizedPath),
                        assetNameWithoutExtension,
                        StringComparison.Ordinal))
                {
                    continue;
                }

                return normalizedPath;
            }

            return string.Empty;
        }
    }
}
#endif
