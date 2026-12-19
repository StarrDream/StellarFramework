using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;

namespace StellarFramework.Editor
{
    /// <summary>
    /// ToolsHub 侧边栏分组与模块排序管理：
    /// 1) 提供按日常使用频率整理好的默认优先级；
    /// 2) 支持用户自定义分组顺序与组内模块顺序，持久化存储到 EditorPrefs，下次打开自动恢复。
    /// </summary>
    public static class ToolsHubOrderSettings
    {
        private const string GroupOrderPrefKey = "StellarFramework.ToolsHub.CustomGroupOrder";
        private const string ModuleOrderPrefPrefix = "StellarFramework.ToolsHub.CustomModuleOrder.";

        private static readonly string[] DefaultModulePriority =
        {
            // Start Here
            "QuickStartHubModule",
            "AiSkillsHubModule",
            "DocumentationHubModule",
            "KitInstallationHubModule",
            // 资源管理 (Resources)
            "AssetBundleToolModule",
            "AddressablesBuildHubModule",
            "YooAssetBuildHubModule",
            "ResKitAuditHubModule",
            "ResourcePublisherHubModule",
            // 框架核心 (Framework Core — ordered by daily usage frequency)
            "UIKitHubModule",
            "UIAdaptationKitHubModule",
            "LocalizationKitHubModule",
            "LocalizationTmpHubModule",
            "AudioKitHubModule",
            "ConfigKitHubModule",
            "SaveKitHubModule",
            "SettingsKitHubModule",
            "EventKitTrackerHubModule",
            "SingletonGeneratorHubModule",
            "RuntimeToolsHubModule",
            "FlowKitHubModule",
            "WorldFrameworkHubModule",
            // 热更新 (Hot Update)
            "HotUpdatePublisherHubModule",
            "HybridCLRHotUpdateExporterHubModule",
            "HotUpdateVerificationHubModule",
            // 生产力 (Productivity)
            "DeveloperQuickToolsHubModule",
            "QuickCreateModule",
            "BakeToolsModule",
            "CombinedMeshColliderHubModule",
            // 常用工具 (Utilities)
            "BatchRenameModule",
            "TransformToolsModule",
            "SmartMaterialModule",
            "SceneOptimizationModule",
            "URPConverterHubModule",
            "FolderCopyHubModule",
            "DictionarySerializerHubModule",
            "ListSerializerWindowHubModule",
            "InitProjectFoldersModule"
        };

        private static readonly Dictionary<string, int> DefaultPriorityIndex = BuildPriorityMap();

        private static Dictionary<string, int> BuildPriorityMap()
        {
            var map = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < DefaultModulePriority.Length; i++)
            {
                map[DefaultModulePriority[i]] = i;
            }

            return map;
        }

        public static bool HasCustomOrder
        {
            get
            {
                if (!string.IsNullOrEmpty(EditorPrefs.GetString(GroupOrderPrefKey, string.Empty)))
                {
                    return true;
                }

                foreach (string group in new[] { "Start Here", "资源管理", "框架核心", "热更新", "生产力", "常用工具", "Verification" })
                {
                    if (!string.IsNullOrEmpty(EditorPrefs.GetString(ModuleOrderPrefPrefix + group, string.Empty)))
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        public static List<string> SortGroups(IEnumerable<string> groupKeys, Func<string, int> defaultGroupOrder)
        {
            List<string> saved = LoadList(GroupOrderPrefKey);
            var savedMap = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < saved.Count; i++)
            {
                savedMap[saved[i]] = i;
            }

            return groupKeys
                .OrderBy(key => savedMap.TryGetValue(key, out int idx) ? idx : int.MaxValue)
                .ThenBy(defaultGroupOrder)
                .ThenBy(key => key, StringComparer.Ordinal)
                .ToList();
        }

        public static List<ToolModule> SortModules(string groupKey, IEnumerable<ToolModule> modules)
        {
            List<string> saved = LoadList(ModuleOrderPrefPrefix + groupKey);
            var savedMap = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < saved.Count; i++)
            {
                savedMap[saved[i]] = i;
            }

            return modules
                .OrderBy(m => savedMap.TryGetValue(GetModuleKey(m), out int idx) ? idx : int.MaxValue)
                .ThenBy(m => DefaultPriorityIndex.TryGetValue(GetModuleKey(m), out int defIdx) ? defIdx : int.MaxValue)
                .ThenBy(m => m.Order)
                .ThenBy(m => m.Title, StringComparer.Ordinal)
                .ToList();
        }

        public static bool MoveGroup(IReadOnlyList<string> currentGroups, string groupKey, int delta)
        {
            if (currentGroups == null || currentGroups.Count < 2) return false;
            var list = new List<string>(currentGroups);
            int index = list.IndexOf(groupKey);
            int target = index + delta;
            if (index < 0 || target < 0 || target >= list.Count) return false;

            list.RemoveAt(index);
            list.Insert(target, groupKey);
            SaveList(GroupOrderPrefKey, list);
            return true;
        }

        public static bool MoveModule(string groupKey, IReadOnlyList<ToolModule> currentModules, ToolModule module, int delta)
        {
            if (currentModules == null || currentModules.Count < 2 || module == null) return false;
            var keys = currentModules.Select(GetModuleKey).ToList();
            string moduleKey = GetModuleKey(module);
            int index = keys.IndexOf(moduleKey);
            int target = index + delta;
            if (index < 0 || target < 0 || target >= keys.Count) return false;

            keys.RemoveAt(index);
            keys.Insert(target, moduleKey);
            SaveList(ModuleOrderPrefPrefix + groupKey, keys);
            return true;
        }

        public static void ResetAll(IEnumerable<string> knownGroups)
        {
            EditorPrefs.DeleteKey(GroupOrderPrefKey);
            if (knownGroups != null)
            {
                foreach (string g in knownGroups)
                {
                    EditorPrefs.DeleteKey(ModuleOrderPrefPrefix + g);
                }
            }
        }

        public static string GetModuleKey(ToolModule module)
        {
            return module?.GetType().Name ?? string.Empty;
        }

        private static List<string> LoadList(string prefKey)
        {
            string raw = EditorPrefs.GetString(prefKey, string.Empty);
            if (string.IsNullOrWhiteSpace(raw))
            {
                return new List<string>();
            }

            return raw.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(item => item.Trim())
                .Where(item => !string.IsNullOrEmpty(item))
                .Distinct(StringComparer.Ordinal)
                .ToList();
        }

        private static void SaveList(string prefKey, IEnumerable<string> items)
        {
            EditorPrefs.SetString(prefKey, string.Join("|", items));
        }
    }
}
