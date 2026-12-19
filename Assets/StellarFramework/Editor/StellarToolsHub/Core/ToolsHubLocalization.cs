using System;
using System.Collections.Generic;
using UnityEditor;

namespace StellarFramework.Editor
{
    public enum ToolsHubLanguage
    {
        Chinese = 0,
        English = 1
    }

    /// <summary>
    /// ToolsHub 全局双语（中文 / English）本地化服务。
    /// 零外部依赖，所有 ToolsHub 模块均可直接调用 T(zh, en) 实现即时语言切换。
    /// </summary>
    public static class ToolsHubLocalization
    {
        private const string LanguagePrefKey = "StellarFramework.ToolsHub.Language";

        private static bool _initialized;
        private static ToolsHubLanguage _current = ToolsHubLanguage.Chinese;

        private static readonly Dictionary<string, string> GroupEnglishMap =
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { "Start Here", "Start Here" },
                { "资源管理", "Resources" },
                { "框架核心", "Framework Core" },
                { "热更新", "Hot Update" },
                { "生产力", "Productivity" },
                { "常用工具", "Utilities" },
                { "世界框架", "World Framework" },
                { "开发工具", "Dev Tools" },
                { "Verification", "Verification" }
            };

        private static readonly Dictionary<string, string> TitleEnglishMap =
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { "Quick Start", "Quick Start" },
                { "快速开始", "Quick Start" },
                { "AI & MCP 助手", "AI & MCP Hub" },
                { "新项目向导 (New Game Setup)", "New Game Setup" },
                { "新项目向导", "New Game Setup" },
                { "AI Skills 助手", "AI Skills Assistant" },
                { "Stellar MCP 服务", "Stellar MCP Server" },
                { "Kit 安装状态", "Kit Installation" },
                { "文档中心 (Docs)", "Documentation (Docs)" },
                { "框架文档", "Documentation" },
                { "YooAsset 资源构建", "YooAsset Build" },
                { "CDN 资源发布", "CDN Resource Publisher" },
                { "ResKit 资源审计", "ResKit Asset Audit" },
                { "资源打包 (AssetBundle)", "AssetBundle Builder" },
                { "Addressables", "Addressables" },
                { "UIKit 工具", "UIKit Tools" },
                { "AudioKit 音频中心", "AudioKit Center" },
                { "ConfigKit 配置中心", "ConfigKit Center" },
                { "EventKit 链路追踪", "EventKit Tracker" },
                { "SingletonKit 注册表", "SingletonKit Registry" },
                { "UIAdaptationKit", "UIAdaptationKit" },
                { "SaveKit 存档中心", "SaveKit Center" },
                { "SettingsKit 设置中心", "SettingsKit Center" },
                { "Localization 本地化", "LocalizationKit" },
                { "Localization TMP", "Localization TMP" },
                { "Runtime Tools", "Runtime Tools" },
                { "热更发布器", "HotUpdate Publisher" },
                { "HybridCLR DLL 导出", "HybridCLR DLL Exporter" },
                { "批量重命名", "Batch Rename" },
                { "变换工具集", "Transform Tools" },
                { "材质与资源工具", "Material & Asset Tools" },
                { "场景优化与清理", "Scene Optimization" },
                { "烘焙助手", "Bake Tools" },
                { "快速创建", "Quick Create" },
                { "Mesh 合并碰撞体生成工具", "Combined Mesh Collider" },
                { "字典序列化 (增强)", "Dictionary Serializer" },
                { "列表序列化 (增强)", "List Serializer" },
                { "脚本内容复制", "Folder Content Copy" },
                { "创建初始化目录", "Init Project Folders" },
                { "管线材质转换", "Pipeline Material Converter" },
                { "开发者快捷工具", "Developer Quick Tools" },
                { "FlowKit 流程编辑器", "FlowKit Editor" },
                { "FlowKit 工具", "FlowKit Tools" },
                { "WorldFramework 工作台", "WorldFramework Studio" },
                { "HotUpdate 发布验证", "HotUpdate Verification" },
                { "发布前自检", "Pre-Release Self Check" }
            };

        public static event Action<ToolsHubLanguage> OnLanguageChanged;

        public static ToolsHubLanguage Current
        {
            get
            {
                EnsureInitialized();
                return _current;
            }
            set => SetLanguage(value);
        }

        public static bool IsEnglish => Current == ToolsHubLanguage.English;

        public static void SetLanguage(ToolsHubLanguage language)
        {
            EnsureInitialized();
            if (_current == language)
            {
                return;
            }

            _current = language;
            EditorPrefs.SetInt(LanguagePrefKey, (int)language);
            OnLanguageChanged?.Invoke(_current);
        }

        public static void ToggleLanguage()
        {
            SetLanguage(IsEnglish ? ToolsHubLanguage.Chinese : ToolsHubLanguage.English);
        }

        public static string T(string zh, string en)
        {
            return IsEnglish ? (en ?? zh ?? string.Empty) : (zh ?? en ?? string.Empty);
        }

        public static string T(string zh, string en, params object[] args)
        {
            string format = T(zh, en);
            if (args == null || args.Length == 0)
            {
                return format;
            }

            try
            {
                return string.Format(format, args);
            }
            catch
            {
                return format;
            }
        }

        public static string Group(string rawGroup)
        {
            if (string.IsNullOrEmpty(rawGroup))
            {
                return string.Empty;
            }

            if (!IsEnglish)
            {
                return rawGroup == "Start Here" ? "快速开始" : rawGroup;
            }

            return GroupEnglishMap.TryGetValue(rawGroup, out string mapped) ? mapped : rawGroup;
        }

        public static string ModuleTitle(string rawTitle)
        {
            if (string.IsNullOrEmpty(rawTitle))
            {
                return string.Empty;
            }

            if (!IsEnglish)
            {
                return rawTitle;
            }

            return TitleEnglishMap.TryGetValue(rawTitle, out string mapped) ? mapped : rawTitle;
        }

        private static void EnsureInitialized()
        {
            if (_initialized)
            {
                return;
            }

            _initialized = true;
            int saved = EditorPrefs.GetInt(LanguagePrefKey, (int)ToolsHubLanguage.Chinese);
            _current = saved == (int)ToolsHubLanguage.English
                ? ToolsHubLanguage.English
                : ToolsHubLanguage.Chinese;
        }
    }
}
