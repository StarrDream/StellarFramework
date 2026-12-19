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
    /// ToolsHub AI Skills 助手：可视化查看与一键部署 StellarFramework 2.0 原生 AI Skills。
    /// </summary>
    [StellarTool("AI Skills 助手", "Start Here", -250)]
    public sealed class AiSkillsHubModule : ToolModule
    {
        private static readonly Color CardBg = new Color(0.18f, 0.20f, 0.24f);
        private static readonly Color CardBorder = new Color(0.28f, 0.32f, 0.38f);
        private static readonly Color TextPrimary = new Color(0.95f, 0.97f, 0.99f);
        private static readonly Color TextMuted = new Color(0.72f, 0.77f, 0.84f);

        private Label _statusBadge;
        private Label _actionFeedback;
        private Label _previewTitle;
        private Label _previewContent;
        private string _selectedSkill = AiSkillsDeployer.SkillNames[0];

        public override string Icon => "d_UnityEditor.InspectorWindow";
        public override string Description => L(
            "查看并一键部署 StellarFramework 2.0 原生 AI Skills（AGENTS.md + .agents/skills/）到当前工程根目录。",
            "Browse and deploy bundled StellarFramework 2.0 AI Skills (AGENTS.md + .agents/skills/) to the current project root in one click.");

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

            // 顶部状态与一键部署卡片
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
                style =
                {
                    marginTop = 8,
                    marginBottom = 10,
                    unityFontStyleAndWeight = FontStyle.Bold,
                    whiteSpace = WhiteSpace.Normal
                }
            };
            deployCard.Add(_statusBadge);

            var buttonRow = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    marginBottom = 6
                }
            };

            var deployBtn = new Button(OnClickDeploy)
            {
                text = L("一键部署 / 更新到工程根目录", "Deploy / Update to Project Root"),
                style =
                {
                    height = 34,
                    flexGrow = 1f,
                    unityFontStyleAndWeight = FontStyle.Bold,
                    marginRight = 8
                }
            };
            buttonRow.Add(deployBtn);

            var revealBtn = new Button(OnClickRevealFolder)
            {
                text = L("在资源管理器中打开目录", "Reveal in File Explorer"),
                style =
                {
                    height = 34,
                    width = 180
                }
            };
            buttonRow.Add(revealBtn);
            deployCard.Add(buttonRow);

            _actionFeedback = new Label
            {
                style =
                {
                    color = new Color(0.62f, 0.92f, 0.72f),
                    whiteSpace = WhiteSpace.Normal,
                    fontSize = 11
                }
            };
            deployCard.Add(_actionFeedback);
            root.Add(deployCard);

            // 常用 AI 提示词快捷复制卡片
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
            root.Add(promptCard);

            // 6 个 Skill 实时浏览器
            VisualElement browserCard = CreateCard();
            browserCard.Add(CreateHeading(L(
                "内置 6 大领域 Skill（含 11 个 .py 自动化脚本）预览",
                "Preview Bundled 6 Domain Skills (with 11 .py Automation Scripts)")));

            var tabsRow = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    flexWrap = Wrap.Wrap,
                    marginTop = 6,
                    marginBottom = 10
                }
            };

            for (int i = 0; i < AiSkillsDeployer.SkillNames.Length; i++)
            {
                string skillName = AiSkillsDeployer.SkillNames[i];
                string shortLabel = skillName.Replace("stellarframework-", string.Empty);
                var tabBtn = new Button(() =>
                {
                    _selectedSkill = skillName;
                    RefreshPreview();
                })
                {
                    text = shortLabel,
                    style =
                    {
                        height = 26,
                        marginRight = 6,
                        marginBottom = 6,
                        paddingLeft = 10,
                        paddingRight = 10
                    }
                };
                tabsRow.Add(tabBtn);
            }

            browserCard.Add(tabsRow);

            _previewTitle = new Label
            {
                style =
                {
                    unityFontStyleAndWeight = FontStyle.Bold,
                    color = new Color(0.45f, 0.78f, 1.0f),
                    marginBottom = 6
                }
            };
            browserCard.Add(_previewTitle);

            _previewContent = new Label
            {
                style =
                {
                    whiteSpace = WhiteSpace.Normal,
                    color = TextPrimary,
                    fontSize = 11,
                    backgroundColor = new Color(0.12f, 0.13f, 0.16f),
                    paddingLeft = 10,
                    paddingRight = 10,
                    paddingTop = 10,
                    paddingBottom = 10,
                    borderTopLeftRadius = 6,
                    borderTopRightRadius = 6,
                    borderBottomLeftRadius = 6,
                    borderBottomRightRadius = 6
                }
            };
            browserCard.Add(_previewContent);
            root.Add(browserCard);

            RefreshStatus();
            RefreshPreview();
            return root;
        }

        private void OnClickDeploy()
        {
            AiSkillsDeployer.DeployResult result = AiSkillsDeployer.DeployToProjectRoot(overwriteExisting: true);
            _actionFeedback.style.color = result.Success
                ? new Color(0.62f, 0.92f, 0.72f)
                : new Color(1.0f, 0.56f, 0.52f);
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
            if (_statusBadge == null)
            {
                return;
            }

            bool deployed = AiSkillsDeployer.IsDeployed();
            if (deployed)
            {
                _statusBadge.text = L(
                    "● 状态：已部署到工程根目录（AGENTS.md + 6 个 .agents/skills/stellarframework-* 与 11 个 .py 脚本全部就绪）",
                    "● Status: Deployed to project root (AGENTS.md + 6 .agents/skills/stellarframework-* & 11 .py scripts ready)");
                _statusBadge.style.color = new Color(0.55f, 0.92f, 0.68f);
            }
            else
            {
                _statusBadge.text = L(
                    "○ 状态：尚未部署到工程根目录 — 点击下方「一键部署」即可激活 AI Skills",
                    "○ Status: Not yet deployed to project root — click \"Deploy / Update\" below to activate AI Skills");
                _statusBadge.style.color = new Color(1.0f, 0.80f, 0.45f);
            }
        }

        private void RefreshPreview()
        {
            if (_previewTitle == null || _previewContent == null)
            {
                return;
            }

            _previewTitle.text = L("当前查看：.agents/skills/{0}/SKILL.md", "Viewing: .agents/skills/{0}/SKILL.md", _selectedSkill);
            _previewContent.text = AiSkillsDeployer.ReadSkillPreview(_selectedSkill);
        }

        private void AddPromptRow(VisualElement container, string title, string promptText)
        {
            var row = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    alignItems = Align.Center,
                    marginTop = 6
                }
            };
            var label = new Label(L("{0}：{1}", "{0}: {1}", title, promptText))
            {
                style =
                {
                    flexGrow = 1f,
                    flexShrink = 1f,
                    whiteSpace = WhiteSpace.Normal,
                    color = TextMuted,
                    fontSize = 11,
                    marginRight = 8
                }
            };
            var copyBtn = new Button(() =>
            {
                EditorGUIUtility.systemCopyBuffer = promptText;
                if (_actionFeedback != null)
                {
                    _actionFeedback.style.color = new Color(0.62f, 0.92f, 0.72f);
                    _actionFeedback.text = L("已复制提示词「{0}」到剪贴板。", "Copied prompt \"{0}\" to clipboard.", title);
                }
            })
            {
                text = L("复制", "Copy"),
                style = { width = 56, height = 24 }
            };
            row.Add(label);
            row.Add(copyBtn);
            container.Add(row);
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
                    marginBottom = 4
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
