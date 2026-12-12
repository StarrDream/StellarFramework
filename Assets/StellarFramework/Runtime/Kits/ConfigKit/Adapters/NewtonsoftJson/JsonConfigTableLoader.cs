using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;

namespace StellarFramework
{
    /// <summary>
    /// 基于 <see cref="IConfigTextSource"/> + Newtonsoft.Json 的强类型配置表加载器。
    /// 支持将 JSON 数组文件直接反序列化为 <see cref="ConfigTable{TKey,TRow}"/>（兼容 Luban JSON 导出或常规配置数组），
    /// 并可无缝替换底层的 <see cref="IConfigTextSource"/> 以接入 ResKit / YooAsset / Addressables。
    /// </summary>
    public sealed class JsonConfigTableLoader : IConfigTableLoader
    {
        private readonly IConfigTextSource _textSource;
        private readonly Dictionary<string, Func<string, IConfigTable>> _parsers =
            new Dictionary<string, Func<string, IConfigTable>>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _relativePaths =
            new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>
        /// 创建 JSON 配表加载器。
        /// </summary>
        /// <param name="textSource">原始文本来源；传 null 时使用 <see cref="ConfigTextSources.Default"/>。</param>
        public JsonConfigTableLoader(IConfigTextSource textSource = null)
        {
            _textSource = textSource;
        }

        /// <summary>
        /// 注册一张 JSON 数组配置表的路径与主键提取规则。
        /// </summary>
        public JsonConfigTableLoader RegisterTable<TKey, TRow>(
            string tableId,
            string relativePath,
            Func<TRow, TKey> keySelector,
            IEqualityComparer<TKey> comparer = null)
        {
            if (string.IsNullOrWhiteSpace(tableId)) throw new ArgumentException("tableId cannot be empty.", nameof(tableId));
            if (string.IsNullOrWhiteSpace(relativePath)) throw new ArgumentException("relativePath cannot be empty.", nameof(relativePath));
            if (keySelector == null) throw new ArgumentNullException(nameof(keySelector));

            string id = tableId.Trim();
            _relativePaths[id] = relativePath.Trim();
            _parsers[id] = json =>
            {
                List<TRow> rows = JsonConvert.DeserializeObject<List<TRow>>(json) ?? new List<TRow>();
                return new ConfigTable<TKey, TRow>(id, rows, keySelector, comparer);
            };
            return this;
        }

        /// <inheritdoc />
        public async UniTask<TTable> LoadTableAsync<TTable>(string tableId, CancellationToken cancellationToken = default)
            where TTable : class, IConfigTable
        {
            string id = tableId?.Trim() ?? string.Empty;
            if (!_relativePaths.TryGetValue(id, out string relativePath) || !_parsers.TryGetValue(id, out var parser))
            {
                throw new KeyNotFoundException($"JsonConfigTableLoader has no registration for table '{id}'.");
            }

            IConfigTextSource source = _textSource ?? ConfigTextSources.Default;
            ConfigTextLoadResult result = await source.LoadAsync(relativePath, cancellationToken);
            if (!result.IsSuccess)
            {
                ConfigKitJsonDiagnostics.LogError(
                    $"[JsonConfigTableLoader] 加载配置表失败: TableId={id}, Path={relativePath}, Error={result.Error}");
                return null;
            }

            IConfigTable table = parser(result.Text);
            if (table is TTable typed)
            {
                return typed;
            }

            throw new InvalidCastException(
                $"Config table '{id}' parsed as '{table?.GetType().Name ?? "null"}', expected '{typeof(TTable).Name}'.");
        }
    }
}
