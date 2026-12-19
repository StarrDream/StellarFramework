using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using StellarFramework.Editor.Modules;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace StellarFramework.Editor
{
    public sealed class StellarMcpToolDescriptor
    {
        public string Name;
        public string Description;
        public StellarMcpToolGroup Group;
        public bool IsWriteOperation;
        public Dictionary<string, object> InputSchema;
        public Func<Dictionary<string, object>, object> Handler;
    }

    public sealed class StellarMcpConsoleEntry
    {
        public string Timestamp;
        public string Level;
        public string Message;
    }

    /// <summary>
    /// StellarFramework 专属 MCP 工具注册表与执行器。
    /// 聚焦框架能力：框架版本与 Kit 检视、MSV 架构扫描、MSV 边界静态审计、框架文档与 AI Skills 检索、
    /// MSV 模块脚手架、ToolsHub 模块唤起、更新状态查询与基础编辑器日志/状态。
    /// </summary>
    [InitializeOnLoad]
    public static class StellarMcpTools
    {
        private const int MaxConsoleEntries = 60;
        private static readonly object LogLock = new object();
        private static readonly List<StellarMcpConsoleEntry> ConsoleBuffer = new List<StellarMcpConsoleEntry>(MaxConsoleEntries);
        private static readonly List<StellarMcpToolDescriptor> AllTools = BuildTools();

        static StellarMcpTools()
        {
            Application.logMessageReceivedThreaded -= OnLogMessage;
            Application.logMessageReceivedThreaded += OnLogMessage;
        }

        private static void OnLogMessage(string condition, string stackTrace, LogType type)
        {
            string level = type == LogType.Error || type == LogType.Exception || type == LogType.Assert
                ? "Error"
                : type == LogType.Warning
                    ? "Warning"
                    : "Log";

            lock (LogLock)
            {
                if (ConsoleBuffer.Count >= MaxConsoleEntries)
                {
                    ConsoleBuffer.RemoveAt(0);
                }

                ConsoleBuffer.Add(new StellarMcpConsoleEntry
                {
                    Timestamp = DateTime.Now.ToString("HH:mm:ss"),
                    Level = level,
                    Message = condition ?? string.Empty
                });
            }
        }

        public static IReadOnlyList<StellarMcpToolDescriptor> GetAllTools() => AllTools;

        public static List<StellarMcpToolDescriptor> GetEnabledTools()
        {
            var enabled = new List<StellarMcpToolDescriptor>();
            for (int i = 0; i < AllTools.Count; i++)
            {
                StellarMcpToolDescriptor tool = AllTools[i];
                if (!StellarMcpSettings.IsGroupEnabled(tool.Group))
                {
                    continue;
                }

                if (tool.IsWriteOperation && StellarMcpSettings.ReadOnlyMode)
                {
                    continue;
                }

                enabled.Add(tool);
            }

            return enabled;
        }

        public static StellarMcpToolDescriptor FindTool(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return null;
            }

            return AllTools.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.Ordinal));
        }

        public static bool CanExecute(StellarMcpToolDescriptor tool, out string denialReason)
        {
            if (tool == null)
            {
                denialReason = "Unknown tool.";
                return false;
            }

            if (!StellarMcpSettings.IsGroupEnabled(tool.Group))
            {
                denialReason = $"Tool group '{tool.Group}' is currently disabled in StellarFramework ToolsHub MCP Settings.";
                return false;
            }

            if (tool.IsWriteOperation && StellarMcpSettings.ReadOnlyMode)
            {
                denialReason = $"Tool '{tool.Name}' modifies project state and is blocked because MCP Read-Only Mode is enabled.";
                return false;
            }

            denialReason = string.Empty;
            return true;
        }

        private static List<StellarMcpToolDescriptor> BuildTools()
        {
            return new List<StellarMcpToolDescriptor>
            {
                new StellarMcpToolDescriptor
                {
                    Name = "get_framework_info",
                    Description = "Get StellarFramework version, install kind (UPM/Local/Dev), Unity version, MCP status, and cached update status.",
                    Group = StellarMcpToolGroup.Inspection,
                    IsWriteOperation = false,
                    InputSchema = EmptySchema(),
                    Handler = HandleGetFrameworkInfo
                },
                new StellarMcpToolDescriptor
                {
                    Name = "list_kits",
                    Description = "List installed StellarFramework .asmdef assemblies and optional UPM dependency status (UniTask, YooAsset, HybridCLR, Addressables).",
                    Group = StellarMcpToolGroup.Inspection,
                    IsWriteOperation = false,
                    InputSchema = EmptySchema(),
                    Handler = HandleListKits
                },
                new StellarMcpToolDescriptor
                {
                    Name = "scan_msv_architecture",
                    Description = "Scan project scripts under Assets/ for StellarFramework MSV classes (Architecture<T>, AbstractModel/IReadOnlyModel, AbstractService, StellarView/StellarUIPanel/UISubViewBase).",
                    Group = StellarMcpToolGroup.Inspection,
                    IsWriteOperation = false,
                    InputSchema = ObjectSchema(new Dictionary<string, object>
                    {
                        { "rootFolder", Prop("string", "Optional relative folder under Assets/ to scan (defaults to Assets, excluding Assets/StellarFramework).") }
                    }),
                    Handler = HandleScanMsvArchitecture
                },
                new StellarMcpToolDescriptor
                {
                    Name = "list_toolshub_modules",
                    Description = "List all currently loaded StellarFramework ToolsHub editor modules with their group, title, and type name.",
                    Group = StellarMcpToolGroup.Inspection,
                    IsWriteOperation = false,
                    InputSchema = EmptySchema(),
                    Handler = HandleListToolsHubModules
                },
                new StellarMcpToolDescriptor
                {
                    Name = "get_editor_status",
                    Description = "Get current Unity Editor status (compiling, updating, playing, active scene, selected assets/objects).",
                    Group = StellarMcpToolGroup.Inspection,
                    IsWriteOperation = false,
                    InputSchema = EmptySchema(),
                    Handler = HandleGetEditorStatus
                },
                new StellarMcpToolDescriptor
                {
                    Name = "get_console_logs",
                    Description = "Get recent Unity Editor console messages captured since domain reload.",
                    Group = StellarMcpToolGroup.Inspection,
                    IsWriteOperation = false,
                    InputSchema = ObjectSchema(new Dictionary<string, object>
                    {
                        { "level", Prop("string", "Optional filter: All, Error, Warning, Log. Default: All.") },
                        { "limit", Prop("integer", "Maximum entries to return (1-60). Default: 20.") }
                    }),
                    Handler = HandleGetConsoleLogs
                },
                new StellarMcpToolDescriptor
                {
                    Name = "search_framework_docs",
                    Description = "Search StellarFramework built-in FrameworkDoc markdown guides by keyword.",
                    Group = StellarMcpToolGroup.Documentation,
                    IsWriteOperation = false,
                    InputSchema = ObjectSchema(new Dictionary<string, object>
                    {
                        { "query", Prop("string", "Keyword to search in document titles and contents.") },
                        { "limit", Prop("integer", "Max results (1-30). Default: 10.") }
                    }, "query"),
                    Handler = HandleSearchDocs
                },
                new StellarMcpToolDescriptor
                {
                    Name = "read_framework_doc",
                    Description = "Read a markdown document inside StellarFramework/FrameworkDoc by relative path.",
                    Group = StellarMcpToolGroup.Documentation,
                    IsWriteOperation = false,
                    InputSchema = ObjectSchema(new Dictionary<string, object>
                    {
                        { "relativePath", Prop("string", "Path relative to FrameworkDoc/, e.g. 'README.md' or '00-Overview/快速开始.md'.") },
                        { "maxChars", Prop("integer", "Maximum characters to return (500-20000). Default: 8000.") }
                    }, "relativePath"),
                    Handler = HandleReadDoc
                },
                new StellarMcpToolDescriptor
                {
                    Name = "list_ai_skills",
                    Description = "Check StellarFramework bundled AI Skills deployment status and list available skill names.",
                    Group = StellarMcpToolGroup.Documentation,
                    IsWriteOperation = false,
                    InputSchema = EmptySchema(),
                    Handler = HandleListAiSkills
                },
                new StellarMcpToolDescriptor
                {
                    Name = "audit_msv_boundaries",
                    Description = "Run a static audit on project scripts under Assets/ for MSV boundary violations (View accessing mutable Model, IReadOnlyModel exposing BindableProperty<T>, missing RegisterCleanup).",
                    Group = StellarMcpToolGroup.Audit,
                    IsWriteOperation = false,
                    InputSchema = ObjectSchema(new Dictionary<string, object>
                    {
                        { "rootFolder", Prop("string", "Optional relative folder under Assets/ to audit (excludes Assets/StellarFramework).") }
                    }),
                    Handler = HandleAuditMsvBoundaries
                },
                new StellarMcpToolDescriptor
                {
                    Name = "check_framework_update",
                    Description = "Return current StellarFramework version, latest cached GitHub release, and optionally trigger an immediate release check.",
                    Group = StellarMcpToolGroup.Inspection,
                    IsWriteOperation = false,
                    InputSchema = ObjectSchema(new Dictionary<string, object>
                    {
                        { "forceCheck", Prop("boolean", "If true, initiates an async GitHub release check immediately.") }
                    }),
                    Handler = HandleCheckUpdate
                },
                new StellarMcpToolDescriptor
                {
                    Name = "deploy_ai_skills",
                    Description = "Deploy bundled StellarFramework AI Skills (AGENTS.md + .agents/skills/stellarframework-*) to the Unity project root.",
                    Group = StellarMcpToolGroup.Actions,
                    IsWriteOperation = true,
                    InputSchema = ObjectSchema(new Dictionary<string, object>
                    {
                        { "overwriteExisting", Prop("boolean", "Whether to overwrite existing skill files. Default: true.") }
                    }),
                    Handler = HandleDeployAiSkills
                },
                new StellarMcpToolDescriptor
                {
                    Name = "scaffold_msv_module",
                    Description = "Generate StellarFramework 2.0 MSV boilerplate files (IReadOnly{Name}Model, {Name}Model, {Name}Service, and optional {Name}Panel) under an Assets/ folder.",
                    Group = StellarMcpToolGroup.Actions,
                    IsWriteOperation = true,
                    InputSchema = ObjectSchema(new Dictionary<string, object>
                    {
                        { "moduleName", Prop("string", "PascalCase module name, e.g. 'Inventory'.") },
                        { "namespaceName", Prop("string", "C# namespace, e.g. 'Game.Inventory'.") },
                        { "outputFolder", Prop("string", "Target folder inside Assets/, e.g. 'Assets/_Project/Scripts/Inventory'.") },
                        { "includePanel", Prop("boolean", "Also generate a StellarUIPanel stub. Default: true.") },
                        { "overwriteExisting", Prop("boolean", "Overwrite existing files if present. Default: false.") }
                    }, "moduleName", "namespaceName", "outputFolder"),
                    Handler = HandleScaffoldMsvModule
                },
                new StellarMcpToolDescriptor
                {
                    Name = "open_toolshub_module",
                    Description = "Open StellarFramework ToolsHub and select a module by title or C# type name.",
                    Group = StellarMcpToolGroup.Actions,
                    IsWriteOperation = true,
                    InputSchema = ObjectSchema(new Dictionary<string, object>
                    {
                        { "module", Prop("string", "Module title (ZH or EN) or C# class name, e.g. 'UIKitHubModule' or 'Quick Start'.") }
                    }, "module"),
                    Handler = HandleOpenToolsHubModule
                },
                new StellarMcpToolDescriptor
                {
                    Name = "refresh_asset_database",
                    Description = "Trigger Unity AssetDatabase.Refresh() to import new scripts or assets.",
                    Group = StellarMcpToolGroup.Actions,
                    IsWriteOperation = true,
                    InputSchema = EmptySchema(),
                    Handler = _ =>
                    {
                        AssetDatabase.Refresh();
                        return new Dictionary<string, object> { { "refreshed", true } };
                    }
                }
            };
        }

        private static object HandleGetFrameworkInfo(Dictionary<string, object> _)
        {
            FrameworkReleaseInfo latest = StellarUpdateService.LatestRelease;
            return new Dictionary<string, object>
            {
                { "framework", "StellarFramework" },
                { "version", StellarUpdateService.CurrentVersion },
                { "installKind", StellarUpdateService.InstallKind.ToString() },
                { "projectName", Path.GetFileName(StellarFrameworkPathUtility.GetProjectRoot()) },
                { "unityVersion", Application.unityVersion },
                { "assetPrefix", StellarFrameworkPathUtility.GetFrameworkAssetPrefix() },
                { "mcpUrl", StellarMcpServer.McpUrl },
                { "readOnlyMode", StellarMcpSettings.ReadOnlyMode },
                { "language", ToolsHubLocalization.Current.ToString() },
                { "latestReleaseVersion", latest?.Version ?? string.Empty },
                { "hasUpdate", StellarUpdateService.HasUpdate },
                { "ignoredVersion", StellarUpdateService.IgnoredVersion }
            };
        }

        private static object HandleListKits(Dictionary<string, object> _)
        {
            string frameworkRoot = StellarFrameworkPathUtility.GetFrameworkRootAbsolutePath();
            var assemblies = new List<string>();
            if (Directory.Exists(frameworkRoot))
            {
                foreach (string file in Directory.GetFiles(frameworkRoot, "*.asmdef", SearchOption.AllDirectories))
                {
                    if (file.IndexOf("Samples~", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    assemblies.Add(Path.GetFileNameWithoutExtension(file));
                }
            }

            assemblies.Sort(StringComparer.Ordinal);
            var upmList = new List<object>();
            for (int i = 0; i < UpmDependencyBootstrap.ManagedPackages.Length; i++)
            {
                UpmDependencyBootstrap.OptionalUpmPackageSpec pkg = UpmDependencyBootstrap.ManagedPackages[i];
                upmList.Add(new Dictionary<string, object>
                {
                    { "packageId", pkg.PackageId },
                    { "displayName", pkg.DisplayName },
                    { "installed", UpmDependencyBootstrap.IsPackageInstalled(pkg.PackageId) },
                    { "coreRequired", pkg.IsCoreRequired }
                });
            }

            return new Dictionary<string, object>
            {
                { "assemblyCount", assemblies.Count },
                { "assemblies", assemblies },
                { "managedUpmPackages", upmList }
            };
        }

        private static object HandleScanMsvArchitecture(Dictionary<string, object> args)
        {
            string rootFolder = GetArgString(args, "rootFolder", "Assets");
            if (!TryResolveAssetsDirectory(rootFolder, out string absDir, out string error))
            {
                return ErrorResult(error);
            }

            var architectures = new List<string>();
            var readOnlyModels = new List<string>();
            var models = new List<string>();
            var services = new List<string>();
            var views = new List<string>();

            foreach (string file in EnumerateUserCSharpFiles(absDir))
            {
                string rel = ToProjectRelative(file);
                string content = File.ReadAllText(file);
                if (Regex.IsMatch(content, @":\s*Architecture<")) architectures.Add(rel);
                if (Regex.IsMatch(content, @"\binterface\s+\w+\s*:\s*[^{]*\bIReadOnlyModel\b")) readOnlyModels.Add(rel);
                if (Regex.IsMatch(content, @"\bclass\s+\w+\s*:\s*[^{]*\bAbstractModel\b")) models.Add(rel);
                if (Regex.IsMatch(content, @"\bclass\s+\w+\s*:\s*[^{]*\bAbstractService\b")) services.Add(rel);
                if (Regex.IsMatch(content, @"\bclass\s+\w+\s*:\s*[^{]*\b(?:StellarView|StellarUIPanel|UISubViewBase)\b")) views.Add(rel);
            }

            return new Dictionary<string, object>
            {
                { "scannedFolder", rootFolder },
                { "architectures", architectures },
                { "readOnlyModels", readOnlyModels },
                { "models", models },
                { "services", services },
                { "views", views }
            };
        }

        private static object HandleListToolsHubModules(Dictionary<string, object> _)
        {
            IReadOnlyList<StellarFrameworkTools.ToolModuleDescriptor> modules = StellarFrameworkTools.GetAvailableModules();
            var list = new List<object>(modules.Count);
            for (int i = 0; i < modules.Count; i++)
            {
                StellarFrameworkTools.ToolModuleDescriptor m = modules[i];
                list.Add(new Dictionary<string, object>
                {
                    { "group", m.Group },
                    { "localizedGroup", ToolsHubLocalization.Group(m.Group) },
                    { "title", m.Title },
                    { "localizedTitle", ToolsHubLocalization.ModuleTitle(m.Title) },
                    { "order", m.Order },
                    { "typeName", m.ModuleType?.Name ?? string.Empty }
                });
            }

            return new Dictionary<string, object>
            {
                { "count", list.Count },
                { "modules", list }
            };
        }

        private static object HandleGetEditorStatus(Dictionary<string, object> _)
        {
            UnityEngine.SceneManagement.Scene activeScene = EditorSceneManager.GetActiveScene();
            string[] selectedNames = Selection.objects != null
                ? Selection.objects.Where(o => o != null).Select(o => o.name).Take(20).ToArray()
                : Array.Empty<string>();

            return new Dictionary<string, object>
            {
                { "isCompiling", EditorApplication.isCompiling },
                { "isUpdating", EditorApplication.isUpdating },
                { "isPlaying", EditorApplication.isPlaying },
                { "isPaused", EditorApplication.isPaused },
                { "activeSceneName", activeScene.IsValid() ? activeScene.name : string.Empty },
                { "activeScenePath", activeScene.IsValid() ? activeScene.path : string.Empty },
                { "selectedObjects", selectedNames }
            };
        }

        private static object HandleGetConsoleLogs(Dictionary<string, object> args)
        {
            string level = GetArgString(args, "level", "All");
            int limit = Math.Max(1, Math.Min(MaxConsoleEntries, GetArgInt(args, "limit", 20)));
            var result = new List<object>();

            lock (LogLock)
            {
                for (int i = ConsoleBuffer.Count - 1; i >= 0 && result.Count < limit; i--)
                {
                    StellarMcpConsoleEntry entry = ConsoleBuffer[i];
                    if (!string.Equals(level, "All", StringComparison.OrdinalIgnoreCase) &&
                        !string.Equals(entry.Level, level, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    result.Add(new Dictionary<string, object>
                    {
                        { "time", entry.Timestamp },
                        { "level", entry.Level },
                        { "message", entry.Message }
                    });
                }
            }

            result.Reverse();
            return new Dictionary<string, object>
            {
                { "count", result.Count },
                { "entries", result }
            };
        }

        private static object HandleSearchDocs(Dictionary<string, object> args)
        {
            string query = GetArgString(args, "query", string.Empty).Trim();
            int limit = Math.Max(1, Math.Min(30, GetArgInt(args, "limit", 10)));
            if (string.IsNullOrWhiteSpace(query))
            {
                return ErrorResult("Parameter 'query' is required.");
            }

            string docsRoot = StellarFrameworkPathUtility.ResolveAbsolutePath("Assets/StellarFramework/FrameworkDoc");
            if (!Directory.Exists(docsRoot))
            {
                return ErrorResult("FrameworkDoc directory not found.");
            }

            var matches = new List<object>();
            foreach (string file in Directory.GetFiles(docsRoot, "*.md", SearchOption.AllDirectories))
            {
                string rel = file.Substring(docsRoot.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Replace('\\', '/');
                string text = File.ReadAllText(file, Encoding.UTF8);
                bool titleHit = rel.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
                int bodyIdx = text.IndexOf(query, StringComparison.OrdinalIgnoreCase);
                if (!titleHit && bodyIdx < 0)
                {
                    continue;
                }

                string snippet = string.Empty;
                if (bodyIdx >= 0)
                {
                    int start = Math.Max(0, bodyIdx - 60);
                    int len = Math.Min(text.Length - start, 180);
                    snippet = text.Substring(start, len).Replace('\r', ' ').Replace('\n', ' ').Trim();
                }

                matches.Add(new Dictionary<string, object>
                {
                    { "relativePath", rel },
                    { "titleMatch", titleHit },
                    { "snippet", snippet }
                });

                if (matches.Count >= limit)
                {
                    break;
                }
            }

            return new Dictionary<string, object>
            {
                { "query", query },
                { "count", matches.Count },
                { "matches", matches }
            };
        }

        private static object HandleReadDoc(Dictionary<string, object> args)
        {
            string rel = GetArgString(args, "relativePath", string.Empty).Replace('\\', '/').TrimStart('/');
            int maxChars = Math.Max(500, Math.Min(20000, GetArgInt(args, "maxChars", 8000)));
            if (string.IsNullOrWhiteSpace(rel) || rel.Contains(".."))
            {
                return ErrorResult("Invalid relativePath.");
            }

            string docsRoot = Path.GetFullPath(StellarFrameworkPathUtility.ResolveAbsolutePath("Assets/StellarFramework/FrameworkDoc"));
            string target = Path.GetFullPath(Path.Combine(docsRoot, rel.Replace('/', Path.DirectorySeparatorChar)));
            if (!target.StartsWith(docsRoot, StringComparison.OrdinalIgnoreCase) || !File.Exists(target))
            {
                return ErrorResult($"Document not found: {rel}");
            }

            string content = File.ReadAllText(target, Encoding.UTF8);
            bool truncated = content.Length > maxChars;
            if (truncated)
            {
                content = content.Substring(0, maxChars);
            }

            return new Dictionary<string, object>
            {
                { "relativePath", rel },
                { "truncated", truncated },
                { "content", content }
            };
        }

        private static object HandleListAiSkills(Dictionary<string, object> _)
        {
            return new Dictionary<string, object>
            {
                { "deployed", AiSkillsDeployer.IsDeployed() },
                { "skills", AiSkillsDeployer.SkillNames }
            };
        }

        private static object HandleAuditMsvBoundaries(Dictionary<string, object> args)
        {
            string rootFolder = GetArgString(args, "rootFolder", "Assets");
            if (!TryResolveAssetsDirectory(rootFolder, out string absDir, out string error))
            {
                return ErrorResult(error);
            }

            var findings = new List<object>();
            int scanned = 0;

            foreach (string file in EnumerateUserCSharpFiles(absDir))
            {
                scanned++;
                string rel = ToProjectRelative(file);
                string content = File.ReadAllText(file);

                bool isView = Regex.IsMatch(content, @"\bclass\s+\w+\s*:\s*[^{]*\b(?:StellarView|StellarUIPanel|UISubViewBase)\b");
                if (isView && Regex.IsMatch(content, @"\bGetModel<"))
                {
                    findings.Add(new Dictionary<string, object>
                    {
                        { "severity", "Error" },
                        { "rule", "MSV-VIEW-MUTABLE-MODEL" },
                        { "file", rel },
                        { "message", "View/UIPanel appears to call GetModel<T>(); Views must use GetReadOnlyModel<IReadOnly...>()." }
                    });
                }

                bool isReadOnlyContract = Regex.IsMatch(content, @"\binterface\s+\w+\s*:\s*[^{]*\bIReadOnlyModel\b");
                if (isReadOnlyContract && Regex.IsMatch(content, @"\bBindable(?:Property|List|Dictionary)<"))
                {
                    findings.Add(new Dictionary<string, object>
                    {
                        { "severity", "Warning" },
                        { "rule", "MSV-READONLY-MUTABLE-BINDABLE" },
                        { "file", rel },
                        { "message", "IReadOnlyModel interface exposes mutable BindableProperty/List/Dictionary; expose IReadOnlyBindable* instead." }
                    });
                }
            }

            return new Dictionary<string, object>
            {
                { "scannedFiles", scanned },
                { "findingCount", findings.Count },
                { "findings", findings }
            };
        }

        private static object HandleCheckUpdate(Dictionary<string, object> args)
        {
            bool force = GetArgBool(args, "forceCheck", false);
            bool started = false;
            if (force)
            {
                started = StellarUpdateService.StartCheck(force: true);
            }

            FrameworkReleaseInfo latest = StellarUpdateService.LatestRelease;
            return new Dictionary<string, object>
            {
                { "currentVersion", StellarUpdateService.CurrentVersion },
                { "installKind", StellarUpdateService.InstallKind.ToString() },
                { "checkStarted", started },
                { "isChecking", StellarUpdateService.IsChecking },
                { "hasUpdate", StellarUpdateService.HasUpdate },
                { "hasVisibleUpdate", StellarUpdateService.HasVisibleUpdate },
                { "ignoredVersion", StellarUpdateService.IgnoredVersion },
                { "latestVersion", latest?.Version ?? string.Empty },
                { "latestTag", latest?.TagName ?? string.Empty },
                { "releaseUrl", latest?.ReleaseUrl ?? StellarUpdateService.ReleasesPageUrl },
                { "lastError", StellarUpdateService.LastError }
            };
        }

        private static object HandleDeployAiSkills(Dictionary<string, object> args)
        {
            bool overwrite = GetArgBool(args, "overwriteExisting", true);
            AiSkillsDeployer.DeployResult res = AiSkillsDeployer.DeployToProjectRoot(overwriteExisting: overwrite);
            return new Dictionary<string, object>
            {
                { "success", res.Success },
                { "message", res.Message },
                { "writtenCount", res.WrittenPaths.Count },
                { "skippedCount", res.SkippedPaths.Count }
            };
        }

        private static object HandleScaffoldMsvModule(Dictionary<string, object> args)
        {
            string moduleName = GetArgString(args, "moduleName", string.Empty).Trim();
            string ns = GetArgString(args, "namespaceName", string.Empty).Trim();
            string outputFolder = GetArgString(args, "outputFolder", string.Empty).Trim().Replace('\\', '/').TrimEnd('/');
            bool includePanel = GetArgBool(args, "includePanel", true);
            bool overwrite = GetArgBool(args, "overwriteExisting", false);

            if (!Regex.IsMatch(moduleName, @"^[A-Za-z_][A-Za-z0-9_]*$"))
            {
                return ErrorResult("Invalid moduleName. Must be a valid C# identifier.");
            }

            if (!Regex.IsMatch(ns, @"^[A-Za-z_][A-Za-z0-9_]*(\.[A-Za-z_][A-Za-z0-9_]*)*$"))
            {
                return ErrorResult("Invalid namespaceName. Must be a valid C# namespace.");
            }

            if (!TryResolveAssetsDirectory(outputFolder, out string absDir, out string error, allowCreate: true))
            {
                return ErrorResult(error);
            }

            Directory.CreateDirectory(absDir);
            var created = new List<string>();
            var skipped = new List<string>();
            UTF8Encoding utf8NoBom = new UTF8Encoding(false);

            void WriteScript(string fileName, string source)
            {
                string fullPath = Path.Combine(absDir, fileName);
                string relPath = outputFolder + "/" + fileName;
                if (File.Exists(fullPath) && !overwrite)
                {
                    skipped.Add(relPath);
                    return;
                }

                File.WriteAllText(fullPath, source.Replace("\r\n", "\n"), utf8NoBom);
                created.Add(relPath);
            }

            WriteScript($"IReadOnly{moduleName}Model.cs",
                $"using System;\nusing StellarFramework;\n\nnamespace {ns}\n{{\n    public interface IReadOnly{moduleName}Model : IReadOnlyModel\n    {{\n        int Value {{ get; }}\n        event Action<int> ValueChanged;\n    }}\n}}\n");

            WriteScript($"{moduleName}Model.cs",
                $"using System;\nusing StellarFramework;\n\nnamespace {ns}\n{{\n    public sealed class {moduleName}Model : AbstractModel, IReadOnly{moduleName}Model\n    {{\n        public int Value {{ get; private set; }}\n        public event Action<int> ValueChanged;\n\n        protected override void OnInit() {{ }}\n\n        public void SetValue(int value)\n        {{\n            if (Value == value) return;\n            Value = value;\n            ValueChanged?.Invoke(Value);\n        }}\n    }}\n}}\n");

            WriteScript($"{moduleName}Service.cs",
                $"using StellarFramework;\n\nnamespace {ns}\n{{\n    public sealed class {moduleName}Service : AbstractService\n    {{\n        protected override void OnInit() {{ }}\n\n        public void UpdateValue(int newValue)\n        {{\n            var model = GetModel<{moduleName}Model>();\n            model.SetValue(newValue);\n        }}\n    }}\n}}\n");

            if (includePanel)
            {
                WriteScript($"{moduleName}Panel.cs",
                    $"using StellarFramework;\nusing StellarFramework.UI;\n\nnamespace {ns}\n{{\n    public sealed class {moduleName}Panel : StellarUIPanel\n    {{\n        // TODO: return your project's Architecture.Interface\n        public override IReadOnlyArchitecture Architecture => null;\n\n        public override void OnBind()\n        {{\n            var model = this.GetReadOnlyModel<IReadOnly{moduleName}Model>();\n            if (model == null) return;\n            void OnValueChanged(int v) {{ }}\n            model.ValueChanged += OnValueChanged;\n            RegisterCleanup(() => model.ValueChanged -= OnValueChanged);\n        }}\n    }}\n}}\n");
            }

            AssetDatabase.Refresh();
            return new Dictionary<string, object>
            {
                { "success", true },
                { "createdFiles", created },
                { "skippedFiles", skipped }
            };
        }

        private static object HandleOpenToolsHubModule(Dictionary<string, object> args)
        {
            string query = GetArgString(args, "module", string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(query))
            {
                StellarFrameworkTools.ShowWindow();
                return new Dictionary<string, object> { { "opened", "ToolsHub" } };
            }

            IReadOnlyList<StellarFrameworkTools.ToolModuleDescriptor> modules = StellarFrameworkTools.GetAvailableModules();
            foreach (StellarFrameworkTools.ToolModuleDescriptor m in modules)
            {
                if (string.Equals(m.ModuleType?.Name, query, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(m.Title, query, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(ToolsHubLocalization.ModuleTitle(m.Title), query, StringComparison.OrdinalIgnoreCase))
                {
                    StellarFrameworkTools.OpenModule(m.ModuleType);
                    return new Dictionary<string, object>
                    {
                        { "opened", m.Title },
                        { "typeName", m.ModuleType?.Name ?? string.Empty }
                    };
                }
            }

            return ErrorResult($"ToolsHub module not found: {query}");
        }

        private static IEnumerable<string> EnumerateUserCSharpFiles(string absDir)
        {
            string frameworkDir = Path.GetFullPath(Path.Combine(StellarFrameworkPathUtility.GetProjectRoot(), "Assets", "StellarFramework"));
            foreach (string file in Directory.GetFiles(absDir, "*.cs", SearchOption.AllDirectories))
            {
                string full = Path.GetFullPath(file);
                if (full.StartsWith(frameworkDir, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                yield return full;
            }
        }

        private static bool TryResolveAssetsDirectory(string relativeFolder, out string absDir, out string error, bool allowCreate = false)
        {
            absDir = string.Empty;
            error = string.Empty;
            string norm = (relativeFolder ?? string.Empty).Replace('\\', '/').Trim().TrimEnd('/');
            if (string.IsNullOrWhiteSpace(norm) ||
                (!string.Equals(norm, "Assets", StringComparison.OrdinalIgnoreCase) &&
                 !norm.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase)) ||
                norm.Contains(".."))
            {
                error = "Folder must be inside Assets/ and must not contain '..'.";
                return false;
            }

            string projectRoot = Path.GetFullPath(StellarFrameworkPathUtility.GetProjectRoot());
            string assetsRoot = Path.GetFullPath(Path.Combine(projectRoot, "Assets"));
            string candidate = Path.GetFullPath(Path.Combine(projectRoot, norm.Replace('/', Path.DirectorySeparatorChar)));
            if (!candidate.StartsWith(assetsRoot, StringComparison.OrdinalIgnoreCase))
            {
                error = "Resolved folder escapes Assets/.";
                return false;
            }

            if (!allowCreate && !Directory.Exists(candidate))
            {
                error = $"Folder does not exist: {norm}";
                return false;
            }

            absDir = candidate;
            return true;
        }

        private static string ToProjectRelative(string fullPath)
        {
            string root = Path.GetFullPath(StellarFrameworkPathUtility.GetProjectRoot()).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string full = Path.GetFullPath(fullPath);
            if (full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                return full.Substring(root.Length + 1).Replace('\\', '/');
            }

            return full.Replace('\\', '/');
        }

        private static Dictionary<string, object> ErrorResult(string message)
        {
            return new Dictionary<string, object>
            {
                { "error", message }
            };
        }

        private static Dictionary<string, object> EmptySchema()
        {
            return new Dictionary<string, object>
            {
                { "type", "object" },
                { "properties", new Dictionary<string, object>() }
            };
        }

        private static Dictionary<string, object> ObjectSchema(Dictionary<string, object> properties, params string[] required)
        {
            var schema = new Dictionary<string, object>
            {
                { "type", "object" },
                { "properties", properties }
            };
            if (required != null && required.Length > 0)
            {
                schema["required"] = new List<object>(required);
            }

            return schema;
        }

        private static Dictionary<string, object> Prop(string type, string description)
        {
            return new Dictionary<string, object>
            {
                { "type", type },
                { "description", description }
            };
        }

        private static string GetArgString(Dictionary<string, object> args, string key, string fallback)
        {
            if (args != null && args.TryGetValue(key, out object val) && val != null)
            {
                return val.ToString();
            }

            return fallback;
        }

        private static int GetArgInt(Dictionary<string, object> args, string key, int fallback)
        {
            if (args != null && args.TryGetValue(key, out object val) && val != null)
            {
                if (val is long l) return (int)l;
                if (val is int i) return i;
                if (val is double d) return (int)d;
                if (int.TryParse(val.ToString(), out int parsed)) return parsed;
            }

            return fallback;
        }

        private static bool GetArgBool(Dictionary<string, object> args, string key, bool fallback)
        {
            if (args != null && args.TryGetValue(key, out object val) && val != null)
            {
                if (val is bool b) return b;
                if (bool.TryParse(val.ToString(), out bool parsed)) return parsed;
            }

            return fallback;
        }
    }
}
