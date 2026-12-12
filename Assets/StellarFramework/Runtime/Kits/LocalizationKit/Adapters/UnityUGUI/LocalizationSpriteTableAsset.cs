using System;
using System.Collections.Generic;
using UnityEngine;

namespace StellarFramework.Localization.UnityUGUI
{
    /// <summary>
    /// 单个本地化图片条目（Key -> Sprite）。
    /// </summary>
    [Serializable]
    public sealed class LocalizationSpriteAuthoringEntry
    {
        [SerializeField] private string _key;
        [SerializeField] private Sprite _sprite;

        public string Key => _key ?? string.Empty;
        public Sprite Sprite => _sprite;

        public LocalizationSpriteAuthoringEntry()
        {
        }

        public LocalizationSpriteAuthoringEntry(string key, Sprite sprite)
        {
            _key = key;
            _sprite = sprite;
        }
    }

    /// <summary>
    /// 单个 Locale 的本地化图片资产表。
    /// 不依赖 ResKit，适合随包内置或较小体量的多语言 UI 图片映射。
    /// </summary>
    [CreateAssetMenu(
        fileName = "LocalizationSpriteTable",
        menuName = "Stellar Framework/Localization/Sprite Table")]
    public sealed class LocalizationSpriteTableAsset : ScriptableObject
    {
        [SerializeField] private string _locale = "zh-CN";
        [SerializeField] private LocalizationSpriteAuthoringEntry[] _entries =
            Array.Empty<LocalizationSpriteAuthoringEntry>();

        private Dictionary<string, Sprite> _cache;

        /// <summary>Authoring Locale 字符串。</summary>
        public string Locale => _locale ?? string.Empty;
        /// <summary>Authoring 条目只读视图。</summary>
        public IReadOnlyList<LocalizationSpriteAuthoringEntry> Entries => _entries;

        /// <summary>代码式配置图片表（主要用于测试、生成器与工具链）。</summary>
        public void Configure(string locale, LocalizationSpriteAuthoringEntry[] entries)
        {
            _locale = locale;
            _entries = entries ?? Array.Empty<LocalizationSpriteAuthoringEntry>();
            _cache = null;
        }

        /// <summary>按 Key 查找 Sprite。</summary>
        public bool TryGetSprite(string key, out Sprite sprite)
        {
            sprite = null;
            if (string.IsNullOrWhiteSpace(key))
            {
                return false;
            }

            EnsureCache();
            return _cache.TryGetValue(key.Trim(), out sprite) && sprite != null;
        }

        private void EnsureCache()
        {
            if (_cache != null)
            {
                return;
            }

            _cache = new Dictionary<string, Sprite>(StringComparer.Ordinal);
            if (_entries == null)
            {
                return;
            }

            for (int i = 0; i < _entries.Length; i++)
            {
                LocalizationSpriteAuthoringEntry entry = _entries[i];
                if (entry == null || string.IsNullOrWhiteSpace(entry.Key) || entry.Sprite == null)
                {
                    continue;
                }

                _cache[entry.Key.Trim()] = entry.Sprite;
            }
        }
    }
}
