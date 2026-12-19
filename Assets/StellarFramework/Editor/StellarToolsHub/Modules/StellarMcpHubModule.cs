using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace StellarFramework.Editor.Modules
{
    /// <summary>
    /// StellarFramework 专属 MCP 控制面板：服务状态、地址复制、客户端一键配置、功能分组开关与实时调用日志。
    /// </summary>
    [StellarTool("Stellar MCP 服务", "Start Here", -240)]
    public sealed class StellarMcpHubModule : ToolModule
    {
        private Label _statusText;
        private VisualElement _statusDot;
        private TextField _mcpUrlField;
        private TextField _healthUrlField;
        private Button _toggleServerBtn;
        private Label _feedbackLabel;
        private TextField _configPreview;
        private VisualElement _toolsContainer;
        private VisualElement _historyContainer;
        private string _selectedClientKind = "standard";

        public override string Icon => "d_NetworkAnimator Icon";
        public override string Description => L(
            "管理 StellarFramework 专属本地 MCP 服务（Streamable HTTP），一键复制接入地址与客户端配置，按需控制只读模式与工具分组。",
            "Manage the local StellarFramework MCP server (Streamable HTTP), copy endpoint & client configs, and control read-only mode or tool groups.");

        public override void OnEnable()
        {
            StellarMcpServer.OnStateChanged += HandleStateChanged;
            StellarMcpSettings.OnSettingsChanged += HandleStateChanged;
        }

        public override void OnDisable()
        {
            StellarMcpServer.OnStateChanged -= HandleStateChanged;
            StellarMcpSettings.OnSettingsChanged -= HandleStateChanged;
        }

        public override void OnGUI()
        {
        }

        public override VisualElement CreateView()
        {
            bool dark = EditorGUIUtility.isProSkin;
            Color cardBg = dark ? new Color(0.16f, 0.17f, 0.20f) : new Color(0.96f, 0.97f, 0.98f);
            Color cardBorder = dark ? new Color(0.24f, 0.26f, 0.31f) : new Color(0.80f, 0.82f, 0.86f);
            Color textPrimary = dark ? new Color(0.93f, 0.94f, 0.96f) : new Color(0.12f, 0.13f, 0.16f);
            Color textMuted = dark ? new Color(0.66f, 0.70f, 0.76f) : new Color(0.38f, 0.41f, 0.46f);
            Color codeBg = dark ? new Color(0.10f, 0.11f, 0.13f) : new Color(0.91f, 0.92f, 0.94f);

            var root = new ScrollView
            {
                style =
                {
                    flexGrow = 1f,
                    paddingLeft = 16,
                    paddingRight = 16,
                    paddingTop = 14,
                    paddingBottom = 18
                }
            };

            // 1. Server Status & Quick URL Card
            VisualElement statusCard = CreateCard(cardBg, cardBorder);
            statusCard.Add(CreateHeading(L("MCP 服务状态与接入地址", "MCP Server Status & Endpoints"), textPrimary));

            var statusRow = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    alignItems = Align.Center,
                    marginBottom = 10
                }
            };

            _statusDot = new VisualElement
            {
                style =
                {
                    width = 10,
                    height = 10,
                    borderTopLeftRadius = 5,
                    borderTopRightRadius = 5,
                    borderBottomLeftRadius = 5,
                    borderBottomRightRadius = 5,
                    marginRight = 8
                }
            };
            statusRow.Add(_statusDot);

            _statusText = new Label
            {
                style =
                {
                    flexGrow = 1f,
                    unityFontStyleAndWeight = FontStyle.Bold,
                    color = textPrimary,
                    fontSize = 12
                }
            };
            statusRow.Add(_statusText);

            _toggleServerBtn = new Button(() =>
            {
                if (StellarMcpServer.IsRunning) StellarMcpServer.Stop();
                else StellarMcpServer.Start(StellarMcpSettings.PreferredPort);
                RefreshLiveUi();
            })
            {
                style = { height = 26, minWidth = 96, marginRight = 6 }
            };
            statusRow.Add(_toggleServerBtn);

            var restartBtn = new Button(() =>
            {
                StellarMcpServer.Restart(StellarMcpSettings.PreferredPort);
                SetFeedback(L("已重启 Stellar MCP 服务。", "Restarted Stellar MCP server."), true);
                RefreshLiveUi();
            })
            {
                text = L("重启", "Restart"),
                style = { height = 26, width = 70 }
            };
            statusRow.Add(restartBtn);
            statusCard.Add(statusRow);

            // MCP Endpoint Row
            var mcpRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginBottom = 6 } };
            _mcpUrlField = new TextField(L("MCP 地址", "MCP Endpoint")) { isReadOnly = true, style = { flexGrow = 1f, marginRight = 6 } };
            mcpRow.Add(_mcpUrlField);
            mcpRow.Add(new Button(() =>
            {
                EditorGUIUtility.systemCopyBuffer = StellarMcpServer.McpUrl;
                SetFeedback(L("已复制 MCP 地址：{0}", "Copied MCP URL: {0}", StellarMcpServer.McpUrl), true);
            }) { text = L("复制地址", "Copy URL"), style = { width = 88, height = 24 } });
            statusCard.Add(mcpRow);

            // Health Endpoint Row
            var healthRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginBottom = 4 } };
            _healthUrlField = new TextField(L("健康检查", "Health URL")) { isReadOnly = true, style = { flexGrow = 1f, marginRight = 6 } };
            healthRow.Add(_healthUrlField);
            healthRow.Add(new Button(() =>
            {
                EditorGUIUtility.systemCopyBuffer = StellarMcpServer.HealthUrl;
                SetFeedback(L("已复制健康检查地址：{0}", "Copied Health URL: {0}", StellarMcpServer.HealthUrl), true);
            }) { text = L("复制", "Copy"), style = { width = 56, height = 24, marginRight = 4 } });
            healthRow.Add(new Button(() => Application.OpenURL(StellarMcpServer.HealthUrl))
            {
                text = L("打开", "Open"),
                style = { width = 56, height = 24 }
            });
            statusCard.Add(healthRow);

            _feedbackLabel = new Label
            {
                style =
                {
                    fontSize = 11,
                    color = new Color(0.36f, 0.79f, 0.54f),
                    marginTop = 4,
                    whiteSpace = WhiteSpace.Normal
                }
            };
            statusCard.Add(_feedbackLabel);
            root.Add(statusCard);

            // 2. Client Config Snippet Card
            VisualElement configCard = CreateCard(cardBg, cardBorder);
            configCard.Add(CreateHeading(L("AI 客户端快捷配置（一键复制）", "Quick AI Client Setup (One-Click Copy)"), textPrimary));
            configCard.Add(CreateBody(L(
                "将下方配置粘贴到 Antigravity、Cursor、Claude Code 或 Codex 的 MCP 配置中，即可直连当前 Unity 工程的 StellarFramework 专属工具。",
                "Paste the snippet below into Antigravity, Cursor, Claude Code, or Codex MCP settings to connect directly to this Unity project."), textMuted));

            var clientTabRow = new VisualElement
            {
                style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, marginTop = 8, marginBottom = 6 }
            };
            AddClientTab(clientTabRow, "standard", "Antigravity / Cursor (JSON)");
            AddClientTab(clientTabRow, "claude_cli", "Claude Code (CLI)");
            AddClientTab(clientTabRow, "codex_cli", "Codex (CLI)");
            clientTabRow.Add(new VisualElement { style = { flexGrow = 1f } });
            clientTabRow.Add(new Button(() =>
            {
                string snippet = StellarMcpServer.BuildClientConfigJson(_selectedClientKind);
                EditorGUIUtility.systemCopyBuffer = snippet;
                SetFeedback(L("已复制客户端 MCP 配置到剪贴板。", "Copied MCP client config to clipboard."), true);
            }) { text = L("复制配置", "Copy Config"), style = { height = 24, paddingLeft = 10, paddingRight = 10 } });
            configCard.Add(clientTabRow);

            _configPreview = new TextField
            {
                isReadOnly = true,
                multiline = true,
                style =
                {
                    fontSize = 11,
                    backgroundColor = codeBg,
                    minHeight = 96
                }
            };
            configCard.Add(_configPreview);
            root.Add(configCard);

            // 3. MCP Feature & Security Settings Card
            VisualElement settingsCard = CreateCard(cardBg, cardBorder);
            settingsCard.Add(CreateHeading(L("功能开关与安全策略", "Capabilities & Safety Policy"), textPrimary));

            var portRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginTop = 4, marginBottom = 8 } };
            var portField = new IntegerField(L("监听端口", "Listen Port"))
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
                if (StellarMcpServer.IsRunning)
                {
                    StellarMcpServer.Restart(port);
                }
                SetFeedback(L("端口已更新为 {0}。", "Port updated to {0}.", port), true);
                RefreshLiveUi();
            }) { text = L("应用端口", "Apply Port"), style = { width = 92, height = 24 } });
            settingsCard.Add(portRow);

            var autoStartToggle = new Toggle(L("Unity 启动时自动开启 Stellar MCP 服务", "Auto-start Stellar MCP server on Unity startup"))
            {
                value = StellarMcpSettings.AutoStart
            };
            autoStartToggle.RegisterValueChangedCallback(evt => StellarMcpSettings.AutoStart = evt.newValue);
            settingsCard.Add(autoStartToggle);

            var readOnlyToggle = new Toggle(L("只读安全模式（开启后禁止写入类工具，如生成脚本、部署 Skills、刷新资产）", "Read-Only Safety Mode (blocks mutating tools like scaffolding, deploying skills, refreshing assets)"))
            {
                value = StellarMcpSettings.ReadOnlyMode,
                style = { marginTop = 4, marginBottom = 8 }
            };
            readOnlyToggle.RegisterValueChangedCallback(evt =>
            {
                StellarMcpSettings.ReadOnlyMode = evt.newValue;
                RefreshLiveUi();
            });
            settingsCard.Add(readOnlyToggle);

            AddGroupToggle(settingsCard, StellarMcpToolGroup.Inspection,
                L("工程与框架检视工具（框架信息、Kit 列表、MSV 扫描、控制台日志、更新查询）", "Inspection Tools (framework info, Kits, MSV scan, console logs, update status)"));
            AddGroupToggle(settingsCard, StellarMcpToolGroup.Documentation,
                L("框架文档与 AI Skills 检索工具（搜索/读取 FrameworkDoc、查看 Skills）", "Documentation & AI Skills Tools (search/read FrameworkDoc, list Skills)"));
            AddGroupToggle(settingsCard, StellarMcpToolGroup.Audit,
                L("MSV 边界静态审计工具（检测 View 越权访问与只读契约违规）", "MSV Boundary Audit Tools (static check for View/Model contract violations)"));
            AddGroupToggle(settingsCard, StellarMcpToolGroup.Actions,
                L("写入与编辑器操作工具（部署 AI Skills、生成 MSV 脚手架、打开 ToolsHub 模块、刷新资产）", "Action & Scaffolding Tools (deploy AI Skills, scaffold MSV module, open ToolsHub, refresh assets)"));

            _toolsContainer = new VisualElement { style = { marginTop = 10 } };
            settingsCard.Add(_toolsContainer);
            root.Add(settingsCard);

            // 4. Recent Calls Log Card
            VisualElement historyCard = CreateCard(cardBg, cardBorder);
            var historyHeader = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginBottom = 6 } };
            var hTitle = CreateHeading(L("最近 MCP 调用记录", "Recent MCP Calls"), textPrimary);
            hTitle.style.flexGrow = 1f;
            hTitle.style.marginBottom = 0;
            historyHeader.Add(hTitle);
            historyHeader.Add(new Button(() =>
            {
                StellarMcpServer.ClearHistory();
                RefreshLiveUi();
            }) { text = L("清空", "Clear"), style = { width = 64, height = 22 } });
            historyCard.Add(historyHeader);

            _historyContainer = new VisualElement();
            historyCard.Add(_historyContainer);
            root.Add(historyCard);

            RefreshLiveUi();
            return root;
        }

        private void AddClientTab(VisualElement container, string kind, string label)
        {
            var btn = new Button(() =>
            {
                _selectedClientKind = kind;
                RefreshConfigPreview();
            })
            {
                text = label,
                style = { height = 24, marginRight = 6, marginBottom = 4, paddingLeft = 8, paddingRight = 8 }
            };
            container.Add(btn);
        }

        private void AddGroupToggle(VisualElement container, StellarMcpToolGroup group, string label)
        {
            var toggle = new Toggle(label)
            {
                value = StellarMcpSettings.IsGroupEnabled(group),
                style = { marginTop = 2 }
            };
            toggle.RegisterValueChangedCallback(evt =>
            {
                StellarMcpSettings.SetGroupEnabled(group, evt.newValue);
                RefreshLiveUi();
            });
            container.Add(toggle);
        }

        private void HandleStateChanged()
        {
            EditorApplication.delayCall += RefreshLiveUi;
        }

        private void RefreshLiveUi()
        {
            if (_statusText == null)
            {
                return;
            }

            bool running = StellarMcpServer.IsRunning;
            _statusDot.style.backgroundColor = running ? new Color(0.36f, 0.79f, 0.54f) : new Color(0.93f, 0.44f, 0.44f);
            int enabledCount = StellarMcpTools.GetEnabledTools().Count;
            int totalCount = StellarMcpTools.GetAllTools().Count;

            _statusText.text = running
                ? L("运行中 · 端口 {0} · 已启用 {1}/{2} 个工具 · 累计处理 {3} 次请求",
                    "Running · Port {0} · {1}/{2} tools active · {3} requests handled",
                    StellarMcpServer.ActivePort, enabledCount, totalCount, StellarMcpServer.TotalProcessed)
                : L("已停止（默认端口 {0}）{1}",
                    "Stopped (preferred port {0}) {1}",
                    StellarMcpSettings.PreferredPort,
                    string.IsNullOrEmpty(StellarMcpServer.LastError) ? string.Empty : " · " + StellarMcpServer.LastError);

            _toggleServerBtn.text = running ? L("停止服务", "Stop Server") : L("启动服务", "Start Server");
            _mcpUrlField.SetValueWithoutNotify(StellarMcpServer.McpUrl);
            _healthUrlField.SetValueWithoutNotify(StellarMcpServer.HealthUrl);

            RefreshConfigPreview();
            RefreshToolsList();
            RefreshHistoryList();
        }

        private void RefreshConfigPreview()
        {
            if (_configPreview != null)
            {
                _configPreview.SetValueWithoutNotify(StellarMcpServer.BuildClientConfigJson(_selectedClientKind));
            }
        }

        private void RefreshToolsList()
        {
            if (_toolsContainer == null) return;
            _toolsContainer.Clear();

            bool dark = EditorGUIUtility.isProSkin;
            Color rowBg = dark ? new Color(0.12f, 0.13f, 0.16f) : new Color(0.92f, 0.93f, 0.95f);
            Color textPrimary = dark ? new Color(0.92f, 0.94f, 0.96f) : new Color(0.12f, 0.13f, 0.16f);
            Color textMuted = dark ? new Color(0.64f, 0.68f, 0.74f) : new Color(0.40f, 0.43f, 0.48f);

            IReadOnlyList<StellarMcpToolDescriptor> all = StellarMcpTools.GetAllTools();
            for (int i = 0; i < all.Count; i++)
            {
                StellarMcpToolDescriptor tool = all[i];
                bool active = StellarMcpTools.CanExecute(tool, out _);

                var row = new VisualElement
                {
                    style =
                    {
                        flexDirection = FlexDirection.Row,
                        alignItems = Align.Center,
                        backgroundColor = rowBg,
                        borderTopLeftRadius = 5,
                        borderTopRightRadius = 5,
                        borderBottomLeftRadius = 5,
                        borderBottomRightRadius = 5,
                        paddingLeft = 8,
                        paddingRight = 8,
                        paddingTop = 5,
                        paddingBottom = 5,
                        marginBottom = 4,
                        opacity = active ? 1f : 0.45f
                    }
                };

                var badge = new Label(tool.IsWriteOperation ? "WRITE" : "READ")
                {
                    style =
                    {
                        fontSize = 9,
                        unityFontStyleAndWeight = FontStyle.Bold,
                        width = 44,
                        unityTextAlign = TextAnchor.MiddleCenter,
                        color = tool.IsWriteOperation ? new Color(0.95f, 0.72f, 0.34f) : new Color(0.36f, 0.79f, 0.54f),
                        marginRight = 8
                    }
                };
                row.Add(badge);

                var nameLabel = new Label(tool.Name)
                {
                    style =
                    {
                        width = 185,
                        unityFontStyleAndWeight = FontStyle.Bold,
                        fontSize = 11,
                        color = textPrimary
                    }
                };
                row.Add(nameLabel);

                var descLabel = new Label(tool.Description)
                {
                    style =
                    {
                        flexGrow = 1f,
                        flexShrink = 1f,
                        whiteSpace = WhiteSpace.Normal,
                        fontSize = 10,
                        color = textMuted
                    }
                };
                row.Add(descLabel);

                _toolsContainer.Add(row);
            }
        }

        private void RefreshHistoryList()
        {
            if (_historyContainer == null) return;
            _historyContainer.Clear();

            bool dark = EditorGUIUtility.isProSkin;
            Color textMuted = dark ? new Color(0.66f, 0.70f, 0.76f) : new Color(0.38f, 0.41f, 0.46f);

            IReadOnlyList<StellarMcpCallRecord> calls = StellarMcpServer.RecentCalls;
            if (calls.Count == 0)
            {
                _historyContainer.Add(new Label(L("暂无调用记录。连接任意 MCP 客户端后将在此实时显示。", "No MCP calls yet. Connect any MCP client to see live activity here."))
                {
                    style = { fontSize = 11, color = textMuted }
                });
                return;
            }

            for (int i = calls.Count - 1; i >= 0; i--)
            {
                StellarMcpCallRecord rec = calls[i];
                string target = string.IsNullOrEmpty(rec.ToolName) ? rec.Method : $"{rec.Method} → {rec.ToolName}";
                var line = new Label($"[{rec.Timestamp}] {(rec.Success ? "✓" : "✕")} {target} ({rec.ElapsedMs}ms) — {rec.Summary}")
                {
                    style =
                    {
                        fontSize = 11,
                        color = rec.Success ? new Color(0.55f, 0.88f, 0.68f) : new Color(0.95f, 0.52f, 0.52f),
                        marginBottom = 3,
                        whiteSpace = WhiteSpace.Normal
                    }
                };
                _historyContainer.Add(line);
            }
        }

        private void SetFeedback(string message, bool ok)
        {
            if (_feedbackLabel == null) return;
            _feedbackLabel.style.color = ok ? new Color(0.36f, 0.79f, 0.54f) : new Color(0.93f, 0.44f, 0.44f);
            _feedbackLabel.text = message;
        }

        private static VisualElement CreateCard(Color bg, Color border)
        {
            return new VisualElement
            {
                style =
                {
                    backgroundColor = bg,
                    borderTopColor = border,
                    borderRightColor = border,
                    borderBottomColor = border,
                    borderLeftColor = border,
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

        private static Label CreateHeading(string text, Color color)
        {
            return new Label(text)
            {
                style =
                {
                    unityFontStyleAndWeight = FontStyle.Bold,
                    fontSize = 13,
                    color = color,
                    marginBottom = 6
                }
            };
        }

        private static Label CreateBody(string text, Color color)
        {
            return new Label(text)
            {
                style =
                {
                    whiteSpace = WhiteSpace.Normal,
                    fontSize = 11,
                    color = color
                }
            };
        }
    }
}
