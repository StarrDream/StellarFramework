using System;
using UnityEditor;

namespace StellarFramework.Editor
{
    public enum StellarMcpToolGroup
    {
        Inspection = 0,
        Documentation = 1,
        Audit = 2,
        Actions = 3
    }

    /// <summary>
    /// StellarFramework 专属 MCP 服务持久化配置（按工程独立或编辑器全局配置）。
    /// </summary>
    public static class StellarMcpSettings
    {
        public const int DefaultPort = 8095;
        public const int MinPort = 1024;
        public const int MaxPort = 65535;

        private const string PrefAutoStart = "StellarFramework.MCP.AutoStart";
        private const string PrefPort = "StellarFramework.MCP.Port";
        private const string PrefReadOnly = "StellarFramework.MCP.ReadOnly";
        private const string PrefEnableInspection = "StellarFramework.MCP.Group.Inspection";
        private const string PrefEnableDocumentation = "StellarFramework.MCP.Group.Documentation";
        private const string PrefEnableAudit = "StellarFramework.MCP.Group.Audit";
        private const string PrefEnableActions = "StellarFramework.MCP.Group.Actions";

        public static event Action OnSettingsChanged;

        public static bool AutoStart
        {
            get => EditorPrefs.GetBool(PrefAutoStart, true);
            set
            {
                if (AutoStart == value) return;
                EditorPrefs.SetBool(PrefAutoStart, value);
                OnSettingsChanged?.Invoke();
            }
        }

        public static int PreferredPort
        {
            get
            {
                int saved = EditorPrefs.GetInt(PrefPort, DefaultPort);
                return saved >= MinPort && saved <= MaxPort ? saved : DefaultPort;
            }
            set
            {
                int clamped = Math.Max(MinPort, Math.Min(MaxPort, value));
                if (PreferredPort == clamped) return;
                EditorPrefs.SetInt(PrefPort, clamped);
                OnSettingsChanged?.Invoke();
            }
        }

        public static bool ReadOnlyMode
        {
            get => EditorPrefs.GetBool(PrefReadOnly, false);
            set
            {
                if (ReadOnlyMode == value) return;
                EditorPrefs.SetBool(PrefReadOnly, value);
                OnSettingsChanged?.Invoke();
            }
        }

        public static bool EnableInspectionTools
        {
            get => EditorPrefs.GetBool(PrefEnableInspection, true);
            set
            {
                if (EnableInspectionTools == value) return;
                EditorPrefs.SetBool(PrefEnableInspection, value);
                OnSettingsChanged?.Invoke();
            }
        }

        public static bool EnableDocumentationTools
        {
            get => EditorPrefs.GetBool(PrefEnableDocumentation, true);
            set
            {
                if (EnableDocumentationTools == value) return;
                EditorPrefs.SetBool(PrefEnableDocumentation, value);
                OnSettingsChanged?.Invoke();
            }
        }

        public static bool EnableAuditTools
        {
            get => EditorPrefs.GetBool(PrefEnableAudit, true);
            set
            {
                if (EnableAuditTools == value) return;
                EditorPrefs.SetBool(PrefEnableAudit, value);
                OnSettingsChanged?.Invoke();
            }
        }

        public static bool EnableActionTools
        {
            get => EditorPrefs.GetBool(PrefEnableActions, true);
            set
            {
                if (EnableActionTools == value) return;
                EditorPrefs.SetBool(PrefEnableActions, value);
                OnSettingsChanged?.Invoke();
            }
        }

        public static bool IsGroupEnabled(StellarMcpToolGroup group)
        {
            switch (group)
            {
                case StellarMcpToolGroup.Inspection: return EnableInspectionTools;
                case StellarMcpToolGroup.Documentation: return EnableDocumentationTools;
                case StellarMcpToolGroup.Audit: return EnableAuditTools;
                case StellarMcpToolGroup.Actions: return EnableActionTools;
                default: return true;
            }
        }

        public static void SetGroupEnabled(StellarMcpToolGroup group, bool enabled)
        {
            switch (group)
            {
                case StellarMcpToolGroup.Inspection: EnableInspectionTools = enabled; break;
                case StellarMcpToolGroup.Documentation: EnableDocumentationTools = enabled; break;
                case StellarMcpToolGroup.Audit: EnableAuditTools = enabled; break;
                case StellarMcpToolGroup.Actions: EnableActionTools = enabled; break;
            }
        }
    }
}
