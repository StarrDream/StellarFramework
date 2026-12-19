#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace StellarFramework.Editor.Modules
{
    /// <summary>
    /// AI Skills 部署与预览服务：把随包内置的 StellarFramework 2.0 AI Skills 一键部署到工程根目录
    /// （AGENTS.md 与 .agents/skills/stellarframework-*），让 Antigravity / Codex / Cursor 等助手自动读取。
    /// </summary>
    public static class AiSkillsDeployer
    {
        public const string BundledRootAssetPath = "Assets/StellarFramework/Editor/StellarToolsHub/AISkills";
        private const string SourceProjectMarker =
            "Assets/StellarFramework/Editor/StellarToolsHub/Modules/Packaging/StellarFrameworkPackagePublisher.cs";

        public static readonly string[] SkillNames =
        {
            "stellarframework-core",
            "stellarframework-ui",
            "stellarframework-resources-hotupdate",
            "stellarframework-gameplay-services",
            "stellarframework-integration-and-security",
            "stellarframework-setup-and-diagnostics"
        };

        public sealed class DeployResult
        {
            public bool Success;
            public string Message = string.Empty;
            public readonly List<string> WrittenPaths = new List<string>();
            public readonly List<string> SkippedPaths = new List<string>();
        }

        public static string GetProjectRoot(string overrideProjectRoot = null)
        {
            return StellarFrameworkPathUtility.GetProjectRoot(overrideProjectRoot);
        }

        /// <summary>
        /// 解析随包内置的 AI Skills 物理目录（同时兼容 Assets/StellarFramework 与 UPM PackageCache 安装形态）。
        /// </summary>
        public static string GetBundledRootAbsolutePath(string overrideProjectRoot = null)
        {
            return StellarFrameworkPathUtility.ResolveAbsolutePath(BundledRootAssetPath, overrideProjectRoot);
        }

        public static bool IsDeployed(string projectRoot = null)
        {
            string root = GetProjectRoot(projectRoot);
            if (!File.Exists(Path.Combine(root, "AGENTS.md")))
            {
                return false;
            }

            for (int i = 0; i < SkillNames.Length; i++)
            {
                string skillPath = Path.Combine(root, ".agents", "skills", SkillNames[i], "SKILL.md");
                if (!File.Exists(skillPath))
                {
                    return false;
                }
            }

            return true;
        }

        public static string ReadSkillPreview(string skillName, string projectRoot = null)
        {
            string root = GetProjectRoot(projectRoot);
            string bundledPath = Path.Combine(GetBundledRootAbsolutePath(projectRoot), skillName, "SKILL.md");
            if (File.Exists(bundledPath))
            {
                return File.ReadAllText(bundledPath, Encoding.UTF8);
            }

            string deployedPath = Path.Combine(root, ".agents", "skills", skillName, "SKILL.md");
            if (File.Exists(deployedPath))
            {
                return File.ReadAllText(deployedPath, Encoding.UTF8);
            }

            return ToolsHubLocalization.T("未找到 Skill 文档: {0}", "Skill document not found: {0}", skillName);
        }

        public static DeployResult DeployToProjectRoot(bool overwriteExisting = true, string overrideProjectRoot = null)
        {
            var result = new DeployResult();
            string root = GetProjectRoot(overrideProjectRoot);
            string bundledRoot = GetBundledRootAbsolutePath(overrideProjectRoot);

            if (!Directory.Exists(bundledRoot))
            {
                result.Success = false;
                result.Message = ToolsHubLocalization.T("未找到随包内置的 AI Skills 源目录：{0}", "Bundled AI Skills source directory not found: {0}", bundledRoot);
                return result;
            }

            bool isDevSourceProject = File.Exists(Path.Combine(root, SourceProjectMarker.Replace('/', Path.DirectorySeparatorChar)));
            UTF8Encoding utf8NoBom = new UTF8Encoding(false);

            // Dev 源码仓保留自身维护者 AGENTS.md，避免被消费仓模板覆盖。
            string bundledAgents = Path.Combine(bundledRoot, "AGENTS.md");
            string targetAgents = Path.Combine(root, "AGENTS.md");
            if (File.Exists(bundledAgents))
            {
                if (isDevSourceProject && File.Exists(targetAgents))
                {
                    result.SkippedPaths.Add("AGENTS.md（Dev 源码仓已保留）");
                }
                else if (File.Exists(targetAgents) && !overwriteExisting)
                {
                    result.SkippedPaths.Add("AGENTS.md");
                }
                else
                {
                    File.WriteAllText(targetAgents, File.ReadAllText(bundledAgents, Encoding.UTF8), utf8NoBom);
                    result.WrittenPaths.Add("AGENTS.md");
                }
            }

            for (int i = 0; i < SkillNames.Length; i++)
            {
                string skillName = SkillNames[i];
                string sourceSkillDir = Path.Combine(bundledRoot, skillName);
                if (!Directory.Exists(sourceSkillDir))
                {
                    result.SkippedPaths.Add($".agents/skills/{skillName}/（缺失源目录）");
                    continue;
                }

                string[] sourceFiles = Directory.GetFiles(sourceSkillDir, "*", SearchOption.AllDirectories);
                for (int f = 0; f < sourceFiles.Length; f++)
                {
                    string sourceFile = sourceFiles[f];
                    if (sourceFile.EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    string relInsideSkill = sourceFile.Substring(sourceSkillDir.Length)
                        .TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                        .Replace('\\', '/');
                    string targetFile = Path.Combine(root, ".agents", "skills", skillName,
                        relInsideSkill.Replace('/', Path.DirectorySeparatorChar));
                    string relativePath = $".agents/skills/{skillName}/{relInsideSkill}";

                    string targetDir = Path.GetDirectoryName(targetFile);
                    if (!string.IsNullOrEmpty(targetDir))
                    {
                        Directory.CreateDirectory(targetDir);
                    }

                    if (File.Exists(targetFile) && !overwriteExisting)
                    {
                        result.SkippedPaths.Add(relativePath);
                        continue;
                    }

                    File.WriteAllText(targetFile, File.ReadAllText(sourceFile, Encoding.UTF8), utf8NoBom);
                    result.WrittenPaths.Add(relativePath);
                }
            }

            result.Success = true;
            result.Message = ToolsHubLocalization.T("部署完成：写入 {0} 项，跳过 {1} 项。", "Deployment complete: {0} written, {1} skipped.", result.WrittenPaths.Count, result.SkippedPaths.Count);
            return result;
        }
    }

    /// <summary>
    /// ToolsHub AI 与 MCP 统一助手：合并 StellarFramework 专属 MCP 服务（端口 10010-10019）与 2.0 原生 AI Skills 部署预览。
    /// </summary>
    [StellarTool("AI & MCP 助手", "Start Here", -500)]
    public sealed class AiSkillsHubModule : ToolModule
    {
        private static int _requestedInitialTab;

        private static Color CardBg => EditorGUIUtility.isProSkin ? new Color(0.16f, 0.17f, 0.20f) : new Color(0.96f, 0.97f, 0.98f);
        private static Color CardBorder => EditorGUIUtility.isProSkin ? new Color(0.24f, 0.26f, 0.31f) : new Color(0.80f, 0.82f, 0.85f);
        private static Color TextPrimary => EditorGUIUtility.isProSkin ? new Color(0.93f, 0.94f, 0.96f) : new Color(0.12f, 0.13f, 0.16f);
        private static Color TextMuted => EditorGUIUtility.isProSkin ? new Color(0.68f, 0.71f, 0.77f) : new Color(0.38f, 0.41f, 0.46f);
        private static Color CodeBg => EditorGUIUtility.isProSkin ? new Color(0.10f, 0.11f, 0.13f) : new Color(0.91f, 0.92f, 0.94f);
        private static Color AccentColor => EditorGUIUtility.isProSkin ? new Color(0.36f, 0.61f, 1.00f) : new Color(0.15f, 0.39f, 0.85f);
        private static Color SuccessColor => EditorGUIUtility.isProSkin ? new Color(0.36f, 0.79f, 0.54f) : new Color(0.12f, 0.54f, 0.30f);
        private static Color ErrorColor => EditorGUIUtility.isProSkin ? new Color(0.93f, 0.44f, 0.44f) : new Color(0.77f, 0.23f, 0.23f);

        private int _activeTab;
        private Button _mcpTabBtn;
        private Button _skillsTabBtn;
        private VisualElement _mcpPane;
        private VisualElement _skillsPane;

        // MCP tab widgets
        private VisualElement _mcpStatusDot;
        private Label _mcpStatusText;
        private TextField _mcpUrlField;
        private TextField _healthUrlField;
        private Button _toggleServerBtn;
        private Label _mcpFeedbackLabel;
        private TextField _configPreview;
        private VisualElement _toolsContainer;
        private VisualElement _historyContainer;
        private string _selectedClientKind = "standard";

        // AI Skills tab widgets
        private Label _statusBadge;
        private Label _actionFeedback;
        private Label _previewTitle;
        private Label _previewContent;
        private string _selectedSkill = AiSkillsDeployer.SkillNames[0];

        public override string Icon => "d_UnityEditor.InspectorWindow";
        public override string Description => L(
            "管理 StellarFramework 专属 MCP 服务（端口 10010-10019，覆盖 Editor/Runtime Kit 能力）并一键部署 2.0 原生 AI Skills。",
            "Manage the StellarFramework MCP server (ports 10010-10019, Editor & Runtime Kit tools) and deploy bundled 2.0 AI Skills.");

        public static void OpenMcpTab()
        {
            _requestedInitialTab = 0;
            StellarFrameworkTools.OpenModule<AiSkillsHubModule>();
        }

        public static void OpenSkillsTab()
        {
            _requestedInitialTab = 1;
            StellarFrameworkTools.OpenModule<AiSkillsHubModule>();
        }

        public override void OnEnable()
        {
            _activeTab = _requestedInitialTab;
            StellarMcpServer.OnStateChanged -= HandleMcpStateChanged;
            StellarMcpServer.OnStateChanged += HandleMcpStateChanged;
            StellarMcpSettings.OnSettingsChanged -= HandleMcpStateChanged;
            StellarMcpSettings.OnSettingsChanged += HandleMcpStateChanged;
        }

        public override void OnDisable()
        {
            StellarMcpServer.OnStateChanged -= HandleMcpStateChanged;
            StellarMcpSettings.OnSettingsChanged -= HandleMcpStateChanged;
        }

        public override void OnGUI()
        {
        }

        public override VisualElement CreateView()
        {
            bool dark = EditorGUIUtility.isProSkin;
            Color barBg = dark ? new Color(0.13f, 0.14f, 0.16f) : new Color(0.92f, 0.93f, 0.95f);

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
                    borderBottomColor = CardBorder,
                    borderBottomWidth = 1
                }
            };

            _mcpTabBtn = new Button(() => SwitchTab(0))
            {
                text = L("Stellar MCP 服务", "Stellar MCP Server"),
                style = { height = 28, paddingLeft = 14, paddingRight = 14, marginRight = 8, borderTopLeftRadius = 6, borderTopRightRadius = 6, borderBottomLeftRadius = 6, borderBottomRightRadius = 6 }
            };
            _skillsTabBtn = new Button(() => SwitchTab(1))
            {
                text = L("AI Skills 助手", "AI Skills Assistant"),
                style = { height = 28, paddingLeft = 14, paddingRight = 14, borderTopLeftRadius = 6, borderTopRightRadius = 6, borderBottomLeftRadius = 6, borderBottomRightRadius = 6 }
            };
            tabBar.Add(_mcpTabBtn);
            tabBar.Add(_skillsTabBtn);
            root.Add(tabBar);

            _mcpPane = BuildMcpPane();
            _skillsPane = BuildSkillsPane();
            root.Add(_mcpPane);
            root.Add(_skillsPane);

            SwitchTab(_activeTab);
            RefreshMcpLiveUi();
            RefreshStatus();
            RefreshPreview();
            return root;
        }

        private void SwitchTab(int tabIndex)
        {
            _activeTab = tabIndex == 1 ? 1 : 0;
            _requestedInitialTab = _activeTab;
            if (_mcpPane == null || _skillsPane == null) return;

            bool isSkills = _activeTab == 1;
            _mcpPane.style.display = isSkills ? DisplayStyle.None : DisplayStyle.Flex;
            _skillsPane.style.display = isSkills ? DisplayStyle.Flex : DisplayStyle.None;

            bool dark = EditorGUIUtility.isProSkin;
            Color idleBg = dark ? new Color(0.19f, 0.20f, 0.24f) : new Color(0.86f, 0.88f, 0.91f);
            Color idleText = dark ? new Color(0.75f, 0.78f, 0.84f) : new Color(0.22f, 0.25f, 0.30f);

            StyleTabBtn(_mcpTabBtn, !isSkills, idleBg, idleText);
            StyleTabBtn(_skillsTabBtn, isSkills, idleBg, idleText);
        }

        private static void StyleTabBtn(Button btn, bool active, Color idleBg, Color idleText)
        {
            if (btn == null) return;
            btn.style.backgroundColor = active ? AccentColor : idleBg;
            btn.style.color = active ? Color.white : idleText;
            btn.style.unityFontStyleAndWeight = active ? FontStyle.Bold : FontStyle.Normal;
        }

        private VisualElement BuildMcpPane()
        {
            var scroll = new ScrollView
            {
                style = { flexGrow = 1f, paddingLeft = 16, paddingRight = 16, paddingTop = 14, paddingBottom = 18 }
            };

            // 1. Server Status & Quick URL Card
            VisualElement statusCard = CreateCard();
            statusCard.Add(CreateHeading(L("MCP 服务状态与接入地址（端口池 10010–10019）", "MCP Server Status & Endpoints (Port Pool 10010-10019)")));

            var statusRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginBottom = 10 } };
            _mcpStatusDot = new VisualElement
            {
                style =
                {
                    width = 10, height = 10,
                    borderTopLeftRadius = 5, borderTopRightRadius = 5, borderBottomLeftRadius = 5, borderBottomRightRadius = 5,
                    marginRight = 8
                }
            };
            statusRow.Add(_mcpStatusDot);

            _mcpStatusText = new Label { style = { flexGrow = 1f, unityFontStyleAndWeight = FontStyle.Bold, color = TextPrimary, fontSize = 12, whiteSpace = WhiteSpace.Normal } };
            statusRow.Add(_mcpStatusText);

            _toggleServerBtn = new Button(() =>
            {
                if (StellarMcpServer.IsRunning) StellarMcpServer.Stop();
                else StellarMcpServer.Start(StellarMcpSettings.PreferredPort);
                RefreshMcpLiveUi();
            }) { style = { height = 26, minWidth = 92, marginRight = 6 } };
            statusRow.Add(_toggleServerBtn);

            statusRow.Add(new Button(() =>
            {
                bool ok = StellarMcpServer.Restart(StellarMcpSettings.PreferredPort);
                SetMcpFeedback(ok
                    ? L("已重启 Stellar MCP 服务（端口 {0}）。", "Restarted Stellar MCP on port {0}.", StellarMcpServer.ActivePort)
                    : StellarMcpServer.LastError, ok);
                RefreshMcpLiveUi();
            }) { text = L("重启", "Restart"), style = { height = 26, width = 68 } });
            statusCard.Add(statusRow);

            var mcpRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginBottom = 6 } };
            _mcpUrlField = new TextField(L("MCP 地址", "MCP Endpoint")) { isReadOnly = true, style = { flexGrow = 1f, marginRight = 6 } };
            mcpRow.Add(_mcpUrlField);
            mcpRow.Add(new Button(() =>
            {
                EditorGUIUtility.systemCopyBuffer = StellarMcpServer.McpUrl;
                SetMcpFeedback(L("已复制 MCP 地址：{0}", "Copied MCP URL: {0}", StellarMcpServer.McpUrl), true);
            }) { text = L("复制地址", "Copy URL"), style = { width = 88, height = 24 } });
            statusCard.Add(mcpRow);

            var healthRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginBottom = 4 } };
            _healthUrlField = new TextField(L("健康检查", "Health URL")) { isReadOnly = true, style = { flexGrow = 1f, marginRight = 6 } };
            healthRow.Add(_healthUrlField);
            healthRow.Add(new Button(() =>
            {
                EditorGUIUtility.systemCopyBuffer = StellarMcpServer.HealthUrl;
                SetMcpFeedback(L("已复制健康检查地址：{0}", "Copied Health URL: {0}", StellarMcpServer.HealthUrl), true);
            }) { text = L("复制", "Copy"), style = { width = 56, height = 24, marginRight = 4 } });
            healthRow.Add(new Button(() => Application.OpenURL(StellarMcpServer.HealthUrl)) { text = L("打开", "Open"), style = { width = 56, height = 24 } });
            statusCard.Add(healthRow);

            _mcpFeedbackLabel = new Label { style = { fontSize = 11, color = SuccessColor, marginTop = 4, whiteSpace = WhiteSpace.Normal } };
            statusCard.Add(_mcpFeedbackLabel);
            scroll.Add(statusCard);

            // 2. Client Config Snippet Card
            VisualElement configCard = CreateCard();
            configCard.Add(CreateHeading(L("AI 客户端快捷配置（一键复制）", "Quick AI Client Setup (One-Click Copy)")));
            configCard.Add(CreateBody(L(
                "支持 Antigravity、Cursor、Claude Code、Codex 等标准 MCP 客户端。端口从 10010 起占用自动递增至 10019，若 10 个端口全部被占用将报错提示。",
                "Compatible with Antigravity, Cursor, Claude Code, and Codex. Starts at port 10010 and auto-increments up to 10019 if occupied; errors if all 10 ports are busy.")));

            var clientTabRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, marginTop = 8, marginBottom = 6 } };
            AddClientTab(clientTabRow, "standard", "Antigravity / Cursor (JSON)");
            AddClientTab(clientTabRow, "claude_cli", "Claude Code (CLI)");
            AddClientTab(clientTabRow, "codex_cli", "Codex (CLI)");
            clientTabRow.Add(new VisualElement { style = { flexGrow = 1f } });
            clientTabRow.Add(new Button(() =>
            {
                EditorGUIUtility.systemCopyBuffer = StellarMcpServer.BuildClientConfigJson(_selectedClientKind);
                SetMcpFeedback(L("已复制客户端 MCP 配置到剪贴板。", "Copied MCP client config to clipboard."), true);
            }) { text = L("复制配置", "Copy Config"), style = { height = 24, paddingLeft = 10, paddingRight = 10 } });
            configCard.Add(clientTabRow);

            _configPreview = new TextField { isReadOnly = true, multiline = true, style = { fontSize = 11, backgroundColor = CodeBg, minHeight = 96 } };
            configCard.Add(_configPreview);
            scroll.Add(configCard);

            // 3. Capabilities & Safety Policy Card
            VisualElement settingsCard = CreateCard();
            settingsCard.Add(CreateHeading(L("功能开关与安全策略（覆盖 Editor + Runtime Kit）", "Capabilities & Safety Policy (Editor + Runtime Kits)")));

            var portRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginTop = 4, marginBottom = 8 } };
            var portField = new IntegerField(L("首选起始端口 (10010-10019)", "Preferred Start Port (10010-10019)"))
            {
                value = StellarMcpSettings.PreferredPort,
                style = { flexGrow = 1f, marginRight = 8 }
            };
            portRow.Add(portField);
            portRow.Add(new Button(() =>
            {
                int port = Mathf.Clamp(portField.value, StellarMcpSettings.MinPort, StellarMcpSettings.MaxPort);
                portField.value = port;
                StellarMcpSettings.PreferredPort = port;
                if (StellarMcpServer.IsRunning) StellarMcpServer.Restart(port);
                SetMcpFeedback(L("首选端口已设为 {0}（范围 10010-10019）。", "Preferred port set to {0} (range 10010-10019).", port), true);
                RefreshMcpLiveUi();
            }) { text = L("应用端口", "Apply Port"), style = { width = 92, height = 24 } });
            settingsCard.Add(portRow);

            var autoStartToggle = new Toggle(L("Unity 启动时自动开启 Stellar MCP 服务", "Auto-start Stellar MCP server on Unity launch")) { value = StellarMcpSettings.AutoStart };
            autoStartToggle.RegisterValueChangedCallback(evt => StellarMcpSettings.AutoStart = evt.newValue);
            settingsCard.Add(autoStartToggle);

            var readOnlyToggle = new Toggle(L("只读安全模式（禁止所有写入与运行时修改类工具）", "Read-Only Safety Mode (blocks all mutating Editor & Runtime tools)"))
            {
                value = StellarMcpSettings.ReadOnlyMode,
                style = { marginTop = 4, marginBottom = 8 }
            };
            readOnlyToggle.RegisterValueChangedCallback(evt =>
            {
                StellarMcpSettings.ReadOnlyMode = evt.newValue;
                RefreshMcpLiveUi();
            });
            settingsCard.Add(readOnlyToggle);

            AddGroupToggle(settingsCard, StellarMcpToolGroup.Inspection, L("工程与框架检视工具（框架信息、Kit 列表、MSV 扫描、日志、更新状态）", "Inspection Tools (framework info, Kits, MSV scan, logs, update status)"));
            AddGroupToggle(settingsCard, StellarMcpToolGroup.Documentation, L("文档与 AI Skills 检索工具（搜索/读取 FrameworkDoc、查看 Skills）", "Docs & AI Skills Tools (search/read FrameworkDoc, list Skills)"));
            AddGroupToggle(settingsCard, StellarMcpToolGroup.Audit, L("MSV 边界静态审计工具（检测 View 越权访问与只读契约违规）", "MSV Boundary Audit Tools (static contract validation)"));
            AddGroupToggle(settingsCard, StellarMcpToolGroup.Actions, L("Editor Kit 能力工具（项目/MSV 脚手架、UIKitCodeGen、Singleton/AssetsMap 生成、UPM 安装、部署 Skills）", "Editor Kit Tools (project/MSV scaffold, UIKitCodeGen, Singleton/AssetsMap codegen, UPM install, deploy Skills)"));
            AddGroupToggle(settingsCard, StellarMcpToolGroup.Runtime, L("Runtime Kit 运行时工具（Play/Stop 控制、UIKit/AudioKit/TimeKit/SaveKit/SettingsKit 实时快照与调试命令）", "Runtime Kit Tools (Play/Stop control, live UIKit/AudioKit/TimeKit/SaveKit/SettingsKit snapshot & commands)"));

            _toolsContainer = new VisualElement { style = { marginTop = 10 } };
            settingsCard.Add(_toolsContainer);
            scroll.Add(settingsCard);

            // 4. Recent Calls Log Card
            VisualElement historyCard = CreateCard();
            var historyHeader = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginBottom = 6 } };
            var hTitle = CreateHeading(L("最近 MCP 调用记录", "Recent MCP Calls"));
            hTitle.style.flexGrow = 1f;
            hTitle.style.marginBottom = 0;
            historyHeader.Add(hTitle);
            historyHeader.Add(new Button(() =>
            {
                StellarMcpServer.ClearHistory();
                RefreshMcpLiveUi();
            }) { text = L("清空", "Clear"), style = { width = 64, height = 22 } });
            historyCard.Add(historyHeader);
            _historyContainer = new VisualElement();
            historyCard.Add(_historyContainer);
            scroll.Add(historyCard);

            return scroll;
        }

        private VisualElement BuildSkillsPane()
        {
            var scroll = new ScrollView
            {
                style = { flexGrow = 1f, paddingLeft = 16, paddingRight = 16, paddingTop = 14, paddingBottom = 16 }
            };

            VisualElement deployCard = CreateCard();
            deployCard.Add(CreateHeading(L(
                "一键启用 AI Skills（适配 Antigravity / Codex / Cursor）",
                "One-Click AI Skills Setup (Antigravity / Codex / Cursor)")));
            deployCard.Add(CreateBody(L(
                "Unity Project 窗口仅显示 Assets/ 目录，因此隐藏目录 .agents/skills/ 与根目录 AGENTS.md 在 Unity 内不可见。" +
                "点击下方按钮即可把随包自带的 6 个 2.0 领域 Skill 与 11 个 Python 3 自动化控制/审计脚本（.py）一键同步到工程根目录。",
                "The Unity Project window only shows Assets/, so .agents/skills/ and the root AGENTS.md are hidden inside Unity. " +
                "Click the button below to sync the 6 bundled 2.0 domain Skills and 11 Python 3 automation/audit scripts (.py) to the project root.")));

            _statusBadge = new Label
            {
                style = { marginTop = 8, marginBottom = 10, unityFontStyleAndWeight = FontStyle.Bold, whiteSpace = WhiteSpace.Normal }
            };
            deployCard.Add(_statusBadge);

            var buttonRow = new VisualElement { style = { flexDirection = FlexDirection.Row, marginBottom = 6 } };
            buttonRow.Add(new Button(OnClickDeploy)
            {
                text = L("一键部署 / 更新到工程根目录", "Deploy / Update to Project Root"),
                style = { height = 34, flexGrow = 1f, unityFontStyleAndWeight = FontStyle.Bold, marginRight = 8 }
            });
            buttonRow.Add(new Button(OnClickRevealFolder)
            {
                text = L("在资源管理器中打开目录", "Reveal in File Explorer"),
                style = { height = 34, width = 180 }
            });
            deployCard.Add(buttonRow);

            _actionFeedback = new Label { style = { color = SuccessColor, whiteSpace = WhiteSpace.Normal, fontSize = 11 } };
            deployCard.Add(_actionFeedback);
            scroll.Add(deployCard);

            VisualElement promptCard = CreateCard();
            promptCard.Add(CreateHeading(L(
                "常用 AI 开发提示词（点击复制后直接发给 AI）",
                "Common AI Prompts (Click Copy to Send to AI)")));
            AddPromptRow(promptCard,
                L("新建 MSV 模块 + 面板", "Create MSV Module + Panel"),
                L("请严格遵循 .agents/skills/stellarframework-core 与 stellarframework-ui，为我创建一个背包系统（IReadOnlyInventoryModel + InventoryModel + InventoryService + 继承 StellarUIPanel 的 InventoryPanel），使用 RegisterCleanup 防止事件泄漏。",
                  "Strictly follow .agents/skills/stellarframework-core and stellarframework-ui to create an inventory system (IReadOnlyInventoryModel + InventoryModel + InventoryService + InventoryPanel inheriting from StellarUIPanel), using RegisterCleanup to prevent event leaks."));
            AddPromptRow(promptCard,
                L("接入 HttpKit 2.0 鉴权与重试", "Integrate HttpKit 2.0 Auth & Retry"),
                L("请遵循 .agents/skills/stellarframework-gameplay-services，使用 HttpKit 2.0 实现带 BaseUrl、HttpRetryPolicy、401 刷新拦截器（使用 TryRefreshAuthToken 防止多账号串号）和 Logout 清理的网络层。",
                  "Follow .agents/skills/stellarframework-gameplay-services to build a network layer with HttpKit 2.0 using BaseUrl, HttpRetryPolicy, a 401 refresh interceptor (using TryRefreshAuthToken to prevent cross-account token mix-ups), and Logout cleanup."));
            AddPromptRow(promptCard,
                L("接入存档与对象池", "Integrate SaveKit & PoolKit"),
                L("请遵循 .agents/skills/stellarframework-gameplay-services，使用 SaveKit.RegisterSimple 注册玩家进度存档，并用 PoolKit.Spawn/Despawn 实现子弹预制体复用。",
                  "Follow .agents/skills/stellarframework-gameplay-services to register player progress with SaveKit.RegisterSimple and reuse bullet prefabs via PoolKit.Spawn/Despawn."));
            AddPromptRow(promptCard,
                L("全仓 Kit 联动、UI 排版与安全审计", "Full-Repo Kit Integration, UI Layout & Security Audit"),
                L("请先运行 .agents/skills/stellarframework-integration-and-security/scripts/security_and_integration_audit.py、stellarframework-ui/scripts/uikit_helper.py audit-layout 与 stellarframework-resources-hotupdate/scripts/reskit_helper.py audit，汇总跨 Kit 联动、UGUI 重叠/越界与商业安全风险并逐项修复。",
                  "Run .agents/skills/stellarframework-integration-and-security/scripts/security_and_integration_audit.py, stellarframework-ui/scripts/uikit_helper.py audit-layout, and stellarframework-resources-hotupdate/scripts/reskit_helper.py audit first, then summarize cross-Kit integration, UGUI overlap/overflow, and commercial security risks and fix them one by one."));
            scroll.Add(promptCard);

            VisualElement browserCard = CreateCard();
            browserCard.Add(CreateHeading(L(
                "内置 6 大领域 Skill（含 11 个 .py 自动化脚本）预览",
                "Preview Bundled 6 Domain Skills (with 11 .py Automation Scripts)")));

            var tabsRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, marginTop = 6, marginBottom = 10 } };
            for (int i = 0; i < AiSkillsDeployer.SkillNames.Length; i++)
            {
                string skillName = AiSkillsDeployer.SkillNames[i];
                string shortLabel = skillName.Replace("stellarframework-", string.Empty);
                tabsRow.Add(new Button(() =>
                {
                    _selectedSkill = skillName;
                    RefreshPreview();
                }) { text = shortLabel, style = { height = 26, marginRight = 6, marginBottom = 6, paddingLeft = 10, paddingRight = 10 } });
            }
            browserCard.Add(tabsRow);

            _previewTitle = new Label { style = { unityFontStyleAndWeight = FontStyle.Bold, color = AccentColor, marginBottom = 6 } };
            browserCard.Add(_previewTitle);

            _previewContent = new Label
            {
                style =
                {
                    whiteSpace = WhiteSpace.Normal, color = TextPrimary, fontSize = 11, backgroundColor = CodeBg,
                    paddingLeft = 10, paddingRight = 10, paddingTop = 10, paddingBottom = 10,
                    borderTopLeftRadius = 6, borderTopRightRadius = 6, borderBottomLeftRadius = 6, borderBottomRightRadius = 6
                }
            };
            browserCard.Add(_previewContent);
            scroll.Add(browserCard);

            return scroll;
        }

        private void AddClientTab(VisualElement container, string kind, string label)
        {
            container.Add(new Button(() =>
            {
                _selectedClientKind = kind;
                RefreshMcpConfigPreview();
            }) { text = label, style = { height = 24, marginRight = 6, marginBottom = 4, paddingLeft = 8, paddingRight = 8 } });
        }

        private void AddGroupToggle(VisualElement container, StellarMcpToolGroup group, string label)
        {
            var toggle = new Toggle(label) { value = StellarMcpSettings.IsGroupEnabled(group), style = { marginTop = 2 } };
            toggle.RegisterValueChangedCallback(evt =>
            {
                StellarMcpSettings.SetGroupEnabled(group, evt.newValue);
                RefreshMcpLiveUi();
            });
            container.Add(toggle);
        }

        private void HandleMcpStateChanged()
        {
            EditorApplication.delayCall += RefreshMcpLiveUi;
        }

        private void RefreshMcpLiveUi()
        {
            if (_mcpStatusText == null) return;

            bool running = StellarMcpServer.IsRunning;
            _mcpStatusDot.style.backgroundColor = running ? SuccessColor : ErrorColor;
            int enabledCount = StellarMcpTools.GetEnabledTools().Count;
            int totalCount = StellarMcpTools.GetAllTools().Count;

            _mcpStatusText.text = running
                ? L("运行中 · 端口 {0} · 已启用 {1}/{2} 个工具 · 累计 {3} 次请求",
                    "Running · Port {0} · {1}/{2} tools active · {3} requests",
                    StellarMcpServer.ActivePort, enabledCount, totalCount, StellarMcpServer.TotalProcessed)
                : L("已停止（端口池 10010-10019）{0}",
                    "Stopped (port pool 10010-10019) {0}",
                    string.IsNullOrEmpty(StellarMcpServer.LastError) ? string.Empty : " · " + StellarMcpServer.LastError);

            _toggleServerBtn.text = running ? L("停止服务", "Stop Server") : L("启动服务", "Start Server");
            _mcpUrlField.SetValueWithoutNotify(StellarMcpServer.McpUrl);
            _healthUrlField.SetValueWithoutNotify(StellarMcpServer.HealthUrl);

            RefreshMcpConfigPreview();
            RefreshMcpToolsList();
            RefreshMcpHistoryList();
        }

        private void RefreshMcpConfigPreview()
        {
            if (_configPreview != null)
            {
                _configPreview.SetValueWithoutNotify(StellarMcpServer.BuildClientConfigJson(_selectedClientKind));
            }
        }

        private void RefreshMcpToolsList()
        {
            if (_toolsContainer == null) return;
            _toolsContainer.Clear();

            IReadOnlyList<StellarMcpToolDescriptor> all = StellarMcpTools.GetAllTools();
            for (int i = 0; i < all.Count; i++)
            {
                StellarMcpToolDescriptor tool = all[i];
                bool active = StellarMcpTools.CanExecute(tool, out _);

                var row = new VisualElement
                {
                    style =
                    {
                        flexDirection = FlexDirection.Row, alignItems = Align.Center,
                        backgroundColor = CodeBg,
                        borderTopLeftRadius = 5, borderTopRightRadius = 5, borderBottomLeftRadius = 5, borderBottomRightRadius = 5,
                        paddingLeft = 8, paddingRight = 8, paddingTop = 5, paddingBottom = 5, marginBottom = 4,
                        opacity = active ? 1f : 0.45f
                    }
                };

                string tag = tool.Group == StellarMcpToolGroup.Runtime
                    ? (tool.IsWriteOperation ? "RT-W" : "RT-R")
                    : (tool.IsWriteOperation ? "WRITE" : "READ");
                Color tagColor = tool.Group == StellarMcpToolGroup.Runtime
                    ? AccentColor
                    : (tool.IsWriteOperation ? new Color(0.95f, 0.72f, 0.34f) : SuccessColor);

                row.Add(new Label(tag)
                {
                    style = { fontSize = 9, unityFontStyleAndWeight = FontStyle.Bold, width = 46, unityTextAlign = TextAnchor.MiddleCenter, color = tagColor, marginRight = 8 }
                });
                row.Add(new Label(tool.Name)
                {
                    style = { width = 195, unityFontStyleAndWeight = FontStyle.Bold, fontSize = 11, color = TextPrimary }
                });
                row.Add(new Label(tool.Description)
                {
                    style = { flexGrow = 1f, flexShrink = 1f, whiteSpace = WhiteSpace.Normal, fontSize = 10, color = TextMuted }
                });

                _toolsContainer.Add(row);
            }
        }

        private void RefreshMcpHistoryList()
        {
            if (_historyContainer == null) return;
            _historyContainer.Clear();

            IReadOnlyList<StellarMcpCallRecord> calls = StellarMcpServer.RecentCalls;
            if (calls.Count == 0)
            {
                _historyContainer.Add(new Label(L("暂无调用记录。连接任意 MCP 客户端后将在此实时显示。", "No MCP calls yet. Connect any MCP client to see live activity here."))
                {
                    style = { fontSize = 11, color = TextMuted }
                });
                return;
            }

            for (int i = calls.Count - 1; i >= 0; i--)
            {
                StellarMcpCallRecord rec = calls[i];
                string target = string.IsNullOrEmpty(rec.ToolName) ? rec.Method : $"{rec.Method} -> {rec.ToolName}";
                string statusTag = rec.Success ? "[OK]" : "[ERR]";
                _historyContainer.Add(new Label($"[{rec.Timestamp}] {statusTag} {target} ({rec.ElapsedMs}ms) - {rec.Summary}")
                {
                    style = { fontSize = 11, color = rec.Success ? SuccessColor : ErrorColor, marginBottom = 3, whiteSpace = WhiteSpace.Normal }
                });
            }
        }

        private void SetMcpFeedback(string message, bool ok)
        {
            if (_mcpFeedbackLabel == null) return;
            _mcpFeedbackLabel.style.color = ok ? SuccessColor : ErrorColor;
            _mcpFeedbackLabel.text = message;
        }

        private void OnClickDeploy()
        {
            AiSkillsDeployer.DeployResult result = AiSkillsDeployer.DeployToProjectRoot(overwriteExisting: true);
            _actionFeedback.style.color = result.Success ? SuccessColor : ErrorColor;
            _actionFeedback.text = result.Message;
            RefreshStatus();
        }

        private void OnClickRevealFolder()
        {
            string root = AiSkillsDeployer.GetProjectRoot();
            string skillsDir = Path.Combine(root, ".agents", "skills");
            string target = Directory.Exists(skillsDir) ? skillsDir : root;
            EditorUtility.RevealInFinder(target);
        }

        private void RefreshStatus()
        {
            if (_statusBadge == null) return;

            bool deployed = AiSkillsDeployer.IsDeployed();
            if (deployed)
            {
                _statusBadge.text = L(
                    "[已就绪] 已部署到工程根目录（AGENTS.md + 6 个 .agents/skills/stellarframework-* 与 11 个 .py 脚本）",
                    "[Ready] Deployed to project root (AGENTS.md + 6 .agents/skills/stellarframework-* & 11 .py scripts)");
                _statusBadge.style.color = SuccessColor;
            }
            else
            {
                _statusBadge.text = L(
                    "[未部署] 尚未部署到工程根目录 — 点击下方「一键部署」即可激活 AI Skills",
                    "[Not Deployed] Click \"Deploy / Update\" below to activate AI Skills");
                _statusBadge.style.color = new Color(0.95f, 0.72f, 0.34f);
            }
        }

        private void RefreshPreview()
        {
            if (_previewTitle == null || _previewContent == null) return;
            _previewTitle.text = L("当前查看：.agents/skills/{0}/SKILL.md", "Viewing: .agents/skills/{0}/SKILL.md", _selectedSkill);
            _previewContent.text = AiSkillsDeployer.ReadSkillPreview(_selectedSkill);
        }

        private void AddPromptRow(VisualElement container, string title, string promptText)
        {
            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginTop = 6 } };
            row.Add(new Label(L("{0}：{1}", "{0}: {1}", title, promptText))
            {
                style = { flexGrow = 1f, flexShrink = 1f, whiteSpace = WhiteSpace.Normal, color = TextMuted, fontSize = 11, marginRight = 8 }
            });
            row.Add(new Button(() =>
            {
                EditorGUIUtility.systemCopyBuffer = promptText;
                if (_actionFeedback != null)
                {
                    _actionFeedback.style.color = SuccessColor;
                    _actionFeedback.text = L("已复制提示词「{0}」到剪贴板。", "Copied prompt \"{0}\" to clipboard.", title);
                }
            }) { text = L("复制", "Copy"), style = { width = 56, height = 24 } });
            container.Add(row);
        }

        private static VisualElement CreateCard()
        {
            return new VisualElement
            {
                style =
                {
                    backgroundColor = CardBg,
                    borderTopColor = CardBorder, borderRightColor = CardBorder, borderBottomColor = CardBorder, borderLeftColor = CardBorder,
                    borderTopWidth = 1, borderRightWidth = 1, borderBottomWidth = 1, borderLeftWidth = 1,
                    borderTopLeftRadius = 8, borderTopRightRadius = 8, borderBottomLeftRadius = 8, borderBottomRightRadius = 8,
                    paddingLeft = 14, paddingRight = 14, paddingTop = 12, paddingBottom = 12, marginBottom = 12
                }
            };
        }

        private static Label CreateHeading(string text)
        {
            return new Label(text) { style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 13, color = TextPrimary, marginBottom = 4 } };
        }

        private static Label CreateBody(string text)
        {
            return new Label(text) { style = { whiteSpace = WhiteSpace.Normal, color = TextMuted, fontSize = 11 } };
        }
    }
}
#endif
