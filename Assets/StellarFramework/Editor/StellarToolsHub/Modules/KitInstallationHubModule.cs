using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace StellarFramework.Editor.Modules
{
    /// <summary>
    /// 无依赖的安装状态页：通过已加载程序集呈现当前项目实际拥有的 Kit 与可选能力。
    /// </summary>
    [StellarTool("Kit 安装状态", "Start Here", 1)]
    public sealed class KitInstallationHubModule : ToolModule
    {
        private static readonly KitAssemblyInfo[] KnownKits =
        {
            new KitAssemblyInfo("ActionKit", "StellarFramework.ActionKit"),
            new KitAssemblyInfo("AudioKit.Core", "StellarFramework.AudioKit"),
            new KitAssemblyInfo("AudioKit.ResKitAdapter", "StellarFramework.AudioKit.ResKit", true),
            new KitAssemblyInfo("BindableKit", "StellarFramework.BindableKit"),
            new KitAssemblyInfo("ConfigKit.Core", "StellarFramework.ConfigKit.Core"),
            new KitAssemblyInfo("ConfigKit.NewtonsoftJson", "StellarFramework.ConfigKit.Json", true),
            new KitAssemblyInfo("ConfigKit.ResKitAdapter", "StellarFramework.ConfigKit.ResKit", true),
            new KitAssemblyInfo("EventKit", "StellarFramework.EventKit"),
            new KitAssemblyInfo("FSMKit", "StellarFramework.FSMKit"),
            new KitAssemblyInfo("HttpKit", "StellarFramework.HttpKit"),
            new KitAssemblyInfo("HttpKit.UGUI", "StellarFramework.HttpKit.UGUI", true),
            new KitAssemblyInfo("LocalizationKit.Core", "StellarFramework.LocalizationKit.Core"),
            new KitAssemblyInfo("LocalizationKit.UGUI", "StellarFramework.LocalizationKit.UnityUGUIAdapter", true),
            new KitAssemblyInfo("LocalizationKit.ResKitAdapter", "StellarFramework.LocalizationKit.ResKit", true),
            new KitAssemblyInfo("LocalizationKit.TMP", "StellarFramework.LocalizationKit.TMPAdapter", true),
            new KitAssemblyInfo("LogKit", "StellarFramework.LogKit"),
            new KitAssemblyInfo("PoolKit", "StellarFramework.PoolKit"),
            new KitAssemblyInfo("ResKit.Core", "StellarFramework.ResKit"),
            new KitAssemblyInfo("ResKit.Resources", "StellarFramework.ResKit.Resources", true),
            new KitAssemblyInfo("ResKit.AssetBundle", "StellarFramework.ResKit.AssetBundle", true),
            new KitAssemblyInfo("ResKit.Addressables", "StellarFramework.ResKit.Addressables", true),
            new KitAssemblyInfo("ResKit.YooAsset", "StellarFramework.ResKit.YooAsset", true),
            new KitAssemblyInfo("ResKit.ContentUpdate.YooAsset", "StellarFramework.ResKit.ContentUpdate.YooAsset", true),
            new KitAssemblyInfo("ResKit.CodeUpdate.HybridCLR", "StellarFramework.ResKit.CodeUpdate.HybridCLR"),
            new KitAssemblyInfo("SaveKit.Core", "StellarFramework.SaveKit.Core"),
            new KitAssemblyInfo("SaveKit.NewtonsoftJson", "StellarFramework.SaveKit.NewtonsoftJson", true),
            new KitAssemblyInfo("SettingsKit.Core", "StellarFramework.SettingsKit"),
            new KitAssemblyInfo("SettingsKit.UnityAdapters", "StellarFramework.SettingsKit.UnityAdapters", true),
            new KitAssemblyInfo("SettingsKit.AudioKitAdapter", "StellarFramework.SettingsKit.AudioKit", true),
            new KitAssemblyInfo("SingletonKit", "StellarFramework.SingletonKit"),
            new KitAssemblyInfo("TimeKit", "StellarFramework.TimeKit"),
            new KitAssemblyInfo("UIAdaptationKit.Core", "StellarFramework.UIAdaptationKit"),
            new KitAssemblyInfo("UIKit.Core", "StellarFramework.UIKit"),
            new KitAssemblyInfo("UIKit.ResKitAdapter", "StellarFramework.UIKit.ResKit", true)
        };

        public override string Description => L(
            "自动扫描当前已加载程序集，展示已导入 Kit 与可选 Adapter；不依赖任何具体 Kit。",
            "Automatically scans loaded assemblies to display installed Kits and optional Adapters; zero Kit dependencies.");

        public override void OnGUI()
        {
            HashSet<string> loadedAssemblies = new HashSet<string>(
                AppDomain.CurrentDomain.GetAssemblies().Select(assembly => assembly.GetName().Name),
                StringComparer.Ordinal);

            int installedCount = KnownKits.Count(info => loadedAssemblies.Contains(info.AssemblyName));
            EditorGUILayout.HelpBox(
                L("已识别 {0}/{1} 个 Kit / Adapter。此结果基于当前实际加载程序集，刷新或重新编译后会自动更新。",
                  "Detected {0}/{1} Kits / Adapters from currently loaded assemblies. Updates automatically after refresh or recompile.",
                  installedCount, KnownKits.Length),
                MessageType.Info);

            DrawUpmDependenciesSection();
            GUILayout.Space(10);
            DrawSection(L("核心 Kit", "Core Kits"), loadedAssemblies, false);
            GUILayout.Space(8);
            DrawSection(L("可选 Adapter 与能力", "Optional Adapters & Capabilities"), loadedAssemblies, true);

            GUILayout.Space(12);
            if (GUILayout.Button(L("重新扫描", "Rescan"), Window.PrimaryButtonStyle))
            {
                Window.Repaint();
            }
        }

        private void DrawUpmDependenciesSection()
        {
            EditorGUILayout.LabelField(
                L("UPM 第三方依赖（可选插件按需一键安装，安装后自动激活对应适配器）",
                  "UPM Third-Party Dependencies (Optional one-click install; activates matching adapters automatically)"),
                EditorStyles.boldLabel);
            if (UpmDependencyBootstrap.IsInstalling)
            {
                EditorGUILayout.HelpBox(
                    L("正在安装 {0}，请稍候...", "Installing {0}, please wait...", UpmDependencyBootstrap.ActiveInstallLabel),
                    MessageType.Info);
            }

            foreach (UpmDependencyBootstrap.OptionalUpmPackageSpec pkg in UpmDependencyBootstrap.ManagedPackages)
            {
                bool installed = UpmDependencyBootstrap.IsPackageInstalled(pkg.PackageId);
                using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.VerticalScope())
                    {
                        EditorGUILayout.LabelField(
                            installed ? $"✓  {pkg.DisplayName}" : $"○  {pkg.DisplayName}",
                            installed ? EditorStyles.boldLabel : EditorStyles.label);
                        EditorGUILayout.LabelField(pkg.Description, EditorStyles.wordWrappedMiniLabel);
                    }

                    using (new EditorGUI.DisabledScope(installed || UpmDependencyBootstrap.IsInstalling))
                    {
                        if (GUILayout.Button(installed ? L("已安装", "Installed") : L("一键安装", "Install"), GUILayout.Width(84), GUILayout.Height(26)))
                        {
                            UpmDependencyBootstrap.InstallPackage(pkg.DisplayName, pkg.InstallSpec, (_, __) => Window.Repaint());
                        }
                    }
                }
            }
        }

        private static void DrawSection(string title, HashSet<string> loadedAssemblies, bool adaptersOnly)
        {
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
            foreach (KitAssemblyInfo info in KnownKits.Where(item => item.IsAdapter == adaptersOnly))
            {
                bool installed = loadedAssemblies.Contains(info.AssemblyName);
                GUIContent content = new GUIContent(
                    installed ? $"✓  {info.DisplayName}" : $"○  {info.DisplayName}",
                    info.AssemblyName);
                EditorGUILayout.LabelField(content, installed ? EditorStyles.label : EditorStyles.miniLabel);
            }
        }

        private readonly struct KitAssemblyInfo
        {
            public readonly string DisplayName;
            public readonly string AssemblyName;
            public readonly bool IsAdapter;

            public KitAssemblyInfo(string displayName, string assemblyName, bool isAdapter = false)
            {
                DisplayName = displayName;
                AssemblyName = assemblyName;
                IsAdapter = isAdapter;
            }
        }
    }
}
