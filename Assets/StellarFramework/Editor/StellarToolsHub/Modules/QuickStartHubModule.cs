#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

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
                    Title = "0. 一键生成新项目骨架 (New Game Setup)",
                    Description = "30 秒生成符合 2.0 黄金路径的 Architecture + StellarBootstrapBase + StellarUIPanel 起步代码，直接开始业务开发。",
                    ActionKind = QuickStartActionKind.OpenModule,
                    TargetPath = ProjectSetupModuleKey,
                    Group = "30 分钟上手",
                    Order = -1
                },
                new QuickStartEntry
                {
                    Title = "1. 运行坦克大战 Framework Demo",
                    Description = "体验战斗闭环，并在 SYSTEMS 面板查看配置、存档、状态机、事件、对象池、本地化、热更与屏幕适配。",
                    ActionKind = QuickStartActionKind.OpenScene,
                    TargetPath = FrameworkDemoScenePath,
                    Group = "30 分钟上手",
                    Order = 0
                },
                new QuickStartEntry
                {
                    Title = "2. 阅读快速开始",
                    Description = "按业务需求选择 Kit，并通过 2.0 黄金路径最小代码片段快速接入。",
                    ActionKind = QuickStartActionKind.OpenDoc,
                    TargetPath = QuickStartDocPath,
                    Group = "30 分钟上手",
                    Order = 1
                },
                new QuickStartEntry
                {
                    Title = "3. 打开内置文档中心 (Docs)",
                    Description = "在 Unity 内直接浏览当前工程已安装的全部 Kit 说明文档、源码文档与 ToolsHub 指南。",
                    ActionKind = QuickStartActionKind.OpenModule,
                    TargetPath = DocumentationModuleKey,
                    Group = "30 分钟上手",
                    Order = 2
                },
                new QuickStartEntry
                {
                    Title = "定位 FrameworkDoc 总索引",
                    Description = "查看完整 Kit / Adapter / ToolsHub 文档索引；各 Kit 不再维护独立 Sample 场景。",
                    ActionKind = QuickStartActionKind.OpenDoc,
                    TargetPath = FrameworkDocIndexPath,
                    Group = "常用入口",
                    Order = 9
                },
                new QuickStartEntry
                {
                    Title = "环境检查",
                    Description = "按当前工程实际安装的 Kit 检查运行配置、AI Skills 与可选后端状态。",
                    ActionKind = QuickStartActionKind.ValidateEnvironment,
                    Group = "常用入口",
                    Order = 10
                },
                new QuickStartEntry
                {
                    Title = "快速开始",
                    Description = "打开快速开始文档，按业务场景复制模板跑通框架。",
                    ActionKind = QuickStartActionKind.OpenDoc,
                    TargetPath = QuickStartDocPath,
                    Group = "常用入口",
                    Order = 11
                },
                new QuickStartEntry
                {
                    Title = "UIKit Guide",
                    Description = "唯一 UI 门户、StellarUIPanel、多实例弹窗、子视图与堆栈管理。",
                    ActionKind = QuickStartActionKind.OpenDoc,
                    TargetPath = UIKitGuidePath,
                    Group = "常用入口",
                    Order = 12
                },
                new QuickStartEntry
                {
                    Title = "ResKit Guide",
                    Description = "统一资源门户、ResScope 生命周期与后端选择规则。",
                    ActionKind = QuickStartActionKind.OpenDoc,
                    TargetPath = ResKitGuidePath,
                    Group = "常用入口",
                    Order = 13
                },
                new QuickStartEntry
                {
                    Title = "ResKit Code Update Guide",
                    Description = "可选代码热更扩展：通过 ResKit 读取 Manifest、DLL 与 AOT metadata，再进入 HybridCLR 热更程序集。",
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
        private const string WelcomeTitle = "欢迎使用 StellarFramework";
        private const string WelcomeButtonLabel = "进入 30 分钟上手";

        private sealed class EnvironmentCheckResult
        {
            public string Name;
            public bool Passed;
            public string Details;
        }

        private readonly List<QuickStartEntry> _entries = new List<QuickStartEntry>();
        private readonly List<EnvironmentCheckResult> _checks = new List<EnvironmentCheckResult>();
        private bool _showWelcomePortal = true;
        private bool _hasFrameworkDemo;
        private EditorApplication.CallbackFunction _pendingEnvironmentRefreshAction;

        public override string Icon => "d_UnityEditor.ConsoleWindow";
        public override string Description => "新人第一入口：按当前工程环境引导生成项目骨架、阅读已安装 Kit 文档并检查环境。";

        public override void OnEnable()
        {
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
            if (_showWelcomePortal)
            {
                DrawWelcomePortal();
                return;
            }

            using (new GUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("返回欢迎页", GUILayout.Width(120), GUILayout.Height(24)))
                {
                    _showWelcomePortal = true;
                    GUI.FocusControl(null);
                    return;
                }
            }

            Section("快速上手");
            DrawGroupedEntries("30 分钟上手");

            Section("2.0 黄金路径速览");
            EditorGUILayout.HelpBox(
                "启动编排：继承 StellarBootstrapBase，按 5 阶段有序初始化并自动销毁 Architecture<T>\n" +
                "架构边界：Model 仅暴露 IReadOnlyModel / IReadOnlyBindable* 给 View，所有写操作归 Service\n" +
                "UI 面板：优先继承 StellarUIPanel（自动 OnBind/OnUnbind + RegisterCleanup 防泄漏）\n" +
                "资源管理：业务统一走 ResKit / ResScope（Resources 本地、Addressables 常规、YooAsset 内容热更、HybridCLR 代码热更）\n" +
                "高频服务：SaveKit.RegisterSimple / SettingsKit.QuickStart / PoolKit.Spawn / LogKit.EnableFileLogging",
                MessageType.Info);

            Section("当前工程环境检查");
            DrawEnvironmentChecks();

            Section("当前工程可用文档与入口");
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
                    GUILayout.Label(WelcomeTitle, titleStyle);
                    GUILayout.Space(10f);
                    GUILayout.Label(
                        _hasFrameworkDemo
                            ? "当前为包含完整案例的框架工程：可先运行坦克大战 Framework Demo 体验 Kits 协作，也可直接用「新项目向导」生成 2.0 起步骨架。"
                            : "StellarFramework 2.0 已就绪！可点击下方「一键生成新项目骨架」30 秒创建可运行的 MSV + Bootstrap + UIPanel 起步项目，或进入上手页查看已安装模块与文档。",
                        bodyStyle);
                    GUILayout.Space(16f);

                    using (new GUILayout.HorizontalScope())
                    {
                        GUILayout.FlexibleSpace();
                        if (PrimaryButton("一键生成新项目骨架", GUILayout.Width(200), GUILayout.Height(42)))
                        {
                            StellarFrameworkTools.OpenModule<ProjectSetupHubModule>();
                            GUI.FocusControl(null);
                            return;
                        }

                        GUILayout.Space(12f);
                        if (PrimaryButton(WelcomeButtonLabel, GUILayout.Width(200), GUILayout.Height(42)))
                        {
                            _showWelcomePortal = false;
                            GUI.FocusControl(null);
                        }

                        GUILayout.FlexibleSpace();
                    }

                    GUILayout.Space(12f);
                    EditorGUILayout.HelpBox(
                        _hasFrameworkDemo
                            ? "建议顺序：运行 Framework Demo -> 使用新项目向导 -> 在文档中心按需查阅 Kit Guide。"
                            : "建议顺序：新项目向导生成骨架 -> 在场景挂载 Bootstrap 运行 -> 在文档中心查阅当前已安装 Kit 的 Guide。",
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
                    GUILayout.Label(entry.Title, EditorStyles.boldLabel);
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
                EditorGUILayout.HelpBox("当前分组暂无额外本地文件入口，可点击「文档中心 (Docs)」浏览工程内所有文档。", MessageType.Info);
            }
        }

        private void DrawEnvironmentChecks()
        {
            if (PrimaryButton("刷新环境检查", GUILayout.Height(28)))
            {
                QueueEnvironmentCheckRefresh();
            }

            GUILayout.Space(6f);

            if (_checks.Count == 0)
            {
                EditorGUILayout.HelpBox("点击“刷新环境检查”，即可按当前工程实际安装的 Kits 执行只读体检（不会创建或修改任何资产）。", MessageType.Info);
                return;
            }

            foreach (EnvironmentCheckResult check in _checks)
            {
                MessageType messageType = check.Passed ? MessageType.Info : MessageType.Warning;
                string status = check.Passed ? "就绪" : "待配置";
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
                        StellarFrameworkTools.OpenModule<ProjectSetupHubModule>();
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
                Name = $"已安装 StellarFramework 运行时模块 ({installedKits.Length})",
                Passed = installedKits.Length > 0,
                Details = installedKits.Length > 0
                    ? string.Join(", ", installedKits.Select(name => name.Replace("StellarFramework.", string.Empty)))
                    : "未检测到 StellarFramework 运行时程序集，请确认框架已正确导入并编译通过。"
            });

            bool hasAgentsMd = File.Exists(ToAbsoluteProjectPath("AGENTS.md"));
            bool hasSkillsDir = Directory.Exists(ToAbsoluteProjectPath(".agents/skills"));
            _checks.Add(new EnvironmentCheckResult
            {
                Name = "AI Skills 配置状态",
                Passed = true,
                Details = hasAgentsMd && hasSkillsDir
                    ? "已检测到根目录 AGENTS.md 与 .agents/skills/，AI 编程助手将自动遵循 StellarFramework 2.0 契约。"
                    : "未检测到 .agents/skills/（可选）。如需让 AI 助手精准生成 2.0 代码，可将主仓库的 AGENTS.md 与 .agents/skills/ 复制到工程根目录。"
            });

            if (_hasFrameworkDemo)
            {
                AddPathCheck("Framework Demo 已存在",
                    FrameworkQuickStartCatalog.FrameworkDemoScenePath,
                    "坦克大战 Demo 展示基础 Kits 的协作方式；热更交付另由发布验证门禁检查。");
            }

            if (HasAssembly("StellarFramework.UIKit"))
            {
                string uiRootPath = FindResourcesAssetPath("UIRoot");
                bool hasUiRoot = !string.IsNullOrEmpty(uiRootPath) ||
                                 File.Exists(ToAbsoluteProjectPath("Assets/StellarFramework/Resources/UIPanel/UIRoot.prefab"));
                _checks.Add(new EnvironmentCheckResult
                {
                    Name = "UIKit UIRoot 状态",
                    Passed = true,
                    Details = hasUiRoot
                        ? "已检测到 UIRoot 预制体，可直接通过 UIKit.Open / OpenAsync 打开面板。"
                        : "当前工程尚未创建 Resources/.../UIRoot.prefab。若使用 UIKit，请先在项目 Resources 目录下准备 UIRoot 或通过 UIKit 工具初始化；不使用 UIKit 可忽略。"
                });
            }

            if (HasAssembly("StellarFramework.ResKit"))
            {
                string resKitSettingsAssetPath = FindResourcesAssetPath("ResKitRuntimeSettings");
                bool hasRuntimeSettingsAsset = !string.IsNullOrEmpty(resKitSettingsAssetPath);
                _checks.Add(new EnvironmentCheckResult
                {
                    Name = "ResKit 运行时配置",
                    Passed = true,
                    Details = hasRuntimeSettingsAsset
                        ? $"已找到 {resKitSettingsAssetPath}，将使用自定义 ResKit 默认配置。"
                        : "未检测到自定义 Resources/ResKitRuntimeSettings.asset，ResKit 将自动使用内置默认配置（Resources 后端可直接运行）。"
                });
            }

            if (HasAssembly("StellarFramework.ResKit.Addressables"))
            {
                bool addressablesAvailable = Type.GetType("UnityEngine.AddressableAssets.Addressables, Unity.Addressables") != null;
                _checks.Add(new EnvironmentCheckResult
                {
                    Name = "Addressables 后端状态",
                    Passed = addressablesAvailable,
                    Details = addressablesAvailable
                        ? "已检测到 Unity.Addressables，可作为 ResKit 的 Load/Release 后端使用。"
                        : "已安装 ResKit Addressables 适配器，但缺少 com.unity.addressables UPM 包。"
                });
            }

            if (HasAssembly("StellarFramework.ResKit.AssetBundle"))
            {
                string abPlatformFolder = GetCurrentAssetBundleOutputPath();
                bool hasAbOutput = Directory.Exists(ToAbsoluteProjectPath(abPlatformFolder));
                _checks.Add(new EnvironmentCheckResult
                {
                    Name = "AssetBundle 产物目录",
                    Passed = hasAbOutput,
                    Details = hasAbOutput
                        ? $"已检测到 {abPlatformFolder}，可直接验证 ResKit 的 AB 链路。"
                        : $"尚未检测到 {abPlatformFolder}。使用 AB 后端前请先在 Tools Hub「资源打包 (AssetBundle)」构建产物。"
                });
            }

            if (HasAssembly("StellarFramework.ResKit.CodeUpdate.HybridCLR"))
            {
                string hotUpdateSettingsAssetPath = FindResourcesAssetPath("HotUpdateSettings");
                bool hasHotUpdateSettingsAsset = !string.IsNullOrEmpty(hotUpdateSettingsAssetPath);
                bool hybridClrEnabled = IsScriptingDefineEnabled("HYBRIDCLR_ENABLE");
                _checks.Add(new EnvironmentCheckResult
                {
                    Name = "HybridCLR 代码热更状态",
                    Passed = true,
                    Details = $"HotUpdateSettings={(hasHotUpdateSettingsAsset ? hotUpdateSettingsAssetPath : "未配置")} | " +
                              $"HYBRIDCLR_ENABLE={(hybridClrEnabled ? "已开启" : "未开启（开发期可关闭，发版热更前再开启）")}"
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
                    : $"{assetPath}\n该入口缺失，请检查工程完整性或重新导入对应框架资产。"
            });
        }

        private static string GetActionLabel(QuickStartActionKind actionKind)
        {
            switch (actionKind)
            {
                case QuickStartActionKind.OpenModule:
                    return "立即打开";
                case QuickStartActionKind.OpenScene:
                    return "打开场景";
                case QuickStartActionKind.OpenDoc:
                    return "定位文档";
                case QuickStartActionKind.ValidateEnvironment:
                    return "刷新检查";
                default:
                    return "执行";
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
