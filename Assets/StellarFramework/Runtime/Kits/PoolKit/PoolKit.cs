using System;
using System.Collections.Generic;
using UnityEngine;

namespace StellarFramework.Pool
{
    /// <summary>
    /// 零配置的强类型静态对象池与 Prefab/GameObject 对象池统一入口。
    /// 纯 C# 对象按闭合泛型类型 <typeparamref name="T"/> 独立缓存；Prefab 对象按源 Prefab 引用独立池化。
    /// </summary>
    /// <remarks>
    /// 若对象或组件实现 <see cref="IPoolable"/>，取出和回收时会自动调用 OnAllocated / OnRecycled。
    /// 纯 C# 回收必须显式使用对象真实泛型类型；Prefab 池支持通过 <see cref="ClearAllPrefabPools"/> 在切场景时统一释放。
    /// </remarks>
    public static class PoolKit
    {
        #region 静态泛型池（纯 C# 对象）

        private static class StaticPool<T> where T : new()
        {
            public static readonly FactoryObjectPool<T> Pool = new FactoryObjectPool<T>(
                factoryMethod: () => new T(),
                allocateMethod: item =>
                {
                    if (item is IPoolable poolable)
                    {
                        poolable.OnAllocated();
                    }
                },
                recycleMethod: item =>
                {
                    if (item is IPoolable poolable)
                    {
                        poolable.OnRecycled();
                    }
                },
                destroyMethod: null,
                maxCount: 500
            );
        }

        /// <summary>从 T 对应的静态池取出实例；池为空时通过 new T() 创建。</summary>
        public static T Allocate<T>() where T : new()
        {
            return StaticPool<T>.Pool.Allocate();
        }

        /// <summary>预先创建并缓存指定数量的 T 空闲实例。</summary>
        public static void Prewarm<T>(int count) where T : new()
        {
            StaticPool<T>.Pool.Prewarm(count);
        }

        /// <summary>清空 T 对应静态池的全部空闲缓存。</summary>
        public static void Clear<T>() where T : new()
        {
            StaticPool<T>.Pool.Clear();
        }

        /// <summary>返回 T 对应静态池当前的空闲对象数量。</summary>
        public static int GetCachedCount<T>() where T : new()
        {
            return StaticPool<T>.Pool.CachedCount;
        }

        /// <summary>调整 T 对应静态池的最大空闲容量上限。</summary>
        public static void SetMaxCount<T>(int maxCount) where T : new()
        {
            StaticPool<T>.Pool.SetMaxCount(maxCount);
        }

        /// <summary>
        /// 将对象归还其真实类型对应的静态池。
        /// </summary>
        /// <typeparam name="T">必须与 obj.GetType() 完全一致。</typeparam>
        /// <param name="obj">待回收对象。</param>
        public static void Recycle<T>(T obj) where T : new()
        {
            if (obj == null)
            {
                PoolKitDiagnostics.LogError($"[PoolKit] Recycle<T> 失败: 试图回收空对象, DeclaredType={typeof(T).Name}");
                return;
            }

            Type realType = obj.GetType();
            if (realType != typeof(T))
            {
                PoolKitDiagnostics.LogError(
                    $"[PoolKit] Recycle<T> 失败: 禁止以父类型或错误声明类型回收对象, DeclaredType={typeof(T).Name}, RealType={realType.Name}\n" +
                    "请显式以真实类型调用 PoolKit.Recycle<真实类型>(obj)，避免运行时弱类型回收。");
                return;
            }

            StaticPool<T>.Pool.Recycle(obj);
        }

        /// <summary>
        /// 弱类型回收入口仅用于给出明确错误。
        /// PoolKit 不通过反射猜测真实泛型池，调用方必须使用强类型 Recycle&lt;T&gt;。
        /// </summary>
        public static void Recycle(object obj)
        {
            if (obj == null)
            {
                PoolKitDiagnostics.LogError("[PoolKit] Recycle(object) 失败: obj 为空");
                return;
            }

            PoolKitDiagnostics.LogError($"[PoolKit] Recycle(object) 已禁用: 禁止弱类型回收, RealType={obj.GetType().Name}\n" +
                            "请改为显式调用强类型接口 PoolKit.Recycle<真实类型>(obj)。");
        }

        #endregion

        #region 全局 Prefab / GameObject 对象池

