using System;
using System.Collections.Generic;
using UnityEngine;

namespace StellarFramework.Localization.UnityUGUI
{
    /// <summary>
    /// 聚合多语言图片表，按 CurrentLocale + FallbackPolicy 顺序查找对应 Sprite。
    /// </summary>
    [CreateAssetMenu(
        fileName = "LocalizationSpriteCatalog",
        menuName = "Stellar Framework/Localization/Sprite Catalog")]
    public sealed class LocalizationSpriteCatalogAsset : ScriptableObject
    {
        [SerializeField] private LocalizationSpriteTableAsset[] _tables =
            Array.Empty<LocalizationSpriteTableAsset>();

        private Dictionary<LocaleId, LocalizationSpriteTableAsset> _tableByLocale;

        /// <summary>所有语言图片表。</summary>
        public IReadOnlyList<LocalizationSpriteTableAsset> Tables => _tables;

        /// <summary>代码式配置多语言图片目录。</summary>
        public void Configure(LocalizationSpriteTableAsset[] tables)
        {
            _tables = tables ?? Array.Empty<LocalizationSpriteTableAsset>();
            _tableByLocale = null;
        }

        /// <summary>
        /// 按请求 Locale 及回退策略查找 Sprite。
        /// </summary>
        public bool TryResolve(
            LocaleId requestedLocale,
            LocalizationFallbackPolicy fallbackPolicy,
            string key,
            out Sprite sprite,
            out LocaleId resolvedLocale)
        {
            sprite = null;
            resolvedLocale = default;

            if (!requestedLocale.IsValid || string.IsNullOrWhiteSpace(key))
            {
                return false;
            }

            EnsureIndex();
            string trimmedKey = key.Trim();

            if (_tableByLocale.TryGetValue(requestedLocale, out LocalizationSpriteTableAsset primary) &&
                primary != null &&
                primary.TryGetSprite(trimmedKey, out sprite))
            {
                resolvedLocale = requestedLocale;
                return true;
            }

            if (fallbackPolicy != null)
            {
                for (int i = 0; i < fallbackPolicy.Count; i++)
                {
                    LocaleId fallback = fallbackPolicy.GetLocale(i);
                    if (_tableByLocale.TryGetValue(fallback, out LocalizationSpriteTableAsset fbTable) &&
                        fbTable != null &&
                        fbTable.TryGetSprite(trimmedKey, out sprite))
                    {
                        resolvedLocale = fallback;
                        return true;
                    }
                }
            }

            return false;
        }

        private void EnsureIndex()
        {
            if (_tableByLocale != null)
            {
                return;
            }

            _tableByLocale = new Dictionary<LocaleId, LocalizationSpriteTableAsset>();
            if (_tables == null)
            {
                return;
            }

            for (int i = 0; i < _tables.Length; i++)
            {
                LocalizationSpriteTableAsset table = _tables[i];
                if (table == null)
                {
                    continue;
                }

                if (LocaleId.TryCreate(table.Locale, out LocaleId localeId, out _))
                {
                    _tableByLocale[localeId] = table;
                }
            }
        }
    }
}
