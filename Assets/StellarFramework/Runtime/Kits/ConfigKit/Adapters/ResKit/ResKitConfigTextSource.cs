using System;
using System.IO;
using System.Text;
using System.Threading;
using Cysharp.Threading.Tasks;
using StellarFramework.Res;
using UnityEngine;

namespace StellarFramework
{
    /// <summary>
    /// 基于 ResKit 的配置文本源（支持 Resources / AssetBundle / Addressables / YooAsset 及任意自定义后端）。
    /// 每次加载使用独立短生命周期 <see cref="ResScope"/> 读取 <see cref="TextAsset"/> 后立即释放句柄，
    /// 既避免原始文本资源常驻内存，也保证热更新后执行 <see cref="ConfigTables.ReloadAllAsync"/> 时可读取到最新包内配置。
    /// </summary>
    public sealed class ResKitConfigTextSource : IConfigTextSource
    {
        private readonly string _customLoaderKey;
        private readonly string _ownerName;
        private readonly Func<string, string> _pathResolver;
        private readonly bool _preferPersistentOverride;

        /// <summary>
        /// 创建基于 ResKit 的配置文本源。
        /// </summary>
        /// <param name="customLoaderKey">
        /// 指定 ResKit 自定义后端 Key（如 "YooAsset"、"Addressables"）；为 null/空时使用当前默认后端。
        /// </param>
        /// <param name="pathResolver">
        /// 可选路径映射函数（例如将 "Tables/Items.json" 映射为 "Assets/GameRes/Configs/Tables/Items.json"）。
        /// </param>
        /// <param name="preferPersistentOverride">
        /// 为 true 时优先读取 Application.persistentDataPath 下的同名覆盖文件（适合后台下发热修 JSON），不存在时回退 ResKit。
        /// </param>
        /// <param name="ownerName">诊断归属名称，默认为 "ConfigKit.ResKit"。</param>
        public ResKitConfigTextSource(
            string customLoaderKey = null,
            Func<string, string> pathResolver = null,
            bool preferPersistentOverride = false,
            string ownerName = "ConfigKit.ResKit")
        {
            _customLoaderKey = string.IsNullOrWhiteSpace(customLoaderKey) ? null : customLoaderKey.Trim();
            _pathResolver = pathResolver;
            _preferPersistentOverride = preferPersistentOverride;
            _ownerName = string.IsNullOrWhiteSpace(ownerName) ? "ConfigKit.ResKit" : ownerName.Trim();
        }

        /// <summary>
        /// 一行安装为 <see cref="ConfigTextSources.Default"/> 默认文本源。
        /// </summary>
        public static ResKitConfigTextSource InstallAsDefault(
            string customLoaderKey = null,
            Func<string, string> pathResolver = null,
            bool preferPersistentOverride = false,
            string ownerName = "ConfigKit.ResKit")
        {
            var source = new ResKitConfigTextSource(customLoaderKey, pathResolver, preferPersistentOverride, ownerName);
            ConfigTextSources.ConfigureDefault(source);
            return source;
        }

        /// <inheritdoc />
        public async UniTask<ConfigTextLoadResult> LoadAsync(
            string relativePath,
            CancellationToken cancellationToken = default)
        {
            string normalizedPath = ConfigPathUtility.NormalizeRelativePath(relativePath);
            if (string.IsNullOrEmpty(normalizedPath))
            {
                return new ConfigTextLoadResult(null, false, "relativePath is empty.");
            }

            if (_preferPersistentOverride)
            {
                string persistentPath = ConfigPathUtility.GetPersistentPath(normalizedPath);
                if (File.Exists(persistentPath))
                {
                    try
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        string overrideText = File.ReadAllText(persistentPath, Encoding.UTF8);
                        return new ConfigTextLoadResult(StripBom(overrideText), isUserSave: true);
                    }
                    catch (OperationCanceledException)
                    {
                        return new ConfigTextLoadResult(null, true, "Loading was cancelled.");
                    }
                    catch (Exception ex)
                    {
                        return new ConfigTextLoadResult(null, true, ex.Message);
                    }
                }
            }

            string assetKey = _pathResolver != null ? _pathResolver(normalizedPath) : normalizedPath;
            if (string.IsNullOrWhiteSpace(assetKey))
            {
                return new ConfigTextLoadResult(null, false, $"Resolved asset key is empty for '{normalizedPath}'.");
            }

            ResScope scope = null;
            try
            {
                scope = string.IsNullOrEmpty(_customLoaderKey)
                    ? ResKit.CreateScope(_ownerName)
                    : ResKit.CreateCustomScope(_customLoaderKey, _ownerName);

                TextAsset textAsset = await scope.LoadAsync<TextAsset>(assetKey, cancellationToken);
                if (textAsset == null)
                {
                    return new ConfigTextLoadResult(
                        null,
                        false,
                        $"ResKit failed to load TextAsset at '{assetKey}' (Loader='{scope.LoaderKey}').");
                }

                string text = StripBom(textAsset.text);
                if (string.IsNullOrEmpty(text))
                {
                    return new ConfigTextLoadResult(
                        null,
                        false,
                        $"TextAsset at '{assetKey}' is empty.");
                }

                return new ConfigTextLoadResult(text, isUserSave: false);
            }
            catch (OperationCanceledException)
            {
                return new ConfigTextLoadResult(null, false, "Loading was cancelled.");
            }
            catch (Exception ex)
            {
                return new ConfigTextLoadResult(null, false, ex.Message);
            }
            finally
            {
                scope?.Dispose();
            }
        }

        private static string StripBom(string text)
        {
            if (!string.IsNullOrEmpty(text) && text[0] == '\ufeff')
            {
                return text.Substring(1);
            }

            return text;
        }
    }
}