        private static readonly Dictionary<GameObject, GameObjectPool> PrefabPools =
            new Dictionary<GameObject, GameObjectPool>();

        private static readonly Dictionary<GameObject, GameObjectPool> InstanceOwners =
            new Dictionary<GameObject, GameObjectPool>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetPrefabPoolsOnDomainReload()
        {
            PrefabPools.Clear();
            InstanceOwners.Clear();
        }

        /// <summary>为指定 Prefab 预热指定数量的空闲实例。</summary>
        public static GameObjectPool PrewarmPrefab(GameObject prefab, int count, int maxCount = 256)
        {
            if (prefab == null)
            {
                PoolKitDiagnostics.LogError("[PoolKit] PrewarmPrefab 失败: prefab 为空");
                return null;
            }

            GameObjectPool pool = GetOrCreatePrefabPool(prefab, maxCount);
            pool.Prewarm(count);
            return pool;
        }

        /// <summary>从指定 Prefab 对应的池中取出一个 GameObject。</summary>
        public static GameObject Spawn(GameObject prefab, Transform parent = null)
        {
            if (prefab == null)
            {
                PoolKitDiagnostics.LogError("[PoolKit] Spawn 失败: prefab 为空");
                return null;
            }

            GameObjectPool pool = GetOrCreatePrefabPool(prefab, 256);
            GameObject instance = pool.Allocate(parent);
            if (instance != null)
            {
                InstanceOwners[instance] = pool;
            }

            return instance;
        }

        /// <summary>从指定 Prefab 对应的池中取出一个 GameObject 并设置世界位置与旋转。</summary>
        public static GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent = null)
        {
            if (prefab == null)
            {
                PoolKitDiagnostics.LogError("[PoolKit] Spawn 失败: prefab 为空");
                return null;
            }

            GameObjectPool pool = GetOrCreatePrefabPool(prefab, 256);
            GameObject instance = pool.Allocate(position, rotation, parent);
            if (instance != null)
            {
                InstanceOwners[instance] = pool;
            }

            return instance;
        }

        /// <summary>从 Prefab 池取出实例并获取其上的指定组件。</summary>
        public static TComponent Spawn<TComponent>(GameObject prefab, Vector3 position, Quaternion rotation,
            Transform parent = null) where TComponent : Component
        {
            GameObject go = Spawn(prefab, position, rotation, parent);
            return go != null ? go.GetComponent<TComponent>() : null;
        }

        /// <summary>将通过 <see cref="Spawn(GameObject, Transform)"/> 取出的实例归还所属对象池。</summary>
        public static bool Despawn(GameObject instance)
        {
            if (instance == null)
            {
                return false;
            }

            if (!InstanceOwners.TryGetValue(instance, out GameObjectPool pool) || pool == null)
            {
                PoolKitDiagnostics.LogError($"[PoolKit] Despawn 失败: 对象不属于任何 PoolKit Prefab 池, Name={instance.name}");
                return false;
            }

            InstanceOwners.Remove(instance);
            return pool.Recycle(instance);
        }

        /// <summary>通过组件引用将对应 GameObject 归还所属对象池。</summary>
        public static bool Despawn(Component component)
        {
            return component != null && Despawn(component.gameObject);
        }

        /// <summary>清理并销毁指定 Prefab 对应的对象池。</summary>
        public static void ClearPrefabPool(GameObject prefab)
        {
            if (prefab == null || !PrefabPools.TryGetValue(prefab, out GameObjectPool pool))
            {
                return;
            }

            PrefabPools.Remove(prefab);
            pool.Dispose();
        }

        /// <summary>清空并销毁全部全局 Prefab 对象池（建议在切大场景时调用）。</summary>
        public static void ClearAllPrefabPools()
        {
            foreach (GameObjectPool pool in PrefabPools.Values)
            {
                pool?.Dispose();
            }

            PrefabPools.Clear();
            InstanceOwners.Clear();
        }

        private static GameObjectPool GetOrCreatePrefabPool(GameObject prefab, int maxCount)
        {
            if (!PrefabPools.TryGetValue(prefab, out GameObjectPool pool) || pool == null)
            {
                pool = new GameObjectPool(prefab, null, 0, maxCount);
                PrefabPools[prefab] = pool;
            }

            return pool;
        }

        #endregion
    }
}
