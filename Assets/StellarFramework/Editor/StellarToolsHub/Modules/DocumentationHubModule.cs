using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace StellarFramework.Editor.Modules
{
    /// <summary>
    /// 文档中心模块 (UI Toolkit 版)
    /// 聚合 FrameworkDoc 与官方案例文档，支持中英文按语言分节渲染、关键字搜索和主题自适应。
    /// </summary>
    [StellarTool("文档中心 (Docs)", "Start Here", 0)]
    public class DocumentationHubModule : ToolModule
    {
        private sealed class DocEntry
        {
            public string Path;
            public string RelativePath;
            public string DisplayName;
            public string Category;
            public int SortOrder;
            public bool IsBilingual;
        }

        private enum BlockType
        {
            Paragraph,
            Header1,
            Header2,
            Header3,
            Code,
            Quote,
            List,
            Table,
            HR
        }

        private sealed class MarkdownBlock
        {
            public BlockType Type;
            public string Content;
        }

        private static readonly HashSet<string> ExtensionKitFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "FlowKit",
            "GridKit",
            "GridKitUnityProjection",
            "PathKit",
            "PlacementKit",
            "SimulationKit",
            "SpatialKit",
            "WorldGenKit",
            "WorldKit",
            "WorldKitStreaming"
        };

        private static readonly Dictionary<string, (string Zh, string En)> KnownDocTitles =
            new Dictionary<string, (string Zh, string En)>(StringComparer.OrdinalIgnoreCase)
            {
                ["FrameworkDoc/00-Overview/快速开始.md"] = ("快速开始 (30 分钟上手)", "Quick Start (30-Min Guide)"),
                ["FrameworkDoc/README.md"] = ("文档中心总索引", "Documentation Index"),
                ["FrameworkDoc/01-Architecture/Architecture/Architecture-MSV-架构说明文档-Guide.md"] = ("MSV 架构与启动管线", "MSV Architecture & Bootstrap"),
                ["FrameworkDoc/01-Architecture/ResourceAndCodeUpdatePlugins.md"] = ("资源与代码热更新插件契约", "Resource & Code Update Contracts"),
                ["FrameworkDoc/04-ToolsHub/StellarToolsHub-说明文档-Guide.md"] = ("StellarToolsHub 使用手册", "StellarToolsHub User Guide"),
                ["FrameworkDoc/04-ToolsHub/ResKit/YooAssetResourceBuildGuide.md"] = ("YooAsset 资源构建指南", "YooAsset Build Guide"),
                ["FrameworkDoc/04-ToolsHub/ResKit/ResourcePublisherGuide.md"] = ("资源发布工具指南", "Resource Publisher Guide"),
                ["FrameworkDoc/04-ToolsHub/Packaging/KitExportGuide.md"] = ("Kit 导出与预设打包指南", "Kit Export & Presets Guide"),
                ["Samples/TankArena/CaseStudy.md"] = ("TankArena 完整案例解析", "TankArena Case Study"),
                ["Samples~/TankArena/CaseStudy.md"] = ("TankArena 完整案例解析", "TankArena Case Study"),
                ["FrameworkDoc/02-Kits/UIKit/UIKit-界面系统-说明文档-Guide.md"] = ("UIKit — 界面与子视图系统", "UIKit — Panels & Sub-Views"),
                ["FrameworkDoc/02-Kits/UIAdaptationKit/UIAdaptationKit-说明文档-Guide.md"] = ("UIAdaptationKit — 多屏与安全区适配", "UIAdaptationKit — Safe Area & Breakpoints"),
                ["FrameworkDoc/02-Kits/LocalizationKit/LocalizationKit-Guide.md"] = ("LocalizationKit — 本地化与字体回退", "LocalizationKit — i18n & TMP Fonts"),
                ["FrameworkDoc/02-Kits/Reskit/ResKit-统一资源-说明文档-Guide.md"] = ("ResKit — 统一资源加载", "ResKit — Unified Asset Loading"),
                ["FrameworkDoc/02-Kits/Reskit/CodeUpdate/HybridCLR/ResKit-CodeUpdate-HybridCLR-说明文档-Guide.md"] = ("HybridCLR 代码热更新", "HybridCLR Code Hot-Update"),
                ["FrameworkDoc/02-Kits/Reskit/CodeUpdate/HybridCLR/HotUpdate-Publisher-使用文档-Guide.md"] = ("HotUpdate Publisher 发布流", "HotUpdate Publisher Workflow"),
                ["FrameworkDoc/02-Kits/Reskit/CodeUpdate/HybridCLR/HotUpdate-开发规范-Guide.md"] = ("热更新目录与开发规范", "Hot-Update Conventions & Risk Rules"),
                ["FrameworkDoc/02-Kits/HttpKit/HttpKit-网络请求-说明文档-Guide.md"] = ("HttpKit — HTTP 客户端与鉴权", "HttpKit — HTTP Client & Auth"),
                ["FrameworkDoc/02-Kits/SaveKit/SaveKit-存档系统-说明文档-Guide.md"] = ("SaveKit — 槽位存档与迁移", "SaveKit — Save Slots & Migration"),
                ["FrameworkDoc/02-Kits/SettingsKit/SettingsKit-设置系统-说明文档-Guide.md"] = ("SettingsKit — 设置项与自动绑定", "SettingsKit — Settings & Auto-Binding"),
                ["FrameworkDoc/02-Kits/ConfigKit/ConfigKit-配置系统-说明文档-Guide.md"] = ("ConfigKit — 配置表与热重载", "ConfigKit — Config Tables & Reload"),
                ["FrameworkDoc/02-Kits/AudioKit/AudioKit-音频系统-说明文档-Guide.md"] = ("AudioKit — BGM 与音效控制", "AudioKit — BGM & SFX Handles"),
                ["FrameworkDoc/02-Kits/PoolKit/PoolKit-对象池-说明文档-Guide.md"] = ("PoolKit — 纯 C# 与 GameObject 对象池", "PoolKit — C# & GameObject Pools"),
                ["FrameworkDoc/02-Kits/LogKit/LogKit-PerformanceKit-说明文档-Guide.md"] = ("LogKit — 分级日志与滚动文件", "LogKit — Structured & Rolling Logs"),
                ["FrameworkDoc/02-Kits/EventKit/EventKit-事件系统-说明文档-Guide.md"] = ("EventKit — 强类型全局事件", "EventKit — Strongly-Typed Events"),
                ["FrameworkDoc/02-Kits/BindableKit/BindableKit-数据绑定-说明文档-Guide.md"] = ("BindableKit — 响应式属性与集合", "BindableKit — Reactive Properties & Collections"),
                ["FrameworkDoc/02-Kits/ActionKit/ActionKit-动作系统-说明文档-Guide.md"] = ("ActionKit — 异步动作链", "ActionKit — Action Sequences"),
                ["FrameworkDoc/02-Kits/FSMKit/FSMKit-状态机-说明文档-Guide.md"] = ("FSMKit — 有限状态机", "FSMKit — Finite State Machine"),
                ["FrameworkDoc/02-Kits/TimeKit/TimeKit-时间系统-说明文档-Guide.md"] = ("TimeKit — 计时器与时间缩放", "TimeKit — Timers & Time Channels"),
                ["FrameworkDoc/02-Kits/SingletonKit/SingletonKit-单例系统-说明文档-Guide.md"] = ("SingletonKit — 单例基类与生命周期", "SingletonKit — Singleton Lifecycles"),
                ["FrameworkDoc/02-Kits/RuntimeTools/RuntimeTools-说明文档-Guide.md"] = ("RuntimeTools — 运行时调试与辅助", "RuntimeTools — Runtime Debug Utilities")
            };

        public override string Icon => "d_TextAsset Icon";
        public override string Description => L(
            "集中查阅框架教学文档、Kit 示例与案例解析，随 ToolsHub 语言自动切换中英文。",
            "Browse framework guides, Kit examples, and case studies. Automatically switches between Chinese and English.");

        private readonly List<DocEntry> _docs = new List<DocEntry>();
        private readonly List<MarkdownBlock> _parsedBlocks = new List<MarkdownBlock>();

        private ToolsHubLanguage _docsLanguage;
        private string _searchQuery = string.Empty;
        private string _selectedDocPath = string.Empty;
        private string _docContent = string.Empty;

        private Label _docCountLabel;
        private ScrollView _docListView;
        private Label _selectedDocTitleLabel;
        private Label _selectedDocPathLabel;
        private Label _bilingualBadgeLabel;
        private ScrollView _docContentView;

        public override void OnEnable()
        {
            RefreshDocs();
        }

        public override VisualElement CreateView()
        {
            bool languageChanged = _docsLanguage != ToolsHubLocalization.Current;
            if (_docs.Count == 0 || languageChanged)
            {
                RefreshDocs();
                if (!string.IsNullOrEmpty(_selectedDocPath) && File.Exists(_selectedDocPath))
                {
                    _docContent = File.ReadAllText(_selectedDocPath);
                    ParseMarkdown(_docContent);
                }
            }

            if (string.IsNullOrEmpty(_selectedDocPath) && _docs.Count > 0)
            {
                DocEntry defaultDoc = _docs.FirstOrDefault(d =>
                    d.RelativePath.EndsWith("快速开始.md", StringComparison.OrdinalIgnoreCase)) ?? _docs[0];
                _selectedDocPath = defaultDoc.Path;
                _docContent = File.ReadAllText(defaultDoc.Path);
                ParseMarkdown(_docContent);
            }

            bool isPro = EditorGUIUtility.isProSkin;
            Color subtleText = isPro ? new Color(0.68f, 0.72f, 0.79f) : new Color(0.36f, 0.40f, 0.46f);

            TwoPaneSplitView splitView = new TwoPaneSplitView(0, 320, TwoPaneSplitViewOrientation.Horizontal)
            {
                style =
                {
                    flexGrow = 1f
                }
            };

            VisualElement leftPane = new VisualElement
            {
                style =
                {
                    flexGrow = 1f,
                    paddingLeft = 10,
                    paddingRight = 10,
                    paddingTop = 10,
                    paddingBottom = 10
                }
            };

            VisualElement topActions = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    alignItems = Align.Center,
                    marginBottom = 8
                }
            };

            ToolbarSearchField searchField = new ToolbarSearchField
            {
                value = _searchQuery
            };
            searchField.style.flexGrow = 1f;
            searchField.style.marginRight = 6;
            searchField.RegisterValueChangedCallback(evt =>
            {
                _searchQuery = evt.newValue ?? string.Empty;
                RefreshDocListView();
            });
            topActions.Add(searchField);

            Button refreshButton = new Button(() =>
            {
                RefreshDocs();
                if (!string.IsNullOrEmpty(_selectedDocPath) && File.Exists(_selectedDocPath))
                {
                    _docContent = File.ReadAllText(_selectedDocPath);
                    ParseMarkdown(_docContent);
                }

                RefreshDocListView();
                RefreshDocContentView();
            })
            {
                text = L("刷新", "Refresh"),
                tooltip = L("重新扫描文档目录", "Rescan documentation files")
            };
            refreshButton.style.height = 22;
            refreshButton.style.paddingLeft = 8;
            refreshButton.style.paddingRight = 8;
            topActions.Add(refreshButton);
            leftPane.Add(topActions);

            _docCountLabel = new Label
            {
                style =
                {
                    unityFontStyleAndWeight = FontStyle.Bold,
                    fontSize = 12,
                    color = subtleText,
                    marginBottom = 4
                }
            };
            leftPane.Add(_docCountLabel);

            _docListView = new ScrollView
            {
                style =
                {
                    flexGrow = 1f
                }
            };
            leftPane.Add(_docListView);

            VisualElement rightPane = new VisualElement
            {
                style =
                {
                    flexGrow = 1f,
                    paddingLeft = 16,
                    paddingRight = 16,
                    paddingTop = 12,
                    paddingBottom = 12
                }
            };

            VisualElement docHeader = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    alignItems = Align.Center,
                    paddingBottom = 10,
                    borderBottomWidth = 1,
                    borderBottomColor = isPro ? new Color(0.24f, 0.27f, 0.32f) : new Color(0.80f, 0.82f, 0.86f)
                }
            };

            VisualElement titleColumn = new VisualElement
            {
                style =
                {
                    flexGrow = 1f
                }
            };

            VisualElement titleRow = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    alignItems = Align.Center
                }
            };

            _selectedDocTitleLabel = new Label(L("请在左侧选择要查阅的文档", "Select a document on the left to read"))
            {
                style =
                {
                    unityFontStyleAndWeight = FontStyle.Bold,
                    fontSize = 16
                }
            };
            titleRow.Add(_selectedDocTitleLabel);

            _bilingualBadgeLabel = new Label
            {
                style =
                {
                    fontSize = 10,
                    unityFontStyleAndWeight = FontStyle.Bold,
                    marginLeft = 8,
                    paddingLeft = 6,
                    paddingRight = 6,
                    paddingTop = 2,
                    paddingBottom = 2,
                    borderTopLeftRadius = 4,
                    borderTopRightRadius = 4,
                    borderBottomLeftRadius = 4,
                    borderBottomRightRadius = 4,
                    backgroundColor = isPro ? new Color(0.16f, 0.34f, 0.52f) : new Color(0.82f, 0.90f, 0.98f),
                    color = isPro ? new Color(0.82f, 0.93f, 1.00f) : new Color(0.10f, 0.30f, 0.56f),
                    display = DisplayStyle.None
                }
            };
            titleRow.Add(_bilingualBadgeLabel);
            titleColumn.Add(titleRow);

            _selectedDocPathLabel = new Label
            {
                style =
                {
                    fontSize = 11,
                    color = subtleText,
                    marginTop = 2
                }
            };
            titleColumn.Add(_selectedDocPathLabel);
            docHeader.Add(titleColumn);

            Button openExternalButton = new Button(() =>
            {
                if (!string.IsNullOrEmpty(_selectedDocPath) && File.Exists(_selectedDocPath))
                {
                    EditorUtility.OpenWithDefaultApp(_selectedDocPath);
                }
            })
            {
                text = L("在外部编辑器打开", "Open Externally")
            };
            openExternalButton.style.height = 26;
            openExternalButton.style.paddingLeft = 10;
            openExternalButton.style.paddingRight = 10;
            docHeader.Add(openExternalButton);
            rightPane.Add(docHeader);

            _docContentView = new ScrollView
            {
                style =
                {
                    flexGrow = 1f,
                    marginTop = 10
                }
            };
            rightPane.Add(_docContentView);

            splitView.Add(leftPane);
            splitView.Add(rightPane);

            RefreshDocListView();
            RefreshDocContentView();
            return splitView;
        }

        public override void OnGUI()
        {
            EditorGUILayout.HelpBox(
                L("文档中心已迁移到 UI Toolkit 视图入口。", "Documentation Center uses the UI Toolkit view."),
                MessageType.Info);
        }

        private void RefreshDocs()
        {
            _docsLanguage = ToolsHubLocalization.Current;
            _docs.Clear();
            string rootPath = StellarFrameworkPathUtility.GetFrameworkRootAbsolutePath();
            if (!Directory.Exists(rootPath))
            {
                return;
            }

            string[] files = Directory.GetFiles(rootPath, "*.md", SearchOption.AllDirectories);
            string normalizedRoot = rootPath.Replace("\\", "/").TrimEnd('/');
            foreach (string file in files)
            {
                string normalizedPath = file.Replace("\\", "/");
                string relativePath = normalizedPath.Replace(normalizedRoot + "/", string.Empty);
                if (!ShouldIncludeDoc(normalizedPath, relativePath))
                {
                    continue;
                }

                bool isBilingual = HasBilingualSections(normalizedPath);
                _docs.Add(new DocEntry
                {
                    Path = normalizedPath,
                    RelativePath = relativePath,
                    DisplayName = BuildDisplayName(normalizedPath, relativePath),
                    Category = BuildCategory(relativePath),
                    SortOrder = BuildSortOrder(relativePath),
                    IsBilingual = isBilingual
                });
            }

            _docs.Sort((left, right) =>
            {
                int categoryCompare = GetCategoryOrder(left.Category).CompareTo(GetCategoryOrder(right.Category));
                if (categoryCompare != 0)
                {
                    return categoryCompare;
                }

                int orderCompare = left.SortOrder.CompareTo(right.SortOrder);
                if (orderCompare != 0)
                {
                    return orderCompare;
                }

                int titleCompare = string.Compare(left.DisplayName, right.DisplayName, StringComparison.OrdinalIgnoreCase);
                return titleCompare != 0
                    ? titleCompare
                    : string.Compare(left.RelativePath, right.RelativePath, StringComparison.OrdinalIgnoreCase);
            });

            if (!string.IsNullOrEmpty(_selectedDocPath) && !File.Exists(_selectedDocPath))
            {
                _selectedDocPath = string.Empty;
                _docContent = string.Empty;
                _parsedBlocks.Clear();
            }
        }

        private static bool ShouldIncludeDoc(string normalizedPath, string relativePath)
        {
            if (!File.Exists(normalizedPath) || string.IsNullOrEmpty(relativePath))
            {
                return false;
            }

            string rel = relativePath.Replace("\\", "/");

            // 显式排除旧兼容文档、AI Skills、许可证、字体来源、测试 README、以及 Dev 内部校验表
            if (string.Equals(rel, "Editor/StellarToolsHub/StellarToolsHub-工具中心-Guide.md", StringComparison.OrdinalIgnoreCase)
                || rel.StartsWith("Editor/StellarToolsHub/AISkills/", StringComparison.OrdinalIgnoreCase)
                || rel.StartsWith("Tests/", StringComparison.OrdinalIgnoreCase)
                || rel.StartsWith("Runtime/", StringComparison.OrdinalIgnoreCase)
                || rel.StartsWith("FrameworkDoc/08-Validation/", StringComparison.OrdinalIgnoreCase)
                || rel.StartsWith("FrameworkDoc/09-Development/", StringComparison.OrdinalIgnoreCase)
                || string.Equals(rel, "FrameworkDoc/01-Architecture/KitArchitectureGuide.md", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (rel.StartsWith("FrameworkDoc/", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (string.Equals(rel, "Samples/TankArena/CaseStudy.md", StringComparison.OrdinalIgnoreCase)
                || string.Equals(rel, "Samples~/TankArena/CaseStudy.md", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return false;
        }

        private void RefreshDocListView()
        {
            if (_docListView == null)
            {
                return;
            }

            _docListView.Clear();

            string query = (_searchQuery ?? string.Empty).Trim();
            List<DocEntry> filtered = string.IsNullOrEmpty(query)
                ? _docs
                : _docs.Where(d =>
                    d.DisplayName.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
                    || d.RelativePath.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0).ToList();

            if (_docCountLabel != null)
            {
                _docCountLabel.text = string.IsNullOrEmpty(query)
                    ? L("文档列表 ({0})", "Documents ({0})", filtered.Count)
                    : L("匹配文档 ({0} / {1})", "Matches ({0} / {1})", filtered.Count, _docs.Count);
            }

            bool isPro = EditorGUIUtility.isProSkin;
            Color categoryColor = isPro ? new Color(0.68f, 0.74f, 0.82f) : new Color(0.32f, 0.36f, 0.42f);
            Color normalBg = isPro ? new Color(0.17f, 0.19f, 0.22f) : new Color(0.89f, 0.90f, 0.92f);
            Color selectedBg = isPro ? new Color(0.16f, 0.42f, 0.80f) : new Color(0.20f, 0.46f, 0.84f);
            Color normalText = isPro ? new Color(0.90f, 0.92f, 0.95f) : new Color(0.12f, 0.14f, 0.18f);

            string currentCategory = null;
            foreach (DocEntry doc in filtered)
            {
                if (!string.Equals(currentCategory, doc.Category, StringComparison.Ordinal))
                {
                    currentCategory = doc.Category;
                    _docListView.Add(new Label(LocalizeCategory(currentCategory))
                    {
                        style =
                        {
                            unityFontStyleAndWeight = FontStyle.Bold,
                            fontSize = 11,
                            color = categoryColor,
                            marginTop = 10,
                            marginBottom = 4
                        }
                    });
                }

                bool isSelected = string.Equals(_selectedDocPath, doc.Path, StringComparison.Ordinal);
                Button button = new Button(() =>
                {
                    if (_selectedDocPath == doc.Path)
                    {
                        return;
                    }

                    _selectedDocPath = doc.Path;
                    _docContent = File.ReadAllText(doc.Path);
                    ParseMarkdown(_docContent);
                    RefreshDocListView();
                    RefreshDocContentView();
                })
                {
                    text = doc.DisplayName,
                    tooltip = doc.RelativePath
                };
                button.style.unityTextAlign = TextAnchor.MiddleLeft;
                button.style.height = 30;
                button.style.marginBottom = 3;
                button.style.paddingLeft = 10;
                button.style.paddingRight = 8;
                button.style.backgroundColor = isSelected ? selectedBg : normalBg;
                button.style.color = isSelected ? Color.white : normalText;
                button.style.borderTopWidth = 0;
                button.style.borderBottomWidth = 0;
                button.style.borderLeftWidth = 0;
                button.style.borderRightWidth = 0;
                button.style.borderTopLeftRadius = 6;
                button.style.borderTopRightRadius = 6;
                button.style.borderBottomLeftRadius = 6;
                button.style.borderBottomRightRadius = 6;
                _docListView.Add(button);
            }

            if (filtered.Count == 0)
            {
                _docListView.Add(new HelpBox(
                    L("没有匹配的文档，请尝试其他关键字。", "No matching documents found."),
                    HelpBoxMessageType.Info));
            }
        }

        private void RefreshDocContentView()
        {
            if (_docContentView == null)
            {
                return;
            }

            _docContentView.Clear();

            if (string.IsNullOrEmpty(_selectedDocPath) || !File.Exists(_selectedDocPath))
            {
                if (_selectedDocTitleLabel != null)
                {
                    _selectedDocTitleLabel.text = L("请在左侧选择要查阅的文档", "Select a document on the left to read");
                }

                if (_selectedDocPathLabel != null)
                {
                    _selectedDocPathLabel.text = string.Empty;
                }

                if (_bilingualBadgeLabel != null)
                {
                    _bilingualBadgeLabel.style.display = DisplayStyle.None;
                }

                _docContentView.Add(new HelpBox(L("当前未选择文档。", "No document selected."), HelpBoxMessageType.Info));
                return;
            }

            DocEntry selectedDoc = GetSelectedDoc();
            if (_selectedDocTitleLabel != null)
            {
                _selectedDocTitleLabel.text = selectedDoc != null ? selectedDoc.DisplayName : Path.GetFileName(_selectedDocPath);
            }

            if (_selectedDocPathLabel != null)
            {
                _selectedDocPathLabel.text = selectedDoc != null ? selectedDoc.RelativePath : _selectedDocPath;
            }

            if (_bilingualBadgeLabel != null)
            {
                if (selectedDoc != null && selectedDoc.IsBilingual)
                {
                    _bilingualBadgeLabel.text = ToolsHubLocalization.IsEnglish ? "EN · Bilingual" : "中文 · 双语";
                    _bilingualBadgeLabel.style.display = DisplayStyle.Flex;
                }
                else
                {
                    _bilingualBadgeLabel.style.display = DisplayStyle.None;
                }
            }

            if (_parsedBlocks.Count == 0 && !string.IsNullOrEmpty(_docContent))
            {
                ParseMarkdown(_docContent);
            }

            foreach (MarkdownBlock block in _parsedBlocks)
            {
                _docContentView.Add(BuildBlockView(block));
            }
        }

        private VisualElement BuildBlockView(MarkdownBlock block)
        {
            bool isPro = EditorGUIUtility.isProSkin;
            switch (block.Type)
            {
                case BlockType.Header1:
                    return CreateLabelBlock(block.Content, 20, FontStyle.Bold, 10, 8, true);
                case BlockType.Header2:
                    return CreateLabelBlock(block.Content, 16, FontStyle.Bold, 12, 6, true);
                case BlockType.Header3:
                    return CreateLabelBlock(block.Content, 14, FontStyle.Bold, 8, 4, true);
                case BlockType.Paragraph:
                    if (string.IsNullOrEmpty(block.Content))
                    {
                        return new VisualElement { style = { height = 6 } };
                    }

                    return CreateLabelBlock(block.Content, 13, FontStyle.Normal, 3, 3, true);
                case BlockType.Quote:
                    VisualElement quote = new VisualElement
                    {
                        style =
                        {
                            flexDirection = FlexDirection.Row,
                            marginTop = 4,
                            marginBottom = 8,
                            paddingTop = 6,
                            paddingBottom = 6,
                            paddingRight = 8,
                            backgroundColor = isPro ? new Color(0.16f, 0.20f, 0.25f) : new Color(0.92f, 0.94f, 0.97f),
                            borderTopRightRadius = 4,
                            borderBottomRightRadius = 4
                        }
                    };
                    quote.Add(new VisualElement
                    {
                        style =
                        {
                            width = 3,
                            marginRight = 8,
                            backgroundColor = new Color(0.28f, 0.62f, 0.96f)
                        }
                    });
                    quote.Add(CreateLabelBlock(block.Content, 12, FontStyle.Italic, 0, 0, true));
                    return quote;
                case BlockType.List:
                    return CreateLabelBlock(block.Content, 13, FontStyle.Normal, 2, 2, true, 14);
                case BlockType.Code:
                case BlockType.Table:
                    TextField codeField = new TextField
                    {
                        value = block.Content,
                        multiline = true,
                        isReadOnly = true
                    };
                    codeField.style.marginTop = 4;
                    codeField.style.marginBottom = 10;
                    return codeField;
                case BlockType.HR:
                    return new VisualElement
                    {
                        style =
                        {
                            height = 1,
                            marginTop = 10,
                            marginBottom = 10,
                            backgroundColor = isPro ? new Color(0.27f, 0.31f, 0.37f) : new Color(0.78f, 0.80f, 0.84f)
                        }
                    };
                default:
                    return new VisualElement();
            }
        }

        private static Label CreateLabelBlock(string text, int fontSize, FontStyle fontStyle, int marginTop, int marginBottom,
            bool wrap = false, int paddingLeft = 0)
        {
            Label label = new Label(text)
            {
                style =
                {
                    fontSize = fontSize,
                    unityFontStyleAndWeight = fontStyle,
                    marginTop = marginTop,
                    marginBottom = marginBottom,
                    whiteSpace = wrap ? WhiteSpace.Normal : WhiteSpace.NoWrap,
                    paddingLeft = paddingLeft
                }
            };
            label.enableRichText = true;
            return label;
        }

        /// <summary>
        /// 若文档包含顶层 "## 中文" 与 "## English" 分节，则仅提取当前语言对应的正文（保留顶部 # 标题）。
        /// </summary>
        private static string ExtractActiveLanguageMarkdown(string rawText, bool isEnglish)
        {
            if (string.IsNullOrEmpty(rawText))
            {
                return string.Empty;
            }

            string[] lines = rawText.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
            int zhStart = -1;
            int enStart = -1;
            bool inCodeFence = false;

            for (int i = 0; i < lines.Length; i++)
            {
                string trimmed = lines[i].Trim();
                if (trimmed.StartsWith("```", StringComparison.Ordinal))
                {
                    inCodeFence = !inCodeFence;
                    continue;
                }

                if (inCodeFence)
                {
                    continue;
                }

                if (zhStart < 0 && string.Equals(trimmed, "## 中文", StringComparison.Ordinal))
                {
                    zhStart = i;
                }
                else if (enStart < 0 && string.Equals(trimmed, "## English", StringComparison.OrdinalIgnoreCase))
                {
                    enStart = i;
                }
            }

            if (zhStart < 0 || enStart < 0)
            {
                return rawText;
            }

            int firstSection = Math.Min(zhStart, enStart);
            int targetStart = isEnglish ? enStart : zhStart;
            int targetEnd = targetStart == firstSection ? Math.Max(zhStart, enStart) : lines.Length;

            StringBuilder sb = new StringBuilder();
            // 保留文档顶部的一级标题（去掉语言切换提示行）
            for (int i = 0; i < firstSection; i++)
            {
                string trimmed = lines[i].Trim();
                if (trimmed.StartsWith("# ", StringComparison.Ordinal))
                {
                    sb.AppendLine(lines[i]);
                    sb.AppendLine();
                    break;
                }
            }

            for (int i = targetStart + 1; i < targetEnd; i++)
            {
                string trimmed = lines[i].Trim();
                if (i == targetEnd - 1 && (trimmed == "---" || trimmed == "***"))
                {
                    continue;
                }

                sb.AppendLine(lines[i]);
            }

            return sb.ToString();
        }

        private static bool HasBilingualSections(string path)
        {
            try
            {
                bool hasZh = false;
                bool hasEn = false;
                foreach (string line in File.ReadLines(path))
                {
                    string trimmed = line.Trim();
                    if (string.Equals(trimmed, "## 中文", StringComparison.Ordinal))
                    {
                        hasZh = true;
                    }
                    else if (string.Equals(trimmed, "## English", StringComparison.OrdinalIgnoreCase))
                    {
                        hasEn = true;
                    }

                    if (hasZh && hasEn)
                    {
                        return true;
                    }
                }
            }
            catch
            {
                // Ignore read failure during scan
            }

            return false;
        }

        private void ParseMarkdown(string rawText)
        {
            _parsedBlocks.Clear();
            if (string.IsNullOrEmpty(rawText))
            {
                return;
            }

            string filteredText = ExtractActiveLanguageMarkdown(rawText, ToolsHubLocalization.IsEnglish);
            string[] lines = filteredText.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
            bool inCodeBlock = false;
            StringBuilder codeBuilder = new StringBuilder();

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                string trimmed = line.Trim();

                if (trimmed.StartsWith("```", StringComparison.Ordinal))
                {
                    if (inCodeBlock)
                    {
                        _parsedBlocks.Add(new MarkdownBlock { Type = BlockType.Code, Content = codeBuilder.ToString().TrimEnd() });
                        codeBuilder.Clear();
                        inCodeBlock = false;
                    }
                    else
                    {
                        inCodeBlock = true;
                    }
                    continue;
                }

                if (inCodeBlock)
                {
                    codeBuilder.AppendLine(line);
                    continue;
                }

                if (trimmed == "---" || trimmed == "***" || trimmed == "___")
                {
                    _parsedBlocks.Add(new MarkdownBlock { Type = BlockType.HR, Content = string.Empty });
                    continue;
                }

                if (line.StartsWith("# ", StringComparison.Ordinal))
                {
                    _parsedBlocks.Add(new MarkdownBlock { Type = BlockType.Header1, Content = ParseInline(line.Substring(2)) });
                    continue;
                }

                if (line.StartsWith("## ", StringComparison.Ordinal))
                {
                    _parsedBlocks.Add(new MarkdownBlock { Type = BlockType.Header2, Content = ParseInline(line.Substring(3)) });
                    continue;
                }

                if (line.StartsWith("### ", StringComparison.Ordinal))
                {
                    _parsedBlocks.Add(new MarkdownBlock { Type = BlockType.Header3, Content = ParseInline(line.Substring(4)) });
                    continue;
                }

                if (line.StartsWith("#### ", StringComparison.Ordinal))
                {
                    _parsedBlocks.Add(new MarkdownBlock { Type = BlockType.Header3, Content = ParseInline(line.Substring(5)) });
                    continue;
                }

                if (line.StartsWith("> ", StringComparison.Ordinal))
                {
                    string quoteContent = ParseInline(line.Substring(2));
                    if (_parsedBlocks.Count > 0 && _parsedBlocks[_parsedBlocks.Count - 1].Type == BlockType.Quote)
                    {
                        _parsedBlocks[_parsedBlocks.Count - 1].Content += "\n" + quoteContent;
                    }
                    else
                    {
                        _parsedBlocks.Add(new MarkdownBlock { Type = BlockType.Quote, Content = quoteContent });
                    }
                    continue;
                }

                if (trimmed.StartsWith("|", StringComparison.Ordinal) && trimmed.EndsWith("|", StringComparison.Ordinal))
                {
                    if (_parsedBlocks.Count > 0 && _parsedBlocks[_parsedBlocks.Count - 1].Type == BlockType.Table)
                    {
                        _parsedBlocks[_parsedBlocks.Count - 1].Content += "\n" + trimmed;
                    }
                    else
                    {
                        _parsedBlocks.Add(new MarkdownBlock { Type = BlockType.Table, Content = trimmed });
                    }
                    continue;
                }

                if (trimmed.StartsWith("- ", StringComparison.Ordinal) || trimmed.StartsWith("* ", StringComparison.Ordinal))
                {
                    _parsedBlocks.Add(new MarkdownBlock { Type = BlockType.List, Content = "• " + ParseInline(trimmed.Substring(2)) });
                    continue;
                }

                if (Regex.IsMatch(trimmed, @"^\d+\.\s"))
                {
                    _parsedBlocks.Add(new MarkdownBlock { Type = BlockType.List, Content = ParseInline(trimmed) });
                    continue;
                }

                if (string.IsNullOrEmpty(trimmed))
                {
                    _parsedBlocks.Add(new MarkdownBlock { Type = BlockType.Paragraph, Content = string.Empty });
                    continue;
                }

                if (_parsedBlocks.Count > 0 &&
                    _parsedBlocks[_parsedBlocks.Count - 1].Type == BlockType.Paragraph &&
                    !string.IsNullOrEmpty(_parsedBlocks[_parsedBlocks.Count - 1].Content))
                {
                    _parsedBlocks[_parsedBlocks.Count - 1].Content += " " + ParseInline(trimmed);
                }
                else
                {
                    _parsedBlocks.Add(new MarkdownBlock { Type = BlockType.Paragraph, Content = ParseInline(trimmed) });
                }
            }

            if (inCodeBlock)
            {
                _parsedBlocks.Add(new MarkdownBlock { Type = BlockType.Code, Content = codeBuilder.ToString().TrimEnd() });
            }
        }

        private DocEntry GetSelectedDoc()
        {
            return _docs.FirstOrDefault(doc => doc.Path == _selectedDocPath);
        }

        private static string BuildDisplayName(string path, string relativePath)
        {
            string normalized = relativePath.Replace("\\", "/");
            if (KnownDocTitles.TryGetValue(normalized, out (string Zh, string En) mapped))
            {
                return ToolsHubLocalization.IsEnglish ? mapped.En : mapped.Zh;
            }

            string headerTitle = ExtractFirstHeader(path);
            if (!string.IsNullOrEmpty(headerTitle))
            {
                return headerTitle;
            }

            return Path.GetFileNameWithoutExtension(path);
        }

        private static string BuildCategory(string relativePath)
        {
            string normalized = relativePath.Replace("\\", "/");

            if (string.Equals(normalized, "FrameworkDoc/README.md", StringComparison.OrdinalIgnoreCase)
                || normalized.StartsWith("FrameworkDoc/00-Overview/", StringComparison.OrdinalIgnoreCase))
            {
                return "快速开始与索引";
            }

            if (normalized.StartsWith("FrameworkDoc/01-Architecture/", StringComparison.OrdinalIgnoreCase))
            {
                return "架构设计";
            }

            if (normalized.StartsWith("FrameworkDoc/04-ToolsHub/WorldFramework/", StringComparison.OrdinalIgnoreCase)
                || normalized.StartsWith("FrameworkDoc/06-WorldFramework/", StringComparison.OrdinalIgnoreCase))
            {
                return "扩展模块 (Extensions)";
            }

            if (normalized.StartsWith("FrameworkDoc/04-ToolsHub/", StringComparison.OrdinalIgnoreCase))
            {
                return "ToolsHub 与工具";
            }

            if (normalized.StartsWith("Samples/", StringComparison.OrdinalIgnoreCase)
                || normalized.StartsWith("Samples~/", StringComparison.OrdinalIgnoreCase))
            {
                return "案例研究";
            }

            if (normalized.StartsWith("FrameworkDoc/02-Kits/", StringComparison.OrdinalIgnoreCase))
            {
                string afterKits = normalized.Substring("FrameworkDoc/02-Kits/".Length);
                int slash = afterKits.IndexOf('/');
                string kitFolder = slash >= 0 ? afterKits.Substring(0, slash) : afterKits;
                if (ExtensionKitFolders.Contains(kitFolder))
                {
                    return "扩展模块 (Extensions)";
                }

                return "Kit 教学与示例";
            }

            return "其他文档";
        }

        private static string LocalizeCategory(string category)
        {
            switch (category)
            {
                case "快速开始与索引":
                    return L("快速开始与索引", "Quick Start & Index");
                case "架构设计":
                    return L("架构设计", "Architecture");
                case "Kit 教学与示例":
                    return L("Kit 教学与示例", "Kit Guides & Examples");
                case "ToolsHub 与工具":
                    return L("ToolsHub 与工具", "ToolsHub & Pipelines");
                case "案例研究":
                    return L("案例研究", "Case Studies");
                case "扩展模块 (Extensions)":
                    return L("扩展模块 (Extensions)", "Extensions");
                default:
                    return L("其他文档", "Other Docs");
            }
        }

        private static int GetCategoryOrder(string category)
        {
            switch (category)
            {
                case "快速开始与索引":
                    return 0;
                case "架构设计":
                    return 10;
                case "Kit 教学与示例":
                    return 20;
                case "ToolsHub 与工具":
                    return 30;
                case "案例研究":
                    return 40;
                case "扩展模块 (Extensions)":
                    return 50;
                default:
                    return 100;
            }
        }

        private static int BuildSortOrder(string relativePath)
        {
            string normalized = relativePath.Replace("\\", "/");
            if (normalized.EndsWith("快速开始.md", StringComparison.OrdinalIgnoreCase)) return 0;
            if (string.Equals(normalized, "FrameworkDoc/README.md", StringComparison.OrdinalIgnoreCase)) return 1;
            if (normalized.Contains("Architecture-MSV-")) return 2;
            if (normalized.Contains("ResourceAndCodeUpdatePlugins")) return 3;
            if (normalized.Contains("StellarToolsHub-说明文档")) return 4;
            if (normalized.Contains("UIKit-")) return 10;
            if (normalized.Contains("UIAdaptationKit-")) return 11;
            if (normalized.Contains("LocalizationKit-")) return 12;
            if (normalized.Contains("ResKit-统一资源-")) return 13;
            if (normalized.Contains("ResKit-CodeUpdate-HybridCLR-")) return 14;
            if (normalized.Contains("HotUpdate-Publisher-")) return 15;
            if (normalized.Contains("HotUpdate-开发规范-")) return 16;
            if (normalized.Contains("HttpKit-")) return 20;
            if (normalized.Contains("SaveKit-")) return 21;
            if (normalized.Contains("SettingsKit-")) return 22;
            if (normalized.Contains("ConfigKit-")) return 23;
            if (normalized.Contains("AudioKit-")) return 24;
            if (normalized.Contains("PoolKit-")) return 25;
            if (normalized.Contains("LogKit-")) return 26;
            if (normalized.Contains("EventKit-")) return 27;
            if (normalized.Contains("BindableKit-")) return 28;
            if (normalized.Contains("ActionKit-")) return 29;
            if (normalized.Contains("FSMKit-")) return 30;
            if (normalized.Contains("TimeKit-")) return 31;
            if (normalized.Contains("SingletonKit-")) return 32;
            if (normalized.Contains("RuntimeTools-")) return 33;
            return 80;
        }

        private static string ExtractFirstHeader(string path)
        {
            try
            {
                foreach (string line in File.ReadLines(path))
                {
                    string trimmed = line.Trim();
                    if (trimmed.StartsWith("# ", StringComparison.Ordinal))
                    {
                        return trimmed.Substring(2).Trim();
                    }
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[DocumentationHubModule] 读取标题失败: Path={path}, Error={exception.Message}");
            }

            return string.Empty;
        }

        private string ParseInline(string text)
        {
            bool isPro = EditorGUIUtility.isProSkin;
            string linkColor = isPro ? "#569cd6" : "#1558b0";
            string codeColor = isPro ? "#dcdcaa" : "#8f4d00";
            string imageColor = isPro ? "#4ec9b0" : "#1a7f64";

            text = text.Replace("<", "<\u200B");
            text = Regex.Replace(text, @"\!\[(.*?)\]\((.*?)\)", L($"<color={imageColor}>[图片: $1]</color>", $"<color={imageColor}>[Image: $1]</color>"));
            text = Regex.Replace(text, @"\[(.*?)\]\((.*?)\)", $"<color={linkColor}>$1</color>");
            text = Regex.Replace(text, @"\*\*(.*?)\*\*", "<b>$1</b>");
            text = Regex.Replace(text, @"\*(.*?)\*", "<i>$1</i>");
            text = Regex.Replace(text, @"\`(.*?)\`", $"<color={codeColor}>$1</color>");
            return text;
        }
    }
}
