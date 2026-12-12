using System;
using System.IO;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

namespace StellarFramework.Editor
{
    /// <summary>
    /// 零依赖 UPM 依赖引导器（位于零外部引用的 StellarFramework.ToolsHub.Editor 程序集中）。
    /// 当开发者通过 UPM 一行 Git URL 将 StellarFramework 导入全新空工程时：
    /// 1) 依赖 UniTask/YooAsset/HybridCLR/TMP 的程序集由 versionDefines + defineConstraints 自动门控，首次导入零编译报错；
    /// 2) 本类在 [InitializeOnLoad] 自动检测并安装核心 Git 依赖 UniTask；
    /// 3) 可选依赖（YooAsset / HybridCLR / Addressables）可在 ToolsHub -> Kit 安装状态 中一键按需安装并自动激活对应适配器。
    /// </summary>
    [InitializeOnLoad]
    public static class UpmDependencyBootstrap
    {
        public readonly struct OptionalUpmPackageSpec
        {
            public readonly string DisplayName;
            public readonly string PackageId;
            public readonly string InstallSpec;
            public readonly string Description;
            public readonly bool IsCoreRequired;

            public OptionalUpmPackageSpec(
                string displayName,
                string packageId,
                string installSpec,
                string description,
                bool isCoreRequired = false)
            {
                DisplayName = displayName;
                PackageId = packageId;
                InstallSpec = installSpec;
                Description = description;
                IsCoreRequired = isCoreRequired;
            }
        }

        public const string UniTaskPackageId = "com.cysharp.unitask";
        public const string UniTaskInstallSpec =
            "https://github.com/Cysharp/UniTask.git?path=src/UniTask/Assets/Plugins/UniTask#e5acc106ee196bc5a32fb14cdf2987b0f96d11e0";

        public static readonly OptionalUpmPackageSpec[] ManagedPackages =
        {
            new OptionalUpmPackageSpec(
                "UniTask (核心异步必需)",
                UniTaskPackageId,
                UniTaskInstallSpec,
                "ResKit / UIKit / HttpKit / ConfigKit / SaveKit / AudioKit 的核心零 GC 异步依赖（首次导入自动安装）。",
                isCoreRequired: true),
            new OptionalUpmPackageSpec(
                "YooAsset 2.3.19 (可选资源热更)",
                "com.tuyoogame.yooasset",
                "https://github.com/tuyoogame/YooAsset.git?path=Assets/YooAsset#2.3.19",
                "安装后自动激活 ResKit.YooAsset、ContentUpdate.YooAsset 与 ToolsHub YooAsset 构建页。"),
            new OptionalUpmPackageSpec(
                "HybridCLR (可选 C# 代码热更)",
                "com.code-philosophy.hybridclr",
                "https://github.com/focus-creative-games/hybridclr_unity.git#4feac30cb2e105992986c737f7f54992b8300e1a",
                "安装后自动激活 HYBRIDCLR_ENABLE 与 ToolsHub 热更发布器 HybridCLR 构筑适配器。"),
            new OptionalUpmPackageSpec(
                "Addressables 1.22.3 (可选 AA 后端)",
                "com.unity.addressables",
                "com.unity.addressables@1.22.3",
                "安装后自动激活 ResKit.Addressables 后端与 ToolsHub Addressables 管理页。")
        };

        private const string AutoInstallSessionKey = "StellarFramework.UpmBootstrap.UniTaskAttempted";
        private static AddRequest _activeRequest;
        private static string _activePackageLabel;
        private static Action<bool, string> _activeCallback;

        public static bool IsInstalling => _activeRequest != null;
        public static string ActiveInstallLabel => _activePackageLabel ?? string.Empty;

        static UpmDependencyBootstrap()
        {
            if (Application.isBatchMode)
            {
                return;
            }

            EditorApplication.delayCall += TryAutoInstallCoreUniTask;
        }

