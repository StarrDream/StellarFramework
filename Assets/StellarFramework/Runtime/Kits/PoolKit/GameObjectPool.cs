using System;
using System.Collections.Generic;
using UnityEngine;

namespace StellarFramework.Pool
{
    /// <summary>
    /// 面向 Unity Prefab / GameObject 的独立对象池。
    /// 支持预热、位置/父节点分配、自动派发组件上的 <see cref="IPoolable"/> 回调、防重复回收以及跳过已被外部 Destroy 的对象。
    /// </summary>
    /// <remarks>
    /// 本类为实例级池，可按场景或业务系统自行持有并在结束时 <see cref="Dispose"/>；
    /// 简单项目也可直接通过 <see cref="PoolKit.Spawn(GameObject, Transform)"/> / <see cref="PoolKit.Despawn(GameObject)"/> 使用全局 Prefab 池。
    /// </remarks>
    public sealed class GameObjectPool : IDisposable
    {
        private readonly GameObject _prefab;
        private readonly Transform _poolRoot;
        private readonly bool _ownsPoolRoot;
        private readonly Stack<GameObject> _inactive = new Stack<GameObject>();
        private readonly HashSet<GameObject> _inactiveSet = new HashSet<GameObject>();
        private readonly HashSet<GameObject> _activeSet = new HashSet<GameObject>();
        private readonly List<IPoolable> _poolableScratch = new List<IPoolable>(4);
        private int _maxCount;
        private bool _isDisposed;

        /// <summary>该对象池绑定的源 Prefab。</summary>
        public GameObject Prefab => _prefab;

        /// <summary>当前池内空闲对象数量。</summary>
        public int CachedCount => _inactive.Count;

        /// <summary>当前借出且活跃的对象数量。</summary>
        public int ActiveCount => _activeSet.Count;

        /// <summary>池允许保留的最大空闲对象数量。</summary>
        public int MaxCount => _maxCount;

        /// <summary>
        /// 创建一个 GameObject 对象池。
        /// </summary>
        /// <param name="prefab">源 Prefab（不能为空）。</param>
        /// <param name="poolRoot">空闲对象收纳节点；传 null 时自动创建隐藏收纳节点。</param>
        /// <param name="initialCapacity">创建时立刻预热的实例数。</param>
        /// <param name="maxCount">最大空闲缓存上限。</param>
        public GameObjectPool(GameObject prefab, Transform poolRoot = null, int initialCapacity = 0, int maxCount = 256)
        {
            if (prefab == null)
            {
                throw new ArgumentNullException(nameof(prefab));
            }

            _prefab = prefab;
            _maxCount = Math.Max(0, maxCount);

            if (poolRoot != null)
            {
                _poolRoot = poolRoot;
                _ownsPoolRoot = false;
            }
            else
            {
                var rootGo = new GameObject($"[GameObjectPool:{prefab.name}]");
                rootGo.SetActive(false);
                _poolRoot = rootGo.transform;
                _ownsPoolRoot = true;
            }

            if (initialCapacity > 0)
            {
                Prewarm(initialCapacity);
            }
        }

        /// <summary>预热指定数量的空闲实例（不超过 <see cref="MaxCount"/>）。</summary>
        public void Prewarm(int count)
        {
            if (_isDisposed || count <= 0 || _prefab == null)
            {
                return;
            }

            int target = Math.Min(count, _maxCount - _inactive.Count);
            for (int i = 0; i < target; i++)
            {
                GameObject instance = UnityEngine.Object.Instantiate(_prefab, _poolRoot);
                instance.name = _prefab.name;
                instance.SetActive(false);
                NotifyPoolables(instance, allocated: false);
                _inactive.Push(instance);
                _inactiveSet.Add(instance);
            }
        }

        /// <summary>取出一个实例并挂载到指定父节点。</summary>
        public GameObject Allocate(Transform parent = null)
        {
            return AllocateInternal(hasPose: false, Vector3.zero, Quaternion.identity, parent);
        }

        /// <summary>取出一个实例并设置世界坐标、旋转和可选父节点。</summary>
        public GameObject Allocate(Vector3 position, Quaternion rotation, Transform parent = null)
        {
            return AllocateInternal(hasPose: true, position, rotation, parent);
        }

        /// <summary>取出实例并返回指定组件。</summary>
        public TComponent Allocate<TComponent>(Vector3 position, Quaternion rotation, Transform parent = null)
            where TComponent : Component
        {
            GameObject go = AllocateInternal(hasPose: true, position, rotation, parent);
            return go != null ? go.GetComponent<TComponent>() : null;
        }

        private GameObject AllocateInternal(bool hasPose, Vector3 position, Quaternion rotation, Transform parent)
        {
            if (_isDisposed || _prefab == null)
            {
                return null;
            }

            GameObject instance = null;
            while (_inactive.Count > 0)
            {
                GameObject candidate = _inactive.Pop();
                _inactiveSet.Remove(candidate);
                if (candidate != null)
                {
                    instance = candidate;
                    break;
                }
            }

            if (instance == null)
            {
                instance = UnityEngine.Object.Instantiate(_prefab);
                instance.name = _prefab.name;
            }

            instance.transform.SetParent(parent, worldPositionStays: false);
            if (hasPose)
            {
                instance.transform.SetPositionAndRotation(position, rotation);
            }

            instance.SetActive(true);
            _activeSet.Add(instance);
            NotifyPoolables(instance, allocated: true);
            return instance;
        }

        /// <summary>
        /// 回收实例归还对象池。
        /// 重复回收或回收非本池对象时返回 false；超出 <see cref="MaxCount"/> 时直接销毁该实例并返回 false。
        /// </summary>
        public bool Recycle(GameObject instance)
        {
            if (instance == null)
            {
                return false;
            }

            if (_inactiveSet.Contains(instance))
            {
                PoolKitDiagnostics.LogError($"[GameObjectPool] 检测到重复回收对象: Name={instance.name}");
                return false;
            }

            _activeSet.Remove(instance);
            NotifyPoolables(instance, allocated: false);

            if (_isDisposed || _inactive.Count >= _maxCount)
            {
                DestroyObjectSafe(instance);
                return false;
            }

            instance.SetActive(false);
            if (_poolRoot != null)
            {
                instance.transform.SetParent(_poolRoot, worldPositionStays: false);
            }

            _inactive.Push(instance);
            _inactiveSet.Add(instance);
            return true;
        }

        /// <summary>销毁池内全部空闲对象（正在外部使用的活跃对象不受影响）。</summary>
        public void Clear()
        {
            while (_inactive.Count > 0)
            {
                GameObject instance = _inactive.Pop();
                DestroyObjectSafe(instance);
            }

            _inactiveSet.Clear();
            _activeSet.RemoveWhere(item => item == null);
        }

        /// <summary>清空全部空闲缓存并销毁内部收纳节点。</summary>
        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            Clear();
            _activeSet.Clear();

            if (_ownsPoolRoot && _poolRoot != null)
            {
                DestroyObjectSafe(_poolRoot.gameObject);
            }
        }

        private void NotifyPoolables(GameObject instance, bool allocated)
        {
            if (instance == null) return;
            _poolableScratch.Clear();
            instance.GetComponentsInChildren(includeInactive: true, _poolableScratch);
            for (int i = 0; i < _poolableScratch.Count; i++)
            {
                IPoolable poolable = _poolableScratch[i];
                if (poolable == null) continue;
                if (allocated) poolable.OnAllocated();
                else poolable.OnRecycled();
            }

            _poolableScratch.Clear();
        }

        private static void DestroyObjectSafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(obj);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(obj);
            }
        }
    }
}
