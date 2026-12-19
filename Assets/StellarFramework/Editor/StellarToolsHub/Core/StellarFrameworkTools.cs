using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace StellarFramework.Editor
{
    public class StellarFrameworkTools : EditorWindow
    {
        private static readonly string[] PreferredGroupOrder =
        {
            "Start Here",
            "资源管理",
            "框架核心",
            "热更新",
            "生产力",
            "常用工具"
        };

        private static bool IsDark => EditorGUIUtility.isProSkin;
        private static Color Accent => IsDark ? new Color(0.36f, 0.61f, 1.00f) : new Color(0.15f, 0.39f, 0.85f);
        private static Color AccentDark => IsDark ? new Color(0.16f, 0.35f, 0.64f) : new Color(0.80f, 0.88f, 0.99f);
        private static Color SuccessColor => IsDark ? new Color(0.36f, 0.79f, 0.54f) : new Color(0.12f, 0.54f, 0.30f);
        private static Color ErrorColor => IsDark ? new Color(0.93f, 0.44f, 0.44f) : new Color(0.77f, 0.23f, 0.23f);
        private static Color WarningColor => IsDark ? new Color(0.90f, 0.71f, 0.31f) : new Color(0.60f, 0.42f, 0.00f);
        private static Color WindowBackground => IsDark ? new Color(0.10f, 0.11f, 0.13f) : new Color(0.89f, 0.90f, 0.92f);
        private static Color ChromeBackground => IsDark ? new Color(0.13f, 0.14f, 0.16f) : new Color(0.93f, 0.94f, 0.95f);
        private static Color CardBackground => IsDark ? new Color(0.16f, 0.17f, 0.20f) : new Color(0.97f, 0.97f, 0.98f);
        private static Color CardBackgroundSoft => IsDark ? new Color(0.19f, 0.20f, 0.24f) : new Color(0.92f, 0.93f, 0.95f);
        private static Color InputBackground => IsDark ? new Color(0.09f, 0.10f, 0.11f) : new Color(1.00f, 1.00f, 1.00f);
        private static Color BorderColor => IsDark ? new Color(0.24f, 0.26f, 0.31f) : new Color(0.80f, 0.82f, 0.85f);
        private static Color TextPrimary => IsDark ? new Color(0.93f, 0.94f, 0.96f) : new Color(0.12f, 0.13f, 0.16f);
        private static Color TextSecondary => IsDark ? new Color(0.68f, 0.71f, 0.77f) : new Color(0.38f, 0.41f, 0.46f);

        [MenuItem("StellarFramework/Tools Hub %#t")]
        public static void ShowWindow()
        {
            StellarFrameworkTools window = GetWindow<StellarFrameworkTools>("Tools Hub");
            window.minSize = new Vector2(1020, 680);
            window.Show();
        }

        public readonly struct ToolModuleDescriptor
        {
            public readonly string Group;
            public readonly string Title;
            public readonly int Order;
            public readonly Type ModuleType;

            public ToolModuleDescriptor(string group, string title, int order, Type moduleType)
            {
                Group = group;
                Title = title;
                Order = order;
                ModuleType = moduleType;
            }
        }

        private readonly List<ToolModule> _allModules = new List<ToolModule>();

        public static void OpenModule<T>() where T : ToolModule
        {
            OpenModule(typeof(T));
        }

        public static void OpenModule(Type moduleType)
        {
            if (moduleType == null)
            {
                return;
            }

            ShowWindow();
            var window = GetWindow<StellarFrameworkTools>();
            ToolModule module = window._allModules.FirstOrDefault(item => item.GetType() == moduleType);
            if (module != null)
            {
                window.SelectModule(module);
                window.Focus();
            }
        }

        /// <summary>
        /// 返回当前工程已加载且满足依赖约束的 ToolsHub 模块元数据，供 Scene 悬浮栏、MCP 与右键快捷菜单复用。
        /// </summary>
        public static IReadOnlyList<ToolModuleDescriptor> GetAvailableModules(params string[] groups)
        {
            HashSet<string> groupFilter = groups != null && groups.Length > 0
                ? new HashSet<string>(groups, StringComparer.Ordinal)
                : null;

            var list = new List<ToolModuleDescriptor>();
            foreach (Type type in GetToolModuleTypes())
            {
                if (type == null || type.IsAbstract)
                {
                    continue;
                }

                StellarToolAttribute attr = type.GetCustomAttribute<StellarToolAttribute>();
                if (attr == null || !IsModuleAvailable(attr))
                {
                    continue;
                }

                if (groupFilter != null && !groupFilter.Contains(attr.Group))
                {
                    continue;
                }

                list.Add(new ToolModuleDescriptor(attr.Group, attr.Title, attr.Order, type));
            }

            return list
                .OrderBy(item => GetGroupOrder(item.Group))
                .ThenBy(item => item.Order)
                .ThenBy(item => item.Title, StringComparer.Ordinal)
                .ToArray();
        }

        private static readonly HashSet<string> DefaultCollapsedGroups = new HashSet<string>(StringComparer.Ordinal)
        {
            "生产力",
            "常用工具"
        };

        private Dictionary<string, List<ToolModule>> _groupedModules = new Dictionary<string, List<ToolModule>>();
        private readonly Dictionary<ToolModule, Button> _moduleButtons = new Dictionary<ToolModule, Button>();
        private readonly Dictionary<string, bool> _groupFoldoutStates = new Dictionary<string, bool>(StringComparer.Ordinal);

        private ToolModule _currentModule;
        private string _search = string.Empty;
        private bool _settingsDrawerOpen;
        private bool _reorderMode;
        private string _updateFeedback = string.Empty;

        // Topbar live widgets
        private VisualElement _mcpStatusDot;
        private TextField _mcpUrlField;
        private Button _mcpCopyBtn;
        private VisualElement _mcpSwitchTrack;
        private VisualElement _mcpSwitchKnob;
        private Label _mcpStatusLabel;
        private Button _mcpModeBadge;

        // Update banner widgets
        private VisualElement _updateBanner;
        private Label _updateBannerMessage;
        private Button _updateNowBtn;
        private Button _updateViewBtn;
        private Button _updateIgnoreBtn;

        // Main pane widgets
        private ToolbarSearchField _searchField;
        private ScrollView _sidebarScrollView;
        private Label _moduleTitleLabel;
        private Label _moduleGroupBadge;
        private Label _moduleDescriptionLabel;
        private VisualElement _contentHost;

        // Footer & drawer widgets
        private Label _footerStatsLabel;
        private VisualElement _drawerOverlay;
        private Label _drawerUpdateStatusLabel;

        private bool _legacyStylesReady;
        private GUIStyle _sidebarButtonStyle;

        public GUIStyle SectionHeaderStyle { get; private set; }
        public GUIStyle PrimaryButtonStyle { get; private set; }
        public GUIStyle DangerButtonStyle { get; private set; }
        public GUIStyle GhostButtonStyle { get; private set; }
        public GUIStyle SidebarButtonStyle => _sidebarButtonStyle;

        private static string T(string zh, string en) => ToolsHubLocalization.T(zh, en);
        private static string T(string zh, string en, params object[] args) => ToolsHubLocalization.T(zh, en, args);

        private void OnEnable()
        {
            ToolsHubLocalization.OnLanguageChanged -= HandleLanguageChanged;
            ToolsHubLocalization.OnLanguageChanged += HandleLanguageChanged;
            StellarMcpServer.OnStateChanged -= HandleLiveStateChanged;
            StellarMcpServer.OnStateChanged += HandleLiveStateChanged;
            StellarMcpSettings.OnSettingsChanged -= HandleLiveStateChanged;
            StellarMcpSettings.OnSettingsChanged += HandleLiveStateChanged;
            StellarUpdateService.OnStateChanged -= HandleLiveStateChanged;
            StellarUpdateService.OnStateChanged += HandleLiveStateChanged;

            ScanAndRegisterModules(_currentModule?.Title);
            if (rootVisualElement != null && rootVisualElement.childCount > 0)
            {
                RebuildUi();
            }
        }

        private void OnDisable()
        {
            ToolsHubLocalization.OnLanguageChanged -= HandleLanguageChanged;
            StellarMcpServer.OnStateChanged -= HandleLiveStateChanged;
            StellarMcpSettings.OnSettingsChanged -= HandleLiveStateChanged;
            StellarUpdateService.OnStateChanged -= HandleLiveStateChanged;
            _currentModule?.OnDisable();
        }

        private void OnSelectionChange()
        {
            if (_currentModule == null)
            {
                return;
            }

            _currentModule.OnSelectionChange();
            _contentHost?.MarkDirtyRepaint();
        }

        public void CreateGUI()
        {
            RebuildUi();
        }

        private void HandleLanguageChanged(ToolsHubLanguage _)
        {
            RebuildUi();
        }

        private void HandleLiveStateChanged()
        {
            EditorApplication.delayCall += RefreshLiveBars;
        }

        public void EnsureLegacyStyles()
        {
            if (_legacyStylesReady)
            {
                return;
            }

            SectionHeaderStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 12,
                normal = { textColor = Accent },
                margin = new RectOffset(0, 0, 10, 4)
            };

            _sidebarButtonStyle = new GUIStyle(GUI.skin.button)
            {
                alignment = TextAnchor.MiddleLeft,
                fixedHeight = 32,
                fontSize = 12,
                margin = new RectOffset(2, 2, 1, 1),
                padding = new RectOffset(14, 10, 6, 6)
            };

            PrimaryButtonStyle = new GUIStyle(GUI.skin.button)
            {
                fixedHeight = 30,
                fontSize = 12,
                fontStyle = FontStyle.Bold
            };

            DangerButtonStyle = new GUIStyle(GUI.skin.button)
            {
                fixedHeight = 30,
                fontSize = 12
            };

            GhostButtonStyle = new GUIStyle(GUI.skin.button)
            {
                fixedHeight = 26,
                fontSize = 11
            };

            _legacyStylesReady = true;
        }

        private void RebuildUi()
        {
            if (rootVisualElement == null)
            {
                return;
            }

            rootVisualElement.Clear();
            rootVisualElement.style.flexGrow = 1f;
            rootVisualElement.style.flexDirection = FlexDirection.Column;
            rootVisualElement.style.backgroundColor = WindowBackground;
            rootVisualElement.style.paddingLeft = 10;
            rootVisualElement.style.paddingRight = 10;
            rootVisualElement.style.paddingTop = 8;
            rootVisualElement.style.paddingBottom = 8;

            rootVisualElement.Add(BuildTopBar());
            rootVisualElement.Add(BuildUpdateBanner());

            TwoPaneSplitView splitView = new TwoPaneSplitView(0, 268, TwoPaneSplitViewOrientation.Horizontal)
            {
                style =
                {
                    flexGrow = 1f,
                    marginTop = 8
                }
            };

            splitView.Add(BuildSidebarPane());
            splitView.Add(BuildContentPane());
            rootVisualElement.Add(splitView);
            rootVisualElement.Add(BuildFooter());

            _drawerOverlay = BuildSettingsDrawerOverlay();
            _drawerOverlay.style.display = _settingsDrawerOpen ? DisplayStyle.Flex : DisplayStyle.None;
            rootVisualElement.Add(_drawerOverlay);

            RefreshSidebar();
            RefreshContent();
            RefreshLiveBars();
        }

        private VisualElement BuildTopBar()
        {
            VisualElement topBar = new VisualElement
            {
                style =
                {
                    flexShrink = 0f,
                    flexDirection = FlexDirection.Row,
                    alignItems = Align.Center,
                    paddingLeft = 12,
                    paddingRight = 12,
                    paddingTop = 8,
                    paddingBottom = 8,
                    minHeight = 46,
                    backgroundColor = ChromeBackground,
                    borderTopLeftRadius = 10,
                    borderTopRightRadius = 10,
                    borderBottomLeftRadius = 10,
                    borderBottomRightRadius = 10,
                    borderTopColor = BorderColor,
                    borderRightColor = BorderColor,
                    borderBottomColor = BorderColor,
                    borderLeftColor = BorderColor,
                    borderTopWidth = 1,
                    borderRightWidth = 1,
                    borderBottomWidth = 1,
                    borderLeftWidth = 1
                }
            };

            // Brand + Version Pill
            var brand = new Label("StellarFramework")
            {
                style =
                {
                    unityFontStyleAndWeight = FontStyle.Bold,
                    fontSize = 15,
                    color = TextPrimary,
                    marginRight = 6
                }
            };
            topBar.Add(brand);

            var versionPill = new Label($"v{StellarUpdateService.CurrentVersion}")
            {
                style =
                {
                    fontSize = 10,
                    unityFontStyleAndWeight = FontStyle.Bold,
                    color = Accent,
                    backgroundColor = new Color(Accent.r, Accent.g, Accent.b, 0.14f),
                    borderTopColor = new Color(Accent.r, Accent.g, Accent.b, 0.35f),
                    borderRightColor = new Color(Accent.r, Accent.g, Accent.b, 0.35f),
                    borderBottomColor = new Color(Accent.r, Accent.g, Accent.b, 0.35f),
                    borderLeftColor = new Color(Accent.r, Accent.g, Accent.b, 0.35f),
                    borderTopWidth = 1,
                    borderRightWidth = 1,
                    borderBottomWidth = 1,
                    borderLeftWidth = 1,
                    borderTopLeftRadius = 10,
                    borderTopRightRadius = 10,
                    borderBottomLeftRadius = 10,
                    borderBottomRightRadius = 10,
                    paddingLeft = 7,
                    paddingRight = 7,
                    paddingTop = 2,
                    paddingBottom = 2,
                    marginRight = 12
                }
            };
            topBar.Add(versionPill);

            // MCP URL Pill (status dot + readonly url + copy button)
            var urlPill = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    alignItems = Align.Center,
                    flexGrow = 1f,
                    maxWidth = 360,
                    height = 28,
                    backgroundColor = InputBackground,
                    borderTopColor = BorderColor,
                    borderRightColor = BorderColor,
                    borderBottomColor = BorderColor,
                    borderLeftColor = BorderColor,
                    borderTopWidth = 1,
                    borderRightWidth = 1,
                    borderBottomWidth = 1,
                    borderLeftWidth = 1,
                    borderTopLeftRadius = 14,
                    borderTopRightRadius = 14,
                    borderBottomLeftRadius = 14,
                    borderBottomRightRadius = 14,
                    paddingLeft = 9,
                    paddingRight = 4,
                    marginRight = 10
                }
            };

            _mcpStatusDot = new VisualElement
            {
                style =
                {
                    width = 8,
                    height = 8,
                    flexShrink = 0f,
                    borderTopLeftRadius = 4,
                    borderTopRightRadius = 4,
                    borderBottomLeftRadius = 4,
                    borderBottomRightRadius = 4,
                    marginRight = 6
                }
            };
            urlPill.Add(_mcpStatusDot);

            _mcpUrlField = new TextField
            {
                isReadOnly = true,
                style =
                {
                    flexGrow = 1f,
                    flexShrink = 1f,
                    marginLeft = 0,
                    marginRight = 4,
                    fontSize = 11
                }
            };
            urlPill.Add(_mcpUrlField);

            _mcpCopyBtn = new Button(() =>
            {
                EditorGUIUtility.systemCopyBuffer = StellarMcpServer.McpUrl;
                _mcpCopyBtn.text = T("已复制", "Copied");
                _mcpCopyBtn.schedule.Execute(() =>
                {
                    if (_mcpCopyBtn != null) _mcpCopyBtn.text = T("复制", "Copy");
                }).StartingIn(1400);
            })
            {
                text = T("复制", "Copy"),
                tooltip = T("快捷复制 StellarFramework MCP 地址", "Copy StellarFramework MCP endpoint URL"),
                style =
                {
                    height = 20,
                    fontSize = 10,
                    paddingLeft = 8,
                    paddingRight = 8,
                    borderTopLeftRadius = 10,
                    borderTopRightRadius = 10,
                    borderBottomLeftRadius = 10,
                    borderBottomRightRadius = 10
                }
            };
            urlPill.Add(_mcpCopyBtn);
            topBar.Add(urlPill);

            // MCP Toggle Switch (UnitySkills-style pill toggle)
            _mcpSwitchTrack = new VisualElement
            {
                tooltip = T("开启或停止 StellarFramework MCP 服务", "Toggle StellarFramework MCP server"),
                style =
                {
                    width = 34,
                    height = 18,
                    flexShrink = 0f,
                    flexDirection = FlexDirection.Row,
                    alignItems = Align.Center,
                    paddingLeft = 2,
                    paddingRight = 2,
                    borderTopLeftRadius = 9,
                    borderTopRightRadius = 9,
                    borderBottomLeftRadius = 9,
                    borderBottomRightRadius = 9,
                    marginRight = 6
                }
            };
            _mcpSwitchKnob = new VisualElement
            {
                pickingMode = PickingMode.Ignore,
                style =
                {
                    width = 14,
                    height = 14,
                    backgroundColor = Color.white,
                    borderTopLeftRadius = 7,
                    borderTopRightRadius = 7,
                    borderBottomLeftRadius = 7,
                    borderBottomRightRadius = 7
                }
            };
            _mcpSwitchTrack.Add(_mcpSwitchKnob);
            _mcpSwitchTrack.RegisterCallback<ClickEvent>(_ =>
            {
                if (StellarMcpServer.IsRunning) StellarMcpServer.Stop();
                else StellarMcpServer.Start(StellarMcpSettings.PreferredPort);
                RefreshLiveBars();
            });
            topBar.Add(_mcpSwitchTrack);

            _mcpStatusLabel = new Label
            {
                style =
                {
                    fontSize = 11,
                    unityFontStyleAndWeight = FontStyle.Bold,
                    marginRight = 8
                }
            };
            topBar.Add(_mcpStatusLabel);

            // Read-Only / Read-Write Mode Badge
            _mcpModeBadge = new Button(() =>
            {
                StellarMcpSettings.ReadOnlyMode = !StellarMcpSettings.ReadOnlyMode;
                RefreshLiveBars();
            })
            {
                tooltip = T("点击切换 MCP 只读 / 读写权限模式", "Click to toggle MCP Read-Only / Read-Write mode"),
                style =
                {
                    height = 24,
                    fontSize = 10,
                    unityFontStyleAndWeight = FontStyle.Bold,
                    paddingLeft = 8,
                    paddingRight = 8,
                    marginRight = 8,
                    borderTopLeftRadius = 6,
                    borderTopRightRadius = 6,
                    borderBottomLeftRadius = 6,
                    borderBottomRightRadius = 6
                }
            };
            topBar.Add(_mcpModeBadge);

            topBar.Add(new VisualElement { style = { flexGrow = 1f } });

            // Refresh Modules Button (with native Unity icon)
            var refreshBtn = CreateIconTextButton(
                LoadEditorIcon("d_Refresh", "Refresh"),
                T("刷新", "Refresh"),
                T("刷新 ToolsHub 模块列表", "Refresh ToolsHub modules"),
                () =>
                {
                    string selectedTitle = _currentModule?.Title;
                    _currentModule?.OnDisable();
                    ScanAndRegisterModules(selectedTitle);
                    RebuildUi();
                },
                bold: false);
            refreshBtn.style.marginRight = 6;
            topBar.Add(refreshBtn);

            // Settings Drawer Button (with native Unity gear icon — avoids missing Unicode glyph □)
            var settingsBtn = CreateIconTextButton(
                LoadEditorIcon("d_SettingsIcon", "SettingsIcon", "d__Popup", "_Popup"),
                T("设置", "Settings"),
                T("打开 MCP、语言、排序与框架更新设置", "Open MCP, Language, Ordering & Framework Update Settings"),
                ToggleSettingsDrawer,
                bold: true);
            topBar.Add(settingsBtn);

            return topBar;
        }

        private VisualElement BuildUpdateBanner()
        {
            _updateBanner = new VisualElement
            {
                style =
                {
                    flexShrink = 0f,
                    flexDirection = FlexDirection.Row,
                    alignItems = Align.Center,
                    marginTop = 6,
                    paddingLeft = 12,
                    paddingRight = 10,
                    paddingTop = 6,
                    paddingBottom = 6,
                    backgroundColor = new Color(Accent.r, Accent.g, Accent.b, 0.14f),
                    borderTopColor = new Color(Accent.r, Accent.g, Accent.b, 0.38f),
                    borderRightColor = new Color(Accent.r, Accent.g, Accent.b, 0.38f),
                    borderBottomColor = new Color(Accent.r, Accent.g, Accent.b, 0.38f),
                    borderLeftColor = new Color(Accent.r, Accent.g, Accent.b, 0.38f),
                    borderTopWidth = 1,
                    borderRightWidth = 1,
                    borderBottomWidth = 1,
                    borderLeftWidth = 1,
                    borderTopLeftRadius = 8,
                    borderTopRightRadius = 8,
                    borderBottomLeftRadius = 8,
                    borderBottomRightRadius = 8,
                    display = DisplayStyle.None
                }
            };

            _updateBannerMessage = new Label
            {
                style =
                {
                    flexGrow = 1f,
                    flexShrink = 1f,
                    whiteSpace = WhiteSpace.Normal,
                    fontSize = 11,
                    unityFontStyleAndWeight = FontStyle.Bold,
                    color = TextPrimary,
                    marginRight = 8
                }
            };
            _updateBanner.Add(_updateBannerMessage);

            _updateNowBtn = new Button(() =>
            {
                _updateFeedback = T("正在通过 UPM 更新框架...", "Updating framework via UPM...");
                RefreshLiveBars();
                StellarUpdateService.StartUpdateToLatest((ok, msg) =>
                {
                    _updateFeedback = msg;
                    RefreshLiveBars();
                });
            })
            {
                text = T("立即更新", "Update Now"),
                style =
                {
                    height = 22,
                    fontSize = 11,
                    unityFontStyleAndWeight = FontStyle.Bold,
                    backgroundColor = Accent,
                    color = Color.white,
                    paddingLeft = 10,
                    paddingRight = 10,
                    marginRight = 6,
                    borderTopLeftRadius = 5,
                    borderTopRightRadius = 5,
                    borderBottomLeftRadius = 5,
                    borderBottomRightRadius = 5
                }
            };
            _updateBanner.Add(_updateNowBtn);

            _updateViewBtn = new Button(() =>
            {
                string url = StellarUpdateService.LatestRelease?.ReleaseUrl ?? StellarUpdateService.ReleasesPageUrl;
                Application.OpenURL(url);
            })
            {
                text = T("查看 Release", "View Release"),
                style =
                {
                    height = 22,
                    fontSize = 11,
                    paddingLeft = 8,
                    paddingRight = 8,
                    marginRight = 6,
                    borderTopLeftRadius = 5,
                    borderTopRightRadius = 5,
                    borderBottomLeftRadius = 5,
                    borderBottomRightRadius = 5
                }
            };
            _updateBanner.Add(_updateViewBtn);

            _updateIgnoreBtn = new Button(() =>
            {
                StellarUpdateService.IgnoreLatestUpdate();
                _updateFeedback = string.Empty;
                RefreshLiveBars();
            })
            {
                text = T("忽略此版本", "Ignore"),
                tooltip = T("不再提示当前新版本，直到发布更高版本", "Skip this version until a newer release is published"),
                style =
                {
                    height = 22,
                    fontSize = 11,
                    paddingLeft = 8,
                    paddingRight = 8,
                    borderTopLeftRadius = 5,
                    borderTopRightRadius = 5,
                    borderBottomLeftRadius = 5,
                    borderBottomRightRadius = 5
                }
            };
            _updateBanner.Add(_updateIgnoreBtn);

            return _updateBanner;
        }

        private VisualElement BuildSidebarPane()
        {
            VisualElement sidebarPane = CreateCardContainer();
            sidebarPane.style.flexGrow = 1f;
            sidebarPane.style.marginRight = 6;
            sidebarPane.style.paddingLeft = 10;
            sidebarPane.style.paddingRight = 10;
            sidebarPane.style.paddingTop = 10;
            sidebarPane.style.paddingBottom = 10;

            var headerRow = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    alignItems = Align.Center,
                    marginBottom = 8
                }
            };
            Label header = new Label(T("工具模块", "Tools"))
            {
                style =
                {
                    flexGrow = 1f,
                    unityFontStyleAndWeight = FontStyle.Bold,
                    fontSize = 13,
                    color = TextPrimary
                }
            };
            headerRow.Add(header);

            var reorderBtn = new Button(() =>
            {
                _reorderMode = !_reorderMode;
                RebuildUi();
            })
            {
                text = _reorderMode ? T("完成排序", "Done") : T("排序", "Reorder"),
                tooltip = T("自定义分组与工具模块显示顺序（自动保存到本地）", "Customize group and module display order (saved locally)"),
                style =
                {
                    height = 22,
                    fontSize = 10,
                    unityFontStyleAndWeight = _reorderMode ? FontStyle.Bold : FontStyle.Normal,
                    backgroundColor = _reorderMode ? Accent : CardBackgroundSoft,
                    color = _reorderMode ? Color.white : TextSecondary,
                    paddingLeft = 8,
                    paddingRight = 8,
                    borderTopLeftRadius = 5,
                    borderTopRightRadius = 5,
                    borderBottomLeftRadius = 5,
                    borderBottomRightRadius = 5
                }
            };
            headerRow.Add(reorderBtn);

            if (_reorderMode)
            {
                var resetOrderBtn = new Button(() =>
                {
                    ToolsHubOrderSettings.ResetAll(_groupedModules.Keys);
                    ApplyModuleOrdering();
                    RefreshSidebar();
                })
                {
                    text = T("重置", "Reset"),
                    tooltip = T("恢复默认常用顺序", "Restore default order"),
                    style =
                    {
                        height = 22,
                        fontSize = 10,
                        marginLeft = 4,
                        paddingLeft = 6,
                        paddingRight = 6,
                        borderTopLeftRadius = 5,
                        borderTopRightRadius = 5,
                        borderBottomLeftRadius = 5,
                        borderBottomRightRadius = 5
                    }
                };
                headerRow.Add(resetOrderBtn);
            }

            sidebarPane.Add(headerRow);

            _searchField = new ToolbarSearchField();
            _searchField.value = _search;
            _searchField.style.width = StyleKeyword.Auto;
            _searchField.RegisterValueChangedCallback(evt =>
            {
                _search = evt.newValue ?? string.Empty;
                RefreshSidebar();
            });
            sidebarPane.Add(_searchField);

            _sidebarScrollView = new ScrollView
            {
                style =
                {
                    flexGrow = 1f,
                    marginTop = 8
                }
            };
            sidebarPane.Add(_sidebarScrollView);

            return sidebarPane;
        }

        private VisualElement BuildContentPane()
        {
            VisualElement contentPane = new VisualElement
            {
                style =
                {
                    flexGrow = 1f,
                    marginLeft = 6
                }
            };

            VisualElement headerCard = CreateCardContainer();
            headerCard.style.flexGrow = 0f;
            headerCard.style.marginBottom = 8;
            headerCard.style.paddingTop = 12;
            headerCard.style.paddingBottom = 12;

            var titleRow = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    alignItems = Align.Center
                }
            };

            _moduleTitleLabel = new Label
            {
                style =
                {
                    unityFontStyleAndWeight = FontStyle.Bold,
                    fontSize = 16,
                    color = TextPrimary,
                    marginRight = 8
                }
            };
            titleRow.Add(_moduleTitleLabel);

            _moduleGroupBadge = new Label
            {
                style =
                {
                    fontSize = 10,
                    color = TextSecondary,
                    backgroundColor = CardBackgroundSoft,
                    paddingLeft = 7,
                    paddingRight = 7,
                    paddingTop = 2,
                    paddingBottom = 2,
                    borderTopLeftRadius = 8,
                    borderTopRightRadius = 8,
                    borderBottomLeftRadius = 8,
                    borderBottomRightRadius = 8
                }
            };
            titleRow.Add(_moduleGroupBadge);
            headerCard.Add(titleRow);

            _moduleDescriptionLabel = new Label
            {
                style =
                {
                    marginTop = 4,
                    fontSize = 11,
                    color = TextSecondary,
                    whiteSpace = WhiteSpace.Normal
                }
            };
            headerCard.Add(_moduleDescriptionLabel);
            contentPane.Add(headerCard);

            _contentHost = CreateCardContainer();
            _contentHost.style.flexGrow = 1f;
            _contentHost.style.paddingLeft = 0;
            _contentHost.style.paddingRight = 0;
            _contentHost.style.paddingTop = 0;
            _contentHost.style.paddingBottom = 0;
            contentPane.Add(_contentHost);

            return contentPane;
        }

        private VisualElement BuildFooter()
        {
            VisualElement footer = CreateCardContainer();
            footer.style.flexGrow = 0f;
            footer.style.flexDirection = FlexDirection.Row;
            footer.style.alignItems = Align.Center;
            footer.style.marginTop = 8;
            footer.style.paddingLeft = 12;
            footer.style.paddingRight = 12;
            footer.style.paddingTop = 6;
            footer.style.paddingBottom = 6;
            footer.style.backgroundColor = ChromeBackground;

            _footerStatsLabel = new Label
            {
                style =
                {
                    fontSize = 11,
                    color = TextSecondary
                }
            };
            footer.Add(_footerStatsLabel);

            footer.Add(new VisualElement { style = { flexGrow = 1f } });

            // Segmented Language Switch (中文 | EN)
            var langBox = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    alignItems = Align.Center,
                    backgroundColor = InputBackground,
                    borderTopColor = BorderColor,
                    borderRightColor = BorderColor,
                    borderBottomColor = BorderColor,
                    borderLeftColor = BorderColor,
                    borderTopWidth = 1,
                    borderRightWidth = 1,
                    borderBottomWidth = 1,
                    borderLeftWidth = 1,
                    borderTopLeftRadius = 6,
                    borderTopRightRadius = 6,
                    borderBottomLeftRadius = 6,
                    borderBottomRightRadius = 6,
                    paddingLeft = 2,
                    paddingRight = 2,
                    paddingTop = 2,
                    paddingBottom = 2,
                    marginRight = 8
                }
            };

            langBox.Add(CreateLangSegmentButton("中文", !ToolsHubLocalization.IsEnglish, () => ToolsHubLocalization.SetLanguage(ToolsHubLanguage.Chinese)));
            langBox.Add(CreateLangSegmentButton("EN", ToolsHubLocalization.IsEnglish, () => ToolsHubLocalization.SetLanguage(ToolsHubLanguage.English)));
            footer.Add(langBox);

            Button locateButton = new Button(() =>
            {
                string prefix = StellarFrameworkPathUtility.GetFrameworkAssetPrefix();
                Object obj = AssetDatabase.LoadAssetAtPath<Object>(prefix);
                if (obj)
                {
                    EditorGUIUtility.PingObject(obj);
                }
                else
                {
                    EditorUtility.RevealInFinder(StellarFrameworkPathUtility.GetFrameworkRootAbsolutePath());
                }
            })
            {
                text = T("定位框架目录", "Locate Framework"),
                style =
                {
                    height = 24,
                    fontSize = 11,
                    paddingLeft = 10,
                    paddingRight = 10,
                    borderTopLeftRadius = 6,
                    borderTopRightRadius = 6,
                    borderBottomLeftRadius = 6,
                    borderBottomRightRadius = 6
                }
            };
            footer.Add(locateButton);

            return footer;
        }

        private Button CreateLangSegmentButton(string label, bool active, Action onClick)
        {
            return new Button(onClick)
            {
                text = label,
                style =
                {
                    height = 20,
                    minWidth = 38,
                    fontSize = 10,
                    unityFontStyleAndWeight = active ? FontStyle.Bold : FontStyle.Normal,
                    backgroundColor = active ? Accent : Color.clear,
                    color = active ? Color.white : TextSecondary,
                    borderTopWidth = 0,
                    borderRightWidth = 0,
                    borderBottomWidth = 0,
                    borderLeftWidth = 0,
                    borderTopLeftRadius = 4,
                    borderTopRightRadius = 4,
                    borderBottomLeftRadius = 4,
                    borderBottomRightRadius = 4,
                    marginLeft = 0,
                    marginRight = 0,
                    paddingLeft = 6,
                    paddingRight = 6
                }
            };
        }

        private VisualElement BuildSettingsDrawerOverlay()
        {
            var overlay = new VisualElement
            {
                style =
                {
                    position = Position.Absolute,
                    left = 0,
                    right = 0,
                    top = 0,
                    bottom = 0,
                    flexDirection = FlexDirection.Row
                }
            };

            var scrim = new VisualElement
            {
                style =
                {
                    flexGrow = 1f,
                    backgroundColor = new Color(0f, 0f, 0f, 0.45f)
                }
            };
            scrim.RegisterCallback<ClickEvent>(_ => SetSettingsDrawerOpen(false));
            overlay.Add(scrim);

            var drawer = new VisualElement
            {
                style =
                {
                    width = 360,
                    flexShrink = 0f,
                    flexDirection = FlexDirection.Column,
                    backgroundColor = ChromeBackground,
                    borderLeftColor = BorderColor,
                    borderLeftWidth = 1
                }
            };

            // Drawer Header
            var header = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    alignItems = Align.Center,
                    paddingLeft = 16,
                    paddingRight = 12,
                    paddingTop = 12,
                    paddingBottom = 12,
                    borderBottomColor = BorderColor,
                    borderBottomWidth = 1
                }
            };
            header.Add(new Label(T("ToolsHub 设置", "ToolsHub Settings"))
            {
                style = { flexGrow = 1f, unityFontStyleAndWeight = FontStyle.Bold, fontSize = 14, color = TextPrimary }
            });
            header.Add(new Button(() => SetSettingsDrawerOpen(false))
            {
                text = "X",
                tooltip = T("关闭设置", "Close Settings"),
                style = { width = 26, height = 24, unityFontStyleAndWeight = FontStyle.Bold }
            });
            drawer.Add(header);

            // Drawer Body
            var scroll = new ScrollView
            {
                style = { flexGrow = 1f, paddingLeft = 14, paddingRight = 14, paddingTop = 12, paddingBottom = 16 }
            };

            // Section 1: Display Language
            var langGroup = CreateDrawerSection(T("界面语言", "Display Language"));
            var langRow = new VisualElement { style = { flexDirection = FlexDirection.Row, marginTop = 4 } };
            var zhBtn = new Button(() => ToolsHubLocalization.SetLanguage(ToolsHubLanguage.Chinese))
            {
                text = "简体中文",
                style =
                {
                    flexGrow = 1f,
                    height = 28,
                    marginRight = 6,
                    backgroundColor = !ToolsHubLocalization.IsEnglish ? Accent : CardBackgroundSoft,
                    color = !ToolsHubLocalization.IsEnglish ? Color.white : TextPrimary
                }
            };
            var enBtn = new Button(() => ToolsHubLocalization.SetLanguage(ToolsHubLanguage.English))
            {
                text = "English",
                style =
                {
                    flexGrow = 1f,
                    height = 28,
                    backgroundColor = ToolsHubLocalization.IsEnglish ? Accent : CardBackgroundSoft,
                    color = ToolsHubLocalization.IsEnglish ? Color.white : TextPrimary
                }
            };
            langRow.Add(zhBtn);
            langRow.Add(enBtn);
            langGroup.Add(langRow);
            scroll.Add(langGroup);

            // Section 2: MCP Server
            var mcpGroup = CreateDrawerSection(T("Stellar MCP 服务", "Stellar MCP Server"));
            var autoStartToggle = new Toggle(T("启动 Unity 时自动开启", "Auto-start on Unity launch"))
            {
                value = StellarMcpSettings.AutoStart
            };
            autoStartToggle.RegisterValueChangedCallback(evt => StellarMcpSettings.AutoStart = evt.newValue);
            mcpGroup.Add(autoStartToggle);

            var readOnlyToggle = new Toggle(T("只读安全模式（禁止写入类工具）", "Read-Only Mode (block write tools)"))
            {
                value = StellarMcpSettings.ReadOnlyMode
            };
            readOnlyToggle.RegisterValueChangedCallback(evt => StellarMcpSettings.ReadOnlyMode = evt.newValue);
            mcpGroup.Add(readOnlyToggle);

            var portRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginTop = 6, marginBottom = 6 } };
            var portField = new IntegerField(T("端口 (10010-10019)", "Port (10010-10019)")) { value = StellarMcpSettings.PreferredPort, style = { flexGrow = 1f, marginRight = 6 } };
            portRow.Add(portField);
            portRow.Add(new Button(() =>
            {
                int port = Mathf.Clamp(portField.value, StellarMcpSettings.MinPort, StellarMcpSettings.MaxPort);
                portField.value = port;
                StellarMcpSettings.PreferredPort = port;
                if (StellarMcpServer.IsRunning) StellarMcpServer.Restart(port);
                RefreshLiveBars();
            }) { text = T("应用", "Apply"), style = { width = 62, height = 22 } });
            mcpGroup.Add(portRow);

            AddDrawerGroupToggle(mcpGroup, StellarMcpToolGroup.Inspection, T("工程与框架检视工具", "Inspection Tools"));
            AddDrawerGroupToggle(mcpGroup, StellarMcpToolGroup.Documentation, T("文档与 AI Skills 检索工具", "Docs & AI Skills Tools"));
            AddDrawerGroupToggle(mcpGroup, StellarMcpToolGroup.Audit, T("MSV 边界审计工具", "MSV Audit Tools"));
            AddDrawerGroupToggle(mcpGroup, StellarMcpToolGroup.Actions, T("Editor Kit 能力与代码生成", "Editor Kit & CodeGen Tools"));
            AddDrawerGroupToggle(mcpGroup, StellarMcpToolGroup.Runtime, T("Runtime Kit 运行时诊断与控制", "Runtime Kit Live Tools"));

            var openMcpBtn = new Button(() =>
            {
                SetSettingsDrawerOpen(false);
                Modules.AiSkillsHubModule.OpenMcpTab();
            })
            {
                text = T("打开 AI & MCP 详情面板", "Open AI & MCP Panel"),
                style = { height = 26, marginTop = 8 }
            };
            mcpGroup.Add(openMcpBtn);
            scroll.Add(mcpGroup);

            // Section 2b: Sidebar Order
            var orderGroup = CreateDrawerSection(T("工具模块排序", "Module Ordering"));
            orderGroup.Add(new Label(T("可开启侧边栏「排序」模式自由调整分组和模块顺序，本地自动记忆。", "Use sidebar Reorder mode to customize group and module order; saved locally."))
            {
                style = { fontSize = 11, color = TextSecondary, whiteSpace = WhiteSpace.Normal, marginBottom = 6 }
            });
            var orderBtnRow = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            orderBtnRow.Add(new Button(() =>
            {
                _reorderMode = !_reorderMode;
                SetSettingsDrawerOpen(false);
                RebuildUi();
            })
            {
                text = _reorderMode ? T("退出排序模式", "Exit Reorder Mode") : T("进入排序模式", "Enter Reorder Mode"),
                style = { flexGrow = 1f, height = 26, marginRight = 6 }
            });
            orderBtnRow.Add(new Button(() =>
            {
                ToolsHubOrderSettings.ResetAll(_groupedModules.Keys);
                ApplyModuleOrdering();
                RefreshSidebar();
            })
            {
                text = T("恢复默认", "Reset Default"),
                style = { width = 96, height = 26 }
            });
            orderGroup.Add(orderBtnRow);
            scroll.Add(orderGroup);

            // Section 3: Framework Updates
            var updateGroup = CreateDrawerSection(T("框架版本与更新", "Framework Updates"));
            updateGroup.Add(new Label(T("当前版本：v{0} ({1})", "Current: v{0} ({1})",
                StellarUpdateService.CurrentVersion, StellarUpdateService.InstallKind))
            {
                style = { fontSize = 11, color = TextPrimary, marginBottom = 4 }
            });

            var autoCheckToggle = new Toggle(T("启动时自动检查 GitHub 新版本", "Auto-check GitHub releases on startup"))
            {
                value = StellarUpdateService.AutoCheckEnabled
            };
            autoCheckToggle.RegisterValueChangedCallback(evt => StellarUpdateService.AutoCheckEnabled = evt.newValue);
            updateGroup.Add(autoCheckToggle);

            _drawerUpdateStatusLabel = new Label
            {
                style = { fontSize = 11, color = TextSecondary, whiteSpace = WhiteSpace.Normal, marginTop = 6, marginBottom = 8 }
            };
            updateGroup.Add(_drawerUpdateStatusLabel);

            var checkBtnRow = new VisualElement { style = { flexDirection = FlexDirection.Row, marginBottom = 6 } };
            checkBtnRow.Add(new Button(() =>
            {
                _updateFeedback = T("正在检查 GitHub 最新版本...", "Checking GitHub latest release...");
                RefreshLiveBars();
                StellarUpdateService.StartCheck(force: true, (ok, msg) =>
                {
                    _updateFeedback = msg;
                    RefreshLiveBars();
                });
            })
            {
                text = T("立即检查更新", "Check Now"),
                style = { flexGrow = 1f, height = 26, marginRight = 6 }
            });
            checkBtnRow.Add(new Button(() => Application.OpenURL(StellarUpdateService.ReleasesPageUrl))
            {
                text = "Releases",
                style = { width = 84, height = 26 }
            });
            updateGroup.Add(checkBtnRow);

            var actionRow = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            actionRow.Add(new Button(() =>
            {
                StellarUpdateService.StartUpdateToLatest((ok, msg) =>
                {
                    _updateFeedback = msg;
                    RefreshLiveBars();
                });
            })
            {
                text = T("手动更新框架", "Update Framework"),
                style = { flexGrow = 1f, height = 26, marginRight = 6 }
            });
            actionRow.Add(new Button(() =>
            {
                StellarUpdateService.ClearIgnoredVersion();
                _updateFeedback = T("已清除忽略的版本记录。", "Cleared ignored version.");
                RefreshLiveBars();
            })
            {
                text = T("重置忽略", "Reset Ignore"),
                style = { width = 92, height = 26 }
            });
            updateGroup.Add(actionRow);
            scroll.Add(updateGroup);

            drawer.Add(scroll);
            overlay.Add(drawer);
            return overlay;
        }

        private VisualElement CreateDrawerSection(string title)
        {
            var box = CreateCardContainer();
            box.style.marginBottom = 10;
            box.style.paddingLeft = 12;
            box.style.paddingRight = 12;
            box.style.paddingTop = 10;
            box.style.paddingBottom = 10;
            box.Add(new Label(title)
            {
                style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 12, color = Accent, marginBottom = 6 }
            });
            return box;
        }

        private static void AddDrawerGroupToggle(VisualElement container, StellarMcpToolGroup group, string label)
        {
            var toggle = new Toggle(label) { value = StellarMcpSettings.IsGroupEnabled(group) };
            toggle.RegisterValueChangedCallback(evt => StellarMcpSettings.SetGroupEnabled(group, evt.newValue));
            container.Add(toggle);
        }

        private void ToggleSettingsDrawer()
        {
            SetSettingsDrawerOpen(!_settingsDrawerOpen);
        }

        private void SetSettingsDrawerOpen(bool open)
        {
            _settingsDrawerOpen = open;
            if (_drawerOverlay != null)
            {
                _drawerOverlay.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            }

            if (open)
            {
                RefreshLiveBars();
            }
        }

        private void RefreshLiveBars()
        {
            bool running = StellarMcpServer.IsRunning;
            int enabledTools = StellarMcpTools.GetEnabledTools().Count;

            if (_mcpStatusDot != null)
            {
                _mcpStatusDot.style.backgroundColor = running ? SuccessColor : ErrorColor;
            }

            if (_mcpUrlField != null)
            {
                _mcpUrlField.SetValueWithoutNotify(StellarMcpServer.McpUrl);
            }

            if (_mcpSwitchTrack != null && _mcpSwitchKnob != null)
            {
                _mcpSwitchTrack.style.backgroundColor = running ? SuccessColor : BorderColor;
                _mcpSwitchTrack.style.justifyContent = running ? Justify.FlexEnd : Justify.FlexStart;
            }

            if (_mcpStatusLabel != null)
            {
                _mcpStatusLabel.text = running ? T("MCP 运行中", "MCP On") : T("MCP 已停止", "MCP Off");
                _mcpStatusLabel.style.color = running ? SuccessColor : TextSecondary;
            }

            if (_mcpModeBadge != null)
            {
                bool ro = StellarMcpSettings.ReadOnlyMode;
                _mcpModeBadge.text = ro ? T("只读 RO", "Read-Only") : T("读写 RW", "Read-Write");
                _mcpModeBadge.style.color = ro ? WarningColor : Accent;
            }

            if (_footerStatsLabel != null)
            {
                _footerStatsLabel.text = T(
                    "StellarFramework v{0}  ·  MCP {1}（{2} 工具 / {3} 调用）",
                    "StellarFramework v{0}  ·  MCP {1} ({2} tools / {3} calls)",
                    StellarUpdateService.CurrentVersion,
                    running ? T("运行中", "Running") : T("已停止", "Stopped"),
                    enabledTools,
                    StellarMcpServer.TotalProcessed);
            }

            // Update Banner
            if (_updateBanner != null)
            {
                bool showBanner = StellarUpdateService.HasVisibleUpdate;
                _updateBanner.style.display = showBanner ? DisplayStyle.Flex : DisplayStyle.None;
                if (showBanner && StellarUpdateService.LatestRelease != null)
                {
                    FrameworkReleaseInfo rel = StellarUpdateService.LatestRelease;
                    string msg = !string.IsNullOrEmpty(_updateFeedback)
                        ? _updateFeedback
                        : T("发现新版本 v{0}（当前 v{1}）— 点击立即通过 UPM 更新，或忽略此版本。",
                            "New release v{0} available (current v{1}) — update via UPM or ignore this release.",
                            rel.Version, StellarUpdateService.CurrentVersion);
                    _updateBannerMessage.text = msg;

                    bool canUpmUpdate = StellarUpdateService.InstallKind == FrameworkInstallKind.UpmGit && !StellarUpdateService.IsUpdating;
                    _updateNowBtn.style.display = StellarUpdateService.InstallKind == FrameworkInstallKind.UpmGit
                        ? DisplayStyle.Flex
                        : DisplayStyle.None;
                    _updateNowBtn.SetEnabled(canUpmUpdate);
                }
            }

            if (_drawerUpdateStatusLabel != null)
            {
                FrameworkReleaseInfo rel = StellarUpdateService.LatestRelease;
                string statusText;
                if (!string.IsNullOrEmpty(_updateFeedback))
                {
                    statusText = _updateFeedback;
                }
                else if (StellarUpdateService.IsChecking)
                {
                    statusText = T("正在检查更新...", "Checking for updates...");
                }
                else if (rel != null)
                {
                    string ignoredNote = StellarUpdateService.IsCurrentUpdateIgnored
                        ? T("（已忽略）", " (Ignored)")
                        : string.Empty;
                    statusText = StellarUpdateService.HasUpdate
                        ? T("最新远端版本：v{0}{1}", "Latest release: v{0}{1}", rel.Version, ignoredNote)
                        : T("已是最新版本（远端 v{0}）", "Up to date (remote v{0})", rel.Version);
                }
                else if (!string.IsNullOrEmpty(StellarUpdateService.LastError))
                {
                    statusText = T("上次检查失败：{0}", "Last check failed: {0}", StellarUpdateService.LastError);
                }
                else
                {
                    statusText = T("尚未检查远端版本。", "Not checked yet.");
                }

                _drawerUpdateStatusLabel.text = statusText;
            }
        }

        private void RefreshSidebar()
        {
            if (_sidebarScrollView == null)
            {
                return;
            }

            _sidebarScrollView.Clear();
            _moduleButtons.Clear();

            List<string> orderedGroupKeys = _groupedModules.Keys.ToList();
            bool canReorder = _reorderMode && string.IsNullOrEmpty(_search);

            for (int gIdx = 0; gIdx < orderedGroupKeys.Count; gIdx++)
            {
                string groupKey = orderedGroupKeys[gIdx];
                List<ToolModule> modules = _groupedModules[groupKey];
                if (!string.IsNullOrEmpty(_search))
                {
                    modules = modules
                        .Where(m =>
                            m.Title.IndexOf(_search, StringComparison.OrdinalIgnoreCase) >= 0 ||
                            m.LocalizedTitle.IndexOf(_search, StringComparison.OrdinalIgnoreCase) >= 0)
                        .ToList();
                    if (modules.Count == 0)
                    {
                        continue;
                    }
                }

                bool hasCurrentModule = _currentModule != null && modules.Contains(_currentModule);
                bool defaultExpanded = !DefaultCollapsedGroups.Contains(groupKey);
                if (!_groupFoldoutStates.TryGetValue(groupKey, out bool isExpanded))
                {
                    isExpanded = defaultExpanded;
                    _groupFoldoutStates[groupKey] = isExpanded;
                }

                bool effectiveExpanded = canReorder || !string.IsNullOrEmpty(_search) || hasCurrentModule || isExpanded;

                if (canReorder)
                {
                    var groupReorderBar = new VisualElement
                    {
                        style =
                        {
                            flexDirection = FlexDirection.Row,
                            alignItems = Align.Center,
                            marginTop = 8,
                            marginBottom = 3,
                            paddingLeft = 6,
                            paddingRight = 4,
                            paddingTop = 3,
                            paddingBottom = 3,
                            backgroundColor = ChromeBackground,
                            borderTopLeftRadius = 5,
                            borderTopRightRadius = 5,
                            borderBottomLeftRadius = 5,
                            borderBottomRightRadius = 5
                        }
                    };
                    groupReorderBar.Add(new Label($"{ToolsHubLocalization.Group(groupKey)} ({modules.Count})")
                    {
                        style = { flexGrow = 1f, unityFontStyleAndWeight = FontStyle.Bold, fontSize = 11, color = Accent }
                    });
                    string capturedGroup = groupKey;
                    var upGroupBtn = CreateMiniMoveButton(T("上", "Up"), gIdx > 0, () =>
                    {
                        if (ToolsHubOrderSettings.MoveGroup(orderedGroupKeys, capturedGroup, -1))
                        {
                            ApplyModuleOrdering();
                            RefreshSidebar();
                        }
                    });
                    var downGroupBtn = CreateMiniMoveButton(T("下", "Dn"), gIdx < orderedGroupKeys.Count - 1, () =>
                    {
                        if (ToolsHubOrderSettings.MoveGroup(orderedGroupKeys, capturedGroup, 1))
                        {
                            ApplyModuleOrdering();
                            RefreshSidebar();
                        }
                    });
                    groupReorderBar.Add(upGroupBtn);
                    groupReorderBar.Add(downGroupBtn);
                    _sidebarScrollView.Add(groupReorderBar);

                    for (int mIdx = 0; mIdx < modules.Count; mIdx++)
                    {
                        ToolModule module = modules[mIdx];
                        var modRow = new VisualElement
                        {
                            style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginBottom = 3 }
                        };
                        Button modBtn = BuildSidebarModuleButton(module);
                        modBtn.style.flexGrow = 1f;
                        modBtn.style.marginBottom = 0;
                        modRow.Add(modBtn);

                        ToolModule capturedMod = module;
                        List<ToolModule> capturedList = modules;
                        modRow.Add(CreateMiniMoveButton(T("上", "Up"), mIdx > 0, () =>
                        {
                            if (ToolsHubOrderSettings.MoveModule(capturedGroup, capturedList, capturedMod, -1))
                            {
                                ApplyModuleOrdering();
                                RefreshSidebar();
                            }
                        }));
                        modRow.Add(CreateMiniMoveButton(T("下", "Dn"), mIdx < modules.Count - 1, () =>
                        {
                            if (ToolsHubOrderSettings.MoveModule(capturedGroup, capturedList, capturedMod, 1))
                            {
                                ApplyModuleOrdering();
                                RefreshSidebar();
                            }
                        }));
                        _sidebarScrollView.Add(modRow);
                    }

                    continue;
                }

                Foldout groupFoldout = new Foldout
                {
                    text = $"{ToolsHubLocalization.Group(groupKey)} ({modules.Count})",
                    value = effectiveExpanded,
                    style =
                    {
                        marginTop = 6,
                        marginBottom = 3,
                        unityFontStyleAndWeight = FontStyle.Bold,
                        color = TextSecondary,
                        fontSize = 11
                    }
                };
                string foldoutGroupKey = groupKey;
                groupFoldout.RegisterValueChangedCallback(evt =>
                {
                    if (evt.target == groupFoldout && string.IsNullOrEmpty(_search))
                    {
                        _groupFoldoutStates[foldoutGroupKey] = evt.newValue;
                    }
                });
                _sidebarScrollView.Add(groupFoldout);

                foreach (ToolModule module in modules)
                {
                    groupFoldout.Add(BuildSidebarModuleButton(module));
                }
            }
        }

        private Button BuildSidebarModuleButton(ToolModule module)
        {
            bool selected = module == _currentModule;
            Button button = new Button(() => SelectModule(module))
            {
                text = module.LocalizedTitle
            };
            button.style.unityTextAlign = TextAnchor.MiddleLeft;
            button.style.height = 31;
            button.style.marginBottom = 3;
            button.style.unityFontStyleAndWeight = selected ? FontStyle.Bold : FontStyle.Normal;
            button.style.fontSize = 12;
            button.style.backgroundColor = selected ? AccentDark : CardBackgroundSoft;
            button.style.color = TextPrimary;
            button.style.borderTopLeftRadius = 7;
            button.style.borderTopRightRadius = 7;
            button.style.borderBottomLeftRadius = 7;
            button.style.borderBottomRightRadius = 7;
            button.style.borderLeftWidth = selected ? 3 : 1;
            button.style.borderRightWidth = 1;
            button.style.borderTopWidth = 1;
            button.style.borderBottomWidth = 1;
            button.style.borderLeftColor = selected ? Accent : BorderColor;
            button.style.borderRightColor = BorderColor;
            button.style.borderTopColor = BorderColor;
            button.style.borderBottomColor = BorderColor;
            button.style.paddingLeft = 10;
            _moduleButtons[module] = button;
            return button;
        }

        private static Button CreateMiniMoveButton(string label, bool enabled, Action onClick)
        {
            var btn = new Button(onClick)
            {
                text = label,
                style =
                {
                    width = 28,
                    height = 22,
                    fontSize = 10,
                    marginLeft = 3,
                    paddingLeft = 2,
                    paddingRight = 2,
                    borderTopLeftRadius = 4,
                    borderTopRightRadius = 4,
                    borderBottomLeftRadius = 4,
                    borderBottomRightRadius = 4
                }
            };
            btn.SetEnabled(enabled);
            return btn;
        }

        private static Texture2D LoadEditorIcon(params string[] iconNames)
        {
            if (iconNames == null) return null;
            for (int i = 0; i < iconNames.Length; i++)
            {
                GUIContent content = EditorGUIUtility.IconContent(iconNames[i]);
                if (content != null && content.image is Texture2D tex)
                {
                    return tex;
                }
            }

            return null;
        }

        private static Button CreateIconTextButton(Texture2D icon, string label, string tooltip, Action onClick, bool bold)
        {
            var btn = new Button(onClick)
            {
                tooltip = tooltip,
                style =
                {
                    flexDirection = FlexDirection.Row,
                    alignItems = Align.Center,
                    justifyContent = Justify.Center,
                    height = 26,
                    paddingLeft = 8,
                    paddingRight = 10,
                    borderTopLeftRadius = 6,
                    borderTopRightRadius = 6,
                    borderBottomLeftRadius = 6,
                    borderBottomRightRadius = 6
                }
            };

            if (icon != null)
            {
                var img = new Image
                {
                    image = icon,
                    scaleMode = ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore,
                    style = { width = 14, height = 14, marginRight = 5 }
                };
                btn.Add(img);
            }

            btn.Add(new Label(label)
            {
                pickingMode = PickingMode.Ignore,
                style =
                {
                    fontSize = 11,
                    unityFontStyleAndWeight = bold ? FontStyle.Bold : FontStyle.Normal,
                    color = TextPrimary,
                    marginLeft = 0,
                    marginRight = 0,
                    marginTop = 0,
                    marginBottom = 0,
                    paddingLeft = 0,
                    paddingRight = 0
                }
            });

            return btn;
        }

        private void RefreshContent()
        {
            if (_contentHost == null)
            {
                return;
            }

            _contentHost.Clear();

            if (_currentModule == null)
            {
                _moduleTitleLabel.text = T("未选择模块", "No Module Selected");
                _moduleGroupBadge.text = string.Empty;
                _moduleDescriptionLabel.text = T("请选择左侧工具模块。", "Select a tool module from the sidebar.");
                return;
            }

            _moduleTitleLabel.text = _currentModule.LocalizedTitle;
            _moduleGroupBadge.text = ToolsHubLocalization.Group(_currentModule.Group);
            _moduleDescriptionLabel.text = _currentModule.Description;

            try
            {
                VisualElement customView = _currentModule.CreateView();
                if (customView != null)
                {
                    customView.style.flexGrow = 1f;
                    _contentHost.Add(customView);
                    return;
                }

                ScrollView scrollView = new ScrollView
                {
                    style =
                    {
                        flexGrow = 1f
                    }
                };

                IMGUIContainer legacyContainer = new IMGUIContainer(() =>
                {
                    try
                    {
                        EnsureLegacyStyles();
                        _currentModule.OnGUI();
                    }
                    catch (Exception exception)
                    {
                        EditorGUILayout.HelpBox(
                            T("模块绘制出错: {0}\n{1}", "Module GUI Error: {0}\n{1}", exception.Message, exception.StackTrace),
                            MessageType.Error);
                    }
                })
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

                scrollView.Add(legacyContainer);
                _contentHost.Add(scrollView);
            }
            catch (Exception exception)
            {
                HelpBox helpBox = new HelpBox(
                    T("模块视图创建失败: {0}\n{1}", "Failed to create module view: {0}\n{1}", exception.Message, exception.StackTrace),
                    HelpBoxMessageType.Error);
                _contentHost.Add(helpBox);
            }
        }

        private void SelectModule(ToolModule module)
        {
            if (module == null || module == _currentModule)
            {
                return;
            }

            _currentModule?.OnDisable();
            _currentModule = module;
            _currentModule.OnEnable();
            RefreshSidebar();
            RefreshContent();
        }

        private void ScanAndRegisterModules(string preferredTitle = null)
        {
            Type currentType = _currentModule?.GetType();
            string previousTitle = preferredTitle ?? _currentModule?.Title;

            _allModules.Clear();
            _groupedModules.Clear();

            IEnumerable<Type> derivedTypes = GetToolModuleTypes();
            foreach (Type type in derivedTypes)
            {
                if (type.IsAbstract)
                {
                    continue;
                }

                StellarToolAttribute attr = type.GetCustomAttribute<StellarToolAttribute>();
                if (attr == null || !IsModuleAvailable(attr))
                {
                    continue;
                }

                try
                {
                    ToolModule module = (ToolModule)Activator.CreateInstance(type);
                    module.Initialize(this);
                    module.Title = attr.Title;
                    module.Group = attr.Group;
                    module.Order = attr.Order;
                    _allModules.Add(module);
                }
                catch (Exception exception)
                {
                    Debug.LogError($"[StellarFrameworkTools] Failed to instantiate module {type.Name}: {exception.Message}");
                }
            }

            ApplyModuleOrdering();

            List<ToolModule> orderedAll = _groupedModules.Values.SelectMany(list => list).ToList();
            ToolModule selected = orderedAll.FirstOrDefault(module =>
                currentType != null && module.GetType() == currentType);
            if (selected == null && !string.IsNullOrEmpty(previousTitle))
            {
                selected = orderedAll.FirstOrDefault(module =>
                    string.Equals(module.Title, previousTitle, StringComparison.Ordinal));
            }

            if (selected == null && orderedAll.Count > 0)
            {
                selected = orderedAll[0];
            }

            _currentModule = selected;
            _currentModule?.OnEnable();
        }

        private void ApplyModuleOrdering()
        {
            var rawGroups = new Dictionary<string, List<ToolModule>>(StringComparer.Ordinal);
            foreach (ToolModule module in _allModules)
            {
                if (!rawGroups.ContainsKey(module.Group))
                {
                    rawGroups[module.Group] = new List<ToolModule>();
                }

                rawGroups[module.Group].Add(module);
            }

            List<string> orderedGroupKeys = ToolsHubOrderSettings.SortGroups(rawGroups.Keys, GetGroupOrder);
            var sorted = new Dictionary<string, List<ToolModule>>(StringComparer.Ordinal);
            foreach (string key in orderedGroupKeys)
            {
                sorted[key] = ToolsHubOrderSettings.SortModules(key, rawGroups[key]);
            }

            _groupedModules = sorted;
        }

        private static int GetGroupOrder(string groupName)
        {
            for (int i = 0; i < PreferredGroupOrder.Length; i++)
            {
                if (string.Equals(PreferredGroupOrder[i], groupName, StringComparison.Ordinal))
                {
                    return i;
                }
            }

            return PreferredGroupOrder.Length;
        }

        private static IEnumerable<Type> GetToolModuleTypes()
        {
#if UNITY_2019_2_OR_NEWER
            return TypeCache.GetTypesDerivedFrom<ToolModule>();
#else
            return AppDomain.CurrentDomain.GetAssemblies()
                .SelectMany(GetLoadableTypes)
                .Where(type => type != null && typeof(ToolModule).IsAssignableFrom(type));
#endif
        }

        private static bool IsModuleAvailable(StellarToolAttribute attribute)
        {
            string[] requiredAssemblyNames = attribute.RequiredAssemblyNames;
            if (requiredAssemblyNames == null || requiredAssemblyNames.Length == 0)
            {
                return true;
            }

            HashSet<string> loadedAssemblyNames = new HashSet<string>(
                AppDomain.CurrentDomain.GetAssemblies()
                    .Select(assembly => assembly.GetName().Name),
                StringComparer.Ordinal);

            return requiredAssemblyNames.All(requiredAssemblyName =>
                !string.IsNullOrWhiteSpace(requiredAssemblyName) &&
                loadedAssemblyNames.Contains(requiredAssemblyName));
        }

#if !UNITY_2019_2_OR_NEWER
        private static IEnumerable<Type> GetLoadableTypes(Assembly assembly)
        {
            try
            {
                return assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException exception)
            {
                return exception.Types.Where(type => type != null);
            }
        }
#endif

        private static VisualElement CreateCardContainer()
        {
            return new VisualElement
            {
                style =
                {
                    paddingLeft = 14,
                    paddingRight = 14,
                    paddingTop = 14,
                    paddingBottom = 14,
                    backgroundColor = CardBackground,
                    borderTopLeftRadius = 10,
                    borderTopRightRadius = 10,
                    borderBottomLeftRadius = 10,
                    borderBottomRightRadius = 10,
                    borderTopColor = BorderColor,
                    borderRightColor = BorderColor,
                    borderBottomColor = BorderColor,
                    borderLeftColor = BorderColor,
                    borderTopWidth = 1,
                    borderRightWidth = 1,
                    borderBottomWidth = 1,
                    borderLeftWidth = 1
                }
            };
        }
    }
}