        private static void TryAutoInstallCoreUniTask()
        {
            if (IsPackageInstalled(UniTaskPackageId))
            {
                return;
            }

            if (SessionState.GetBool(AutoInstallSessionKey, false))
            {
                return;
            }

            SessionState.SetBool(AutoInstallSessionKey, true);
            Debug.Log("[StellarFramework] 检测到核心依赖 UniTask 尚未安装，正在通过 UPM 自动安装，请稍候...");
            InstallPackage("UniTask", UniTaskInstallSpec, (ok, message) =>
            {
                if (ok)
                {
                    Debug.Log("[StellarFramework] 核心依赖 UniTask 安装完成，框架全部核心程序集将自动编译激活。");
                }
                else
                {
                    Debug.LogWarning(
                        $"[StellarFramework] 自动安装 UniTask 失败（请确认系统已安装 Git 并可访问 GitHub）：{message}\n" +
                        "你也可以在 Package Manager 手动添加或打开 StellarFramework -> Tools Hub -> Kit 安装状态 重试。");
                }
            });
        }

        /// <summary>
        /// 同时检查 Packages/manifest.json、Packages/packages-lock.json 与 PackageInfo，准确识别直接依赖与传递依赖。
        /// </summary>
        public static bool IsPackageInstalled(string packageId)
        {
            if (string.IsNullOrWhiteSpace(packageId))
            {
                return false;
            }

            string token = $"\"{packageId}\"";
            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName ?? Application.dataPath;

            string manifestPath = Path.Combine(projectRoot, "Packages", "manifest.json");
            if (File.Exists(manifestPath) &&
                File.ReadAllText(manifestPath).IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            string lockPath = Path.Combine(projectRoot, "Packages", "packages-lock.json");
            if (File.Exists(lockPath) &&
                File.ReadAllText(lockPath).IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            try
            {
                var info = UnityEditor.PackageManager.PackageInfo.FindForAssetPath($"Packages/{packageId}");
                if (info != null)
                {
                    return true;
                }
            }
            catch
            {
                // Ignore PackageInfo probe errors during early domain reload.
            }

            return false;
        }

        /// <summary>
        /// 异步安装指定 UPM 包（支持 Git URL 或 Unity Registry 包名@版本）。
        /// </summary>
        public static bool InstallPackage(string displayName, string installSpec, Action<bool, string> onCompleted = null)
        {
            if (_activeRequest != null)
            {
                Debug.LogWarning($"[StellarFramework] 正在安装 {_activePackageLabel}，请等待当前安装完成后再操作。");
                return false;
            }

            if (string.IsNullOrWhiteSpace(installSpec))
            {
                onCompleted?.Invoke(false, "Install spec is empty.");
                return false;
            }

            _activePackageLabel = string.IsNullOrWhiteSpace(displayName) ? installSpec : displayName;
            _activeCallback = onCompleted;
            _activeRequest = Client.Add(installSpec);
            EditorApplication.update += PollActiveRequest;
            return true;
        }

        private static void PollActiveRequest()
        {
            if (_activeRequest == null)
            {
                EditorUtility.ClearProgressBar();
                EditorApplication.update -= PollActiveRequest;
                return;
            }

            if (!_activeRequest.IsCompleted)
            {
                EditorUtility.DisplayProgressBar(
                    "StellarFramework UPM 依赖安装",
                    $"正在通过 Package Manager 安装 {_activePackageLabel}...",
                    0.55f);
                return;
            }

            AddRequest finished = _activeRequest;
            string label = _activePackageLabel;
            Action<bool, string> callback = _activeCallback;

            _activeRequest = null;
            _activePackageLabel = null;
            _activeCallback = null;
            EditorUtility.ClearProgressBar();
            EditorApplication.update -= PollActiveRequest;

            if (finished.Status == StatusCode.Success)
            {
                string msg = $"已成功安装 {label} ({finished.Result?.version ?? "ok"})";
                Debug.Log($"[StellarFramework] {msg}");
                callback?.Invoke(true, msg);
            }
            else
            {
                string err = finished.Error?.message ?? finished.Status.ToString();
                Debug.LogError($"[StellarFramework] 安装 {label} 失败: {err}");
                callback?.Invoke(false, err);
            }
        }
    }
}
