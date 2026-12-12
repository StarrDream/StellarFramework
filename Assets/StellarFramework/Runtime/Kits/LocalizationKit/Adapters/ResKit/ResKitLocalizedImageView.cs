using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using StellarFramework.Localization.UnityUGUI;
using StellarFramework.Res;
using UnityEngine;
using UnityEngine.UI;

namespace StellarFramework.Localization.ResKit
{
    /// <summary>
    /// 基于 ResKit 的热更友好型多语言图片组件（支持 YooAsset / Addressables / AssetBundle / Resources）。
    /// 支持两种路径模式：
    /// 1) 文本表映射模式（<c>_resolvePathFromTextTable = true</c>）：通过 Key 在 <see cref="LocalizationContext"/> 文本表中查出对应语言的图片资源路径；
    /// 2) 路径模板模式（<c>_resolvePathFromTextTable = false</c>）：按 <c>{locale}</c> 与 <c>{key}</c> 拼出路径并按 FallbackPolicy 顺序加载。
    /// 切换语言时使用独立 <see cref="ResScope"/> 先加载新图、原子替换后再释放旧图，避免闪烁与句柄泄漏，且通过版本号防止快速切语言引发乱序覆盖。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ResKitLocalizedImageView : MonoBehaviour
    {
        [SerializeField] private LocalizationContext _context;
        [SerializeField] private Image _target;
        [SerializeField] private string _key;
        [SerializeField] private bool _resolvePathFromTextTable = true;
        [SerializeField] private string _assetPathTemplate = "Assets/Art/Localized/{locale}/{key}";
        [SerializeField] private string _customLoaderKey;
        [SerializeField] private bool _setNativeSize;
        [SerializeField] private bool _autoResolveContext = true;

        private bool _isBound;
        private int _loadVersion;
        private ResScope _activeScope;
        private CancellationTokenSource _inflightCts;

        /// <summary>当前图片 Key。</summary>
        public string Key => _key ?? string.Empty;
        /// <summary>目标 UGUI Image。</summary>
        public Image Target => _target;
        /// <summary>当前绑定的 LocalizationContext。</summary>
        public LocalizationContext Context => _context;
        /// <summary>最近一次成功加载的资源路径。</summary>
        public string CurrentAssetPath { get; private set; } = string.Empty;

        private void OnEnable()
        {
            if (!Application.isPlaying) return;
            BindAndRefreshAsync().Forget();
        }

        private void OnDisable()
        {
            if (!Application.isPlaying) return;
            Unbind(releaseLoadedSprite: true);
        }

        private void OnDestroy()
        {
            Unbind(releaseLoadedSprite: true);
        }

        /// <summary>
        /// 配置组件参数。若当前已绑定则自动按新参数刷新。
        /// </summary>
        public void Configure(
            LocalizationContext context,
            Image target,
            string key,
            bool resolvePathFromTextTable = true,
            string assetPathTemplate = "Assets/Art/Localized/{locale}/{key}",
            string customLoaderKey = null,
            bool setNativeSize = false)
        {
            bool wasBound = _isBound;
            if (wasBound)
            {
                Unbind(releaseLoadedSprite: false);
            }

            _context = context;
            _target = target;
            _key = key;
            _resolvePathFromTextTable = resolvePathFromTextTable;
            _assetPathTemplate = string.IsNullOrWhiteSpace(assetPathTemplate)
                ? "Assets/Art/Localized/{locale}/{key}"
                : assetPathTemplate;
            _customLoaderKey = string.IsNullOrWhiteSpace(customLoaderKey) ? null : customLoaderKey.Trim();
            _setNativeSize = setNativeSize;

            if (wasBound && isActiveAndEnabled && Application.isPlaying)
            {
                BindAndRefreshAsync().Forget();
            }
        }

        /// <summary>绑定 LocaleChanged 并异步加载当前语言图片。</summary>
        public async UniTask<bool> BindAndRefreshAsync(CancellationToken cancellationToken = default)
        {
            if (_context == null && _autoResolveContext)
            {
                _context = GetComponentInParent<LocalizationContext>(true);
            }

            if (_context == null)
            {
                Debug.LogError("[ResKitLocalizedImageView] LocalizationContext is not assigned.", this);
                return false;
            }

            if (!_isBound)
            {
                _context.LocaleChanged += HandleLocaleChanged;
                _isBound = true;
            }

            return await RefreshAsync(cancellationToken);
        }

        /// <summary>解除监听、取消在途加载，并按需释放已持有的 ResScope。</summary>
        public void Unbind(bool releaseLoadedSprite = true)
        {
            _loadVersion++;
            CancelInflightLoad();

            if (_isBound)
            {
                if (_context != null)
                {
                    _context.LocaleChanged -= HandleLocaleChanged;
                }

                _isBound = false;
            }

            if (releaseLoadedSprite)
            {
                if (_target != null)
                {
                    _target.sprite = null;
                }

                DisposeActiveScope();
                CurrentAssetPath = string.Empty;
            }
        }

        /// <summary>切换图片 Key 并立即异步刷新。</summary>
        public UniTask<bool> SetKeyAsync(string key, CancellationToken cancellationToken = default)
        {
            _key = key;
            return RefreshAsync(cancellationToken);
        }

        /// <summary>按当前语言异步加载并原子替换 Sprite（新图就绪后再释放旧 ResScope）。</summary>
        public async UniTask<bool> RefreshAsync(CancellationToken cancellationToken = default)
        {
            if (_context == null && _autoResolveContext)
            {
                _context = GetComponentInParent<LocalizationContext>(true);
            }

            if (_context == null || _target == null || string.IsNullOrWhiteSpace(_key))
            {
                return false;
            }

            if (!_context.TryInitialize(out string initError))
            {
                Debug.LogError("[ResKitLocalizedImageView] " + initError, this);
                return false;
            }

            List<string> candidatePaths = BuildCandidatePaths();
            if (candidatePaths.Count == 0)
            {
                return false;
            }

            int requestVersion = ++_loadVersion;
            CancelInflightLoad();
            _inflightCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            CancellationToken token = _inflightCts.Token;

            ResScope nextScope = null;
            Sprite loadedSprite = null;
            string resolvedPath = null;

            try
            {
                for (int i = 0; i < candidatePaths.Count; i++)
                {
                    token.ThrowIfCancellationRequested();
                    string path = candidatePaths[i];
                    if (string.IsNullOrWhiteSpace(path))
                    {
                        continue;
                    }

                    ResScope attemptScope = CreateScope();
                    try
                    {
                        Sprite sprite = await attemptScope.LoadAsync<Sprite>(path, token);
                        if (sprite != null)
                        {
                            nextScope = attemptScope;
                            loadedSprite = sprite;
                            resolvedPath = path;
                            break;
                        }

                        attemptScope.Dispose();
                    }
                    catch
                    {
                        attemptScope.Dispose();
                        throw;
                    }
                }
            }
            catch (OperationCanceledException)
            {
                nextScope?.Dispose();
                return false;
            }
            catch (Exception ex)
            {
                nextScope?.Dispose();
                Debug.LogError($"[ResKitLocalizedImageView] Failed to load sprite for key '{_key}': {ex.Message}", this);
                return false;
            }

            if (loadedSprite == null || nextScope == null)
            {
                nextScope?.Dispose();
                return false;
            }

            // 版本过期或目标已销毁：丢弃本次旧结果，避免覆盖更新的语言
            if (requestVersion != _loadVersion || this == null || _target == null)
            {
                nextScope.Dispose();
                return false;
            }

            ResScope previousScope = _activeScope;
            _activeScope = nextScope;
            CurrentAssetPath = resolvedPath;
            _target.sprite = loadedSprite;
            if (_setNativeSize)
            {
                _target.SetNativeSize();
            }

            previousScope?.Dispose();
            return true;
        }

        private List<string> BuildCandidatePaths()
        {
            var result = new List<string>(4);
            string trimmedKey = _key.Trim();

            if (_resolvePathFromTextTable)
            {
                if (LocalizationKey.TryCreate(trimmedKey, out LocalizationKey locKey, out _))
                {
                    LocalizationLookupResult lookup = _context.Service.Lookup(locKey);
                    if (lookup.Success && !string.IsNullOrWhiteSpace(lookup.Value))
                    {
                        result.Add(lookup.Value.Trim());
                    }
                }

                return result;
            }

            string template = string.IsNullOrWhiteSpace(_assetPathTemplate)
                ? "Assets/Art/Localized/{locale}/{key}"
                : _assetPathTemplate;

            AddTemplatePath(result, template, _context.CurrentLocale, trimmedKey);
            LocalizationFallbackPolicy fallback = _context.Service.FallbackPolicy;
            if (fallback != null)
            {
                for (int i = 0; i < fallback.Count; i++)
                {
                    AddTemplatePath(result, template, fallback.GetLocale(i), trimmedKey);
                }
            }

            return result;
        }

        private static void AddTemplatePath(List<string> list, string template, LocaleId locale, string key)
        {
            if (!locale.IsValid)
            {
                return;
            }

            string path = template
                .Replace("{locale}", locale.Value)
                .Replace("{key}", key);
            if (!string.IsNullOrWhiteSpace(path) && !list.Contains(path))
            {
                list.Add(path);
            }
        }

        private ResScope CreateScope()
        {
            string owner = "Localization.ResKit." + name;
            return string.IsNullOrEmpty(_customLoaderKey)
                ? global::StellarFramework.Res.ResKit.CreateScope(owner)
                : global::StellarFramework.Res.ResKit.CreateCustomScope(_customLoaderKey, owner);
        }

        private void HandleLocaleChanged(object sender, LocalizationChangedEventArgs args)
        {
            RefreshAsync().Forget();
        }

        private void CancelInflightLoad()
        {
            CancellationTokenSource cts = _inflightCts;
            _inflightCts = null;
            if (cts != null)
            {
                cts.Cancel();
                cts.Dispose();
            }
        }

        private void DisposeActiveScope()
        {
            ResScope scope = _activeScope;
            _activeScope = null;
            scope?.Dispose();
        }
    }
}
