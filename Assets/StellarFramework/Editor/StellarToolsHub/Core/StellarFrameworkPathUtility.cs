using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace StellarFramework.Editor
{
    /// <summary>
    /// 统一解析 StellarFramework 在不同安装形态下的根目录与资源路径：
    /// 1) 源码仓 / .unitypackage 导入：Assets/StellarFramework
    /// 2) UPM Git URL / 本地包导入：Packages/com.starrdream.stellarframework（物理路径位于 Library/PackageCache/...）
    /// </summary>
    public static class StellarFrameworkPathUtility
    {
        public const string AssetsPrefix = "Assets/StellarFramework";
        public const string UpmPackageName = "com.starrdream.stellarframework";
        public const string UpmPrefix = "Packages/" + UpmPackageName;

        public static string GetProjectRoot(string overrideProjectRoot = null)
        {
            if (!string.IsNullOrWhiteSpace(overrideProjectRoot))
            {
                return Path.GetFullPath(overrideProjectRoot);
            }

            return Directory.GetParent(Application.dataPath)?.FullName ?? Application.dataPath;
        }

        /// <summary>
        /// 返回当前工程中 StellarFramework 的物理根目录（兼容 Assets/ 与 UPM PackageCache）。
        /// </summary>
        public static string GetFrameworkRootAbsolutePath(string overrideProjectRoot = null)
        {
            string projectRoot = GetProjectRoot(overrideProjectRoot);
            string assetsRoot = Path.Combine(projectRoot, "Assets", "StellarFramework");
            if (Directory.Exists(assetsRoot))
            {
                return assetsRoot;
            }

            if (string.IsNullOrWhiteSpace(overrideProjectRoot))
            {
                PackageInfo pkg = FindFrameworkPackageInfo();
                if (pkg != null && !string.IsNullOrEmpty(pkg.resolvedPath) && Directory.Exists(pkg.resolvedPath))
                {
                    return pkg.resolvedPath;
                }
            }

            string upmLocalRoot = Path.Combine(projectRoot, "Packages", UpmPackageName);
            if (Directory.Exists(upmLocalRoot))
            {
                return upmLocalRoot;
            }

            return assetsRoot;
        }

        /// <summary>
        /// 返回当前工程中可用于 AssetDatabase 的前缀（Assets/StellarFramework 或 Packages/com.starrdream.stellarframework）。
        /// </summary>
        public static string GetFrameworkAssetPrefix()
        {
            string assetsRoot = Path.Combine(GetProjectRoot(), "Assets", "StellarFramework");
            if (Directory.Exists(assetsRoot))
            {
                return AssetsPrefix;
            }

            PackageInfo pkg = FindFrameworkPackageInfo();
            if (pkg != null && !string.IsNullOrEmpty(pkg.assetPath))
            {
                return pkg.assetPath.Replace('\\', '/').TrimEnd('/');
            }

            return AssetsPrefix;
        }

        /// <summary>
        /// 将以 "Assets/StellarFramework/..." 开头的逻辑资源路径映射到当前安装形态下的真实 AssetDatabase 路径。
        /// </summary>
        public static string ResolveAssetPath(string logicalAssetPath)
        {
            if (string.IsNullOrWhiteSpace(logicalAssetPath))
            {
                return string.Empty;
            }

            string normalized = logicalAssetPath.Replace('\\', '/');
            if (TryStripFrameworkPrefix(normalized, out string relativeInsideFramework))
            {
                string prefix = GetFrameworkAssetPrefix();
                return string.IsNullOrEmpty(relativeInsideFramework)
                    ? prefix
                    : $"{prefix}/{relativeInsideFramework}";
            }

            return normalized;
        }

        /// <summary>
        /// 将逻辑路径（支持 "Assets/StellarFramework/..."、"Packages/com.starrdream.stellarframework/..." 或工程相对路径）
        /// 解析为磁盘上的真实绝对路径。
        /// </summary>
        public static string ResolveAbsolutePath(string logicalPath, string overrideProjectRoot = null)
        {
            if (string.IsNullOrWhiteSpace(logicalPath))
            {
                return string.Empty;
            }

            string normalized = logicalPath.Replace('\\', '/');
            if (TryStripFrameworkPrefix(normalized, out string relativeInsideFramework))
            {
                string frameworkRoot = GetFrameworkRootAbsolutePath(overrideProjectRoot);
                return string.IsNullOrEmpty(relativeInsideFramework)
                    ? frameworkRoot
                    : Path.Combine(frameworkRoot, relativeInsideFramework.Replace('/', Path.DirectorySeparatorChar));
            }

            string projectRoot = GetProjectRoot(overrideProjectRoot);
            return Path.Combine(projectRoot, normalized.Replace('/', Path.DirectorySeparatorChar));
        }

        private static bool TryStripFrameworkPrefix(string normalizedPath, out string relativeInsideFramework)
        {
            if (string.Equals(normalizedPath, AssetsPrefix, StringComparison.OrdinalIgnoreCase))
            {
                relativeInsideFramework = string.Empty;
                return true;
            }

            if (normalizedPath.StartsWith(AssetsPrefix + "/", StringComparison.OrdinalIgnoreCase))
            {
                relativeInsideFramework = normalizedPath.Substring(AssetsPrefix.Length + 1);
                return true;
            }

            if (string.Equals(normalizedPath, UpmPrefix, StringComparison.OrdinalIgnoreCase))
            {
                relativeInsideFramework = string.Empty;
                return true;
            }

            if (normalizedPath.StartsWith(UpmPrefix + "/", StringComparison.OrdinalIgnoreCase))
            {
                relativeInsideFramework = normalizedPath.Substring(UpmPrefix.Length + 1);
                return true;
            }

            relativeInsideFramework = null;
            return false;
        }

        private static PackageInfo FindFrameworkPackageInfo()
        {
            try
            {
                PackageInfo byAssembly = PackageInfo.FindForAssembly(typeof(StellarFrameworkPathUtility).Assembly);
                if (byAssembly != null)
                {
                    return byAssembly;
                }
            }
            catch
            {
                // Ignore early domain-reload probe errors.
            }

            try
            {
                return PackageInfo.FindForAssetPath(UpmPrefix);
            }
            catch
            {
                return null;
            }
        }
    }
}
