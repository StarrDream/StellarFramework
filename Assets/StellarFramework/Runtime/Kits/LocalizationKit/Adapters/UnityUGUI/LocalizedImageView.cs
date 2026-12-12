using UnityEngine;
using UnityEngine.UI;

namespace StellarFramework.Localization.UnityUGUI
{
    /// <summary>
    /// 把多语言图片目录（<see cref="LocalizationSpriteCatalogAsset"/>）绑定到 UGUI Image。
    /// 随 <see cref="LocalizationContext.LocaleChanged"/> 自动切换 Sprite，不依赖 ResKit。
    /// 若项目需要将多语言图片打进 YooAsset / Addressables 热更包并按需动态加载，请使用 ResKit 适配器中的 ResKitLocalizedImageView。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LocalizedImageView : MonoBehaviour
    {
        [SerializeField] private LocalizationContext _context;
        [SerializeField] private LocalizationSpriteCatalogAsset _spriteCatalog;
        [SerializeField] private Image _target;
        [SerializeField] private string _key;
        [SerializeField] private bool _setNativeSize;
        [SerializeField] private bool _autoResolveContext = true;

        private bool _isBound;

        /// <summary>当前图片 Key。</summary>
        public string Key => _key ?? string.Empty;
        /// <summary>目标 UGUI Image。</summary>
        public Image Target => _target;
        /// <summary>使用的 LocalizationContext。</summary>
        public LocalizationContext Context => _context;
        /// <summary>使用的多语言图片目录。</summary>
        public LocalizationSpriteCatalogAsset SpriteCatalog => _spriteCatalog;
        /// <summary>切换图片后是否调用 Image.SetNativeSize()。</summary>
        public bool SetNativeSize => _setNativeSize;

        private void OnEnable()
        {
            if (!Application.isPlaying) return;
            if (!Bind(out string error))
                Debug.LogError("[LocalizedImageView] " + error, this);
        }

        private void OnDisable()
        {
            if (!Application.isPlaying) return;
            Unbind();
        }

        /// <summary>
        /// 重新配置 Context、SpriteCatalog、Image 与 Key。
        /// </summary>
        public void Configure(
            LocalizationContext context,
            LocalizationSpriteCatalogAsset spriteCatalog,
            Image target,
            string key,
            bool setNativeSize = false)
        {
            bool rebind = _isBound;
            if (rebind) Unbind();

            _context = context;
            _spriteCatalog = spriteCatalog;
            _target = target;
            _key = key;
            _setNativeSize = setNativeSize;

            if (rebind && !Bind(out string error))
                Debug.LogError("[LocalizedImageView] " + error, this);
        }

        /// <summary>立即刷新图片并订阅 LocaleChanged。重复调用不会重复订阅。</summary>
        public bool Bind(out string error)
        {
            if (_isBound)
                return Refresh(out error);

            if (!Refresh(out error))
                return false;

            _context.LocaleChanged += HandleLocaleChanged;
            _isBound = true;
            return true;
        }

        /// <summary>解除 LocaleChanged 订阅。</summary>
        public void Unbind()
        {
            if (!_isBound) return;
            if (_context != null)
                _context.LocaleChanged -= HandleLocaleChanged;
            _isBound = false;
        }

        /// <summary>替换图片 Key 并立即刷新。</summary>
        public bool SetKey(string key, out string error)
        {
            _key = key;
            return Refresh(out error);
        }

        /// <summary>按当前 Locale 与 FallbackPolicy 刷新 Image.sprite。</summary>
        public bool Refresh(out string error)
        {
            if (_context == null && _autoResolveContext)
            {
                _context = GetComponentInParent<LocalizationContext>(true);
            }

            if (_context == null)
            {
                error = "LocalizationContext is not assigned.";
                return false;
            }

            if (_spriteCatalog == null)
            {
                error = "LocalizationSpriteCatalogAsset is not assigned.";
                return false;
            }

            if (_target == null)
            {
                error = "UGUI Image target is not assigned.";
                return false;
            }

            if (!_context.TryInitialize(out error))
                return false;

            if (string.IsNullOrWhiteSpace(_key))
            {
                error = "Localization sprite key is empty.";
                return false;
            }

            if (!_spriteCatalog.TryResolve(
                    _context.CurrentLocale,
                    _context.Service.FallbackPolicy,
                    _key,
                    out Sprite sprite,
                    out _))
            {
                error = $"Sprite lookup failed for locale '{_context.CurrentLocale}' and key '{_key}'.";
                return false;
            }

            _target.sprite = sprite;
            if (_setNativeSize)
            {
                _target.SetNativeSize();
            }

            error = null;
            return true;
        }

        private void HandleLocaleChanged(object sender, LocalizationChangedEventArgs args)
        {
            if (!Refresh(out string error))
                Debug.LogError("[LocalizedImageView] " + error, this);
        }
    }
}
