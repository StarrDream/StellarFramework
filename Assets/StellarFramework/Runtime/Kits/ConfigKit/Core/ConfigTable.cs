using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace StellarFramework
{
    /// <summary>
    /// 强类型配置表契约。
    /// 可由 <see cref="ConfigTable{TKey,TRow}"/>、Luban 导出表或项目自定义表类型实现。
    /// </summary>
    public interface IConfigTable
    {
        /// <summary>表的稳定标识（例如 "ItemTable"、"MonsterConfig"）。</summary>
        string TableId { get; }

        /// <summary>表中记录总数。</summary>
        int Count { get; }
    }

    /// <summary>
    /// 只读强类型主键索引配置表。
    /// 构建时自动校验重复主键，构建完成后对外只暴露只读视图，适合作为游戏数值表的运行期事实来源。
    /// </summary>
    /// <typeparam name="TKey">主键类型（如 int、string）。</typeparam>
    /// <typeparam name="TRow">强类型配置行 DTO。</typeparam>
    public sealed class ConfigTable<TKey, TRow> : IConfigTable
    {
        private readonly List<TRow> _rows;
        private readonly Dictionary<TKey, TRow> _byKey;

        /// <inheritdoc />
        public string TableId { get; }

        /// <inheritdoc />
        public int Count => _rows.Count;

        /// <summary>按原始顺序排列的只读行集合。</summary>
        public IReadOnlyList<TRow> Rows => _rows;

        /// <summary>主键到配置行的只读字典视图。</summary>
        public IReadOnlyDictionary<TKey, TRow> Map => _byKey;

        /// <summary>
        /// 从行集合构建主键索引表。遇到重复主键时立即抛出 <see cref="InvalidOperationException"/>（Fail-Fast）。
        /// </summary>
        public ConfigTable(string tableId, IEnumerable<TRow> rows, Func<TRow, TKey> keySelector,
            IEqualityComparer<TKey> comparer = null)
        {
            if (string.IsNullOrWhiteSpace(tableId))
            {
                throw new ArgumentException("tableId cannot be empty.", nameof(tableId));
            }

            if (keySelector == null)
            {
                throw new ArgumentNullException(nameof(keySelector));
            }

            TableId = tableId.Trim();
            _rows = new List<TRow>();
            _byKey = new Dictionary<TKey, TRow>(comparer ?? EqualityComparer<TKey>.Default);

            if (rows == null)
            {
                return;
            }

            foreach (TRow row in rows)
            {
                if (row == null)
                {
                    throw new InvalidOperationException($"ConfigTable '{TableId}' contains a null row.");
                }

                TKey key = keySelector(row);
                if (_byKey.ContainsKey(key))
                {
                    throw new InvalidOperationException(
                        $"ConfigTable '{TableId}' contains duplicate key '{key}'.");
                }

                _rows.Add(row);
                _byKey.Add(key, row);
            }
        }

        /// <summary>尝试按主键读取配置行。</summary>
        public bool TryGet(TKey key, out TRow row)
        {
            return _byKey.TryGetValue(key, out row);
        }

        /// <summary>按主键读取必存在配置行；缺失时抛出 <see cref="KeyNotFoundException"/>。</summary>
        public TRow GetRequired(TKey key)
        {
            if (_byKey.TryGetValue(key, out TRow row))
            {
                return row;
            }

            throw new KeyNotFoundException($"ConfigTable '{TableId}' does not contain key '{key}'.");
        }

        /// <summary>判断是否包含指定主键。</summary>
        public bool ContainsKey(TKey key)
        {
            return _byKey.ContainsKey(key);
        }
    }

    /// <summary>
    /// 强类型配置表加载器契约。
    /// 项目可实现此接口对接 Luban、ResKit、Addressables、YooAsset 或 ScriptableObject 表资产。
    /// </summary>
    public interface IConfigTableLoader
    {
        /// <summary>异步加载指定标识的强类型配置表。</summary>
        UniTask<TTable> LoadTableAsync<TTable>(string tableId, CancellationToken cancellationToken = default)
            where TTable : class, IConfigTable;
    }

    /// <summary>
    /// 可独立实例化的强类型配置表注册与热重载容器。
    /// 支持并发加载合并、原子热重载（加载失败保留旧表不变）及表变更通知。
    /// </summary>
    public sealed class ConfigTableRegistry
    {
        private readonly Dictionary<string, IConfigTable> _tables =
            new Dictionary<string, IConfigTable>(StringComparer.Ordinal);

        private readonly Dictionary<string, Func<CancellationToken, UniTask<IConfigTable>>> _reloaders =
            new Dictionary<string, Func<CancellationToken, UniTask<IConfigTable>>>(StringComparer.Ordinal);

        private IConfigTableLoader _loader;

        /// <summary>某张表通过 <see cref="ReloadAsync{TTable}"/> 或 <see cref="ReloadAllAsync"/> 热重载成功后触发。</summary>
        public event Action<string, IConfigTable> TableReloaded;

        /// <summary>当前已加载的表数量。</summary>
        public int Count => _tables.Count;

        /// <summary>配置表加载器。</summary>
        public void ConfigureLoader(IConfigTableLoader loader)
        {
            _loader = loader;
        }

        /// <summary>手动注册一张已构建好的配置表（适合测试或 ScriptableObject 直接注入）。</summary>
        public void Register<TTable>(TTable table) where TTable : class, IConfigTable
        {
            if (table == null)
            {
                throw new ArgumentNullException(nameof(table));
            }

            _tables[table.TableId] = table;
        }

        /// <summary>加载并缓存指定配置表；若已缓存则直接返回。</summary>
        public async UniTask<TTable> LoadAsync<TTable>(string tableId, CancellationToken cancellationToken = default)
            where TTable : class, IConfigTable
        {
            string normalizedId = NormalizeTableId(tableId);
            if (_tables.TryGetValue(normalizedId, out IConfigTable existing) && existing is TTable typed)
            {
                return typed;
            }

            return await LoadAndStoreAsync<TTable>(normalizedId, isReload: false, cancellationToken);
        }

        /// <summary>
        /// 重新加载指定配置表并原子替换缓存。
        /// 若新表加载失败或返回 null，原有缓存表保持不变，不破坏当前运行状态。
        /// </summary>
        public UniTask<TTable> ReloadAsync<TTable>(string tableId, CancellationToken cancellationToken = default)
            where TTable : class, IConfigTable
        {
            string normalizedId = NormalizeTableId(tableId);
            return LoadAndStoreAsync<TTable>(normalizedId, isReload: true, cancellationToken);
        }

        /// <summary>重新加载当前注册表中全部通过 Loader 加载过的表（适合热更新完成后整批刷新）。</summary>
        public async UniTask<int> ReloadAllAsync(CancellationToken cancellationToken = default)
        {
            if (_reloaders.Count == 0)
            {
                return 0;
            }

            var snapshot = new List<KeyValuePair<string, Func<CancellationToken, UniTask<IConfigTable>>>>(_reloaders);
            int reloadedCount = 0;
            for (int i = 0; i < snapshot.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                IConfigTable updated = await snapshot[i].Value(cancellationToken);
                if (updated != null)
                {
                    _tables[snapshot[i].Key] = updated;
                    reloadedCount++;
                    TableReloaded?.Invoke(snapshot[i].Key, updated);
                }
            }

            return reloadedCount;
        }

        /// <summary>尝试读取已缓存的强类型配置表。</summary>
        public bool TryGet<TTable>(string tableId, out TTable table) where TTable : class, IConfigTable
        {
            table = null;
            if (string.IsNullOrWhiteSpace(tableId))
            {
                return false;
            }

            if (_tables.TryGetValue(tableId.Trim(), out IConfigTable found) && found is TTable typed)
            {
                table = typed;
                return true;
            }

            return false;
        }

        /// <summary>读取必已加载的配置表；未加载或类型不匹配时抛出 <see cref="KeyNotFoundException"/>。</summary>
        public TTable GetRequired<TTable>(string tableId) where TTable : class, IConfigTable
        {
            if (TryGet(tableId, out TTable table))
            {
                return table;
            }

            throw new KeyNotFoundException($"Config table '{tableId}' ({typeof(TTable).Name}) is not loaded.");
        }

        /// <summary>清空全部已缓存配置表与重载记录。</summary>
        public void Clear()
        {
            _tables.Clear();
            _reloaders.Clear();
        }

        private async UniTask<TTable> LoadAndStoreAsync<TTable>(string normalizedId, bool isReload,
            CancellationToken cancellationToken) where TTable : class, IConfigTable
        {
            if (_loader == null)
            {
                throw new InvalidOperationException(
                    $"Cannot load config table '{normalizedId}': no IConfigTableLoader is configured.");
            }

            TTable loaded = await _loader.LoadTableAsync<TTable>(normalizedId, cancellationToken);
            if (loaded == null)
            {
                return null;
            }

            _tables[normalizedId] = loaded;
            _reloaders[normalizedId] = async ct => await _loader.LoadTableAsync<TTable>(normalizedId, ct);
            if (isReload)
            {
                TableReloaded?.Invoke(normalizedId, loaded);
            }

            return loaded;
        }

        private static string NormalizeTableId(string tableId)
        {
            if (string.IsNullOrWhiteSpace(tableId))
            {
                throw new ArgumentException("tableId cannot be empty.", nameof(tableId));
            }

            return tableId.Trim();
        }
    }

    /// <summary>
    /// 强类型配置表全局门面，内部委托给默认 <see cref="ConfigTableRegistry"/>。
    /// 单元测试或需要多隔离实例时可直接构造 <see cref="ConfigTableRegistry"/>。
    /// </summary>
    public static class ConfigTables
    {
        private static readonly ConfigTableRegistry DefaultRegistry = new ConfigTableRegistry();

        /// <summary>表热重载完成后触发。</summary>
        public static event Action<string, IConfigTable> TableReloaded
        {
            add => DefaultRegistry.TableReloaded += value;
            remove => DefaultRegistry.TableReloaded -= value;
        }

        /// <summary>配置全局强类型表加载器。</summary>
        public static void ConfigureLoader(IConfigTableLoader loader) => DefaultRegistry.ConfigureLoader(loader);

        /// <summary>手动注册一张配置表。</summary>
        public static void Register<TTable>(TTable table) where TTable : class, IConfigTable => DefaultRegistry.Register(table);

        /// <summary>加载并缓存强类型配置表。</summary>
        public static UniTask<TTable> LoadAsync<TTable>(string tableId, CancellationToken cancellationToken = default)
            where TTable : class, IConfigTable => DefaultRegistry.LoadAsync<TTable>(tableId, cancellationToken);

        /// <summary>重新加载指定表并原子替换缓存。</summary>
        public static UniTask<TTable> ReloadAsync<TTable>(string tableId, CancellationToken cancellationToken = default)
            where TTable : class, IConfigTable => DefaultRegistry.ReloadAsync<TTable>(tableId, cancellationToken);

        /// <summary>重新加载全部已通过加载器载入的表。</summary>
        public static UniTask<int> ReloadAllAsync(CancellationToken cancellationToken = default)
            => DefaultRegistry.ReloadAllAsync(cancellationToken);

        /// <summary>尝试获取已缓存表。</summary>
        public static bool TryGet<TTable>(string tableId, out TTable table) where TTable : class, IConfigTable
            => DefaultRegistry.TryGet(tableId, out table);

        /// <summary>获取必已加载的表。</summary>
        public static TTable GetRequired<TTable>(string tableId) where TTable : class, IConfigTable
            => DefaultRegistry.GetRequired<TTable>(tableId);

        /// <summary>清空全部已缓存表。</summary>
        public static void Clear() => DefaultRegistry.Clear();

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnSubsystemRegistration()
        {
            DefaultRegistry.Clear();
        }
    }
}
