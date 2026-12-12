using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace StellarFramework.UI
{
    public partial class UIKit
    {
        private readonly List<UIPanelBase> _multiInstancePanels = new List<UIPanelBase>();
        private readonly Dictionary<UIPanelBase, string> _multiInstanceNames = new Dictionary<UIPanelBase, string>();
        private readonly HashSet<UIPanelBase> _closingMultiInstances = new HashSet<UIPanelBase>();

        /// <summary>
        /// 同步打开一个独立的多实例面板（适合确认弹窗、物品详情卡、浮动提示等可同时存在多个的场景）。
        /// </summary>
        public static TPanel OpenInstance<TPanel>(UIPanelDataBase data = null) where TPanel : UIPanelBase
        {
            return TryGetRuntimeInstance(nameof(OpenInstance), typeof(TPanel), out UIKit instance)
                ? instance.OpenInstanceInternalSync<TPanel>(data)
                : null;
        }

        /// <summary>
        /// 异步打开一个独立的多实例面板，并在打开后执行 <see cref="UIPanelBase.PlayOpenAnimationAsync"/>。
        /// </summary>
        public static async UniTask<TPanel> OpenInstanceAsync<TPanel>(UIPanelDataBase data = null)
            where TPanel : UIPanelBase
        {
            if (!TryGetRuntimeInstance(nameof(OpenInstanceAsync), typeof(TPanel), out UIKit instance))
            {
                return null;
            }

            return await instance.OpenInstanceInternalAsync<TPanel>(data);
        }

        /// <summary>同步关闭并销毁指定多实例面板。</summary>
        public static void CloseInstance(UIPanelBase panel)
        {
            if (panel == null || Instance == null)
            {
                return;
            }

            Instance.CloseInstanceInternal(panel);
        }

        /// <summary>异步播放关闭动画后关闭并销毁指定多实例面板。</summary>
        public static async UniTask CloseInstanceAsync(UIPanelBase panel)
        {
            if (panel == null || Instance == null)
            {
                return;
            }

            await Instance.CloseInstanceInternalAsync(panel);
        }

        /// <summary>返回当前存活的所有指定类型多实例面板快照。</summary>
        public static List<TPanel> GetInstances<TPanel>() where TPanel : UIPanelBase
        {
            var result = new List<TPanel>();
            if (Instance == null)
            {
                return result;
            }

            for (int i = 0; i < Instance._multiInstancePanels.Count; i++)
            {
                if (Instance._multiInstancePanels[i] is TPanel typed && typed != null)
                {
                    result.Add(typed);
                }
            }

            return result;
        }

        /// <summary>关闭指定类型的全部多实例面板。</summary>
        public static void CloseAllInstances<TPanel>() where TPanel : UIPanelBase
        {
            List<TPanel> list = GetInstances<TPanel>();
            for (int i = list.Count - 1; i >= 0; i--)
            {
                CloseInstance(list[i]);
            }
        }

        /// <summary>关闭并销毁全部多实例面板。</summary>
        public static void CloseAllInstances()
        {
            if (Instance == null)
            {
                return;
            }

            var snapshot = new List<UIPanelBase>(Instance._multiInstancePanels);
            for (int i = snapshot.Count - 1; i >= 0; i--)
            {
                Instance.CloseInstanceInternal(snapshot[i]);
            }
        }

        private TPanel OpenInstanceInternalSync<TPanel>(UIPanelDataBase data) where TPanel : UIPanelBase
        {
            if (!EnsureReadyForSync(typeof(TPanel), nameof(OpenInstance)))
            {
                return null;
            }

            string panelName = typeof(TPanel).Name;
            GameObject prefab = _loadStrategy.LoadPanelPrefab(panelName);
            if (prefab == null)
            {
                Debug.LogError(
                    $"[UIKit] OpenInstance 失败: Prefab 加载为空, Panel={panelName}, Strategy={_loadStrategy.GetType().Name}");
                return null;
            }

            TPanel panel = InstantiatePanelComponent<TPanel>(prefab, panelName, isMultiInstance: true);
            if (panel == null)
            {
                return null;
            }

            _multiInstancePanels.Add(panel);
            _multiInstanceNames[panel] = panelName;
            OpenExistingPanel(panel, data);
            return panel;
        }

        private async UniTask<TPanel> OpenInstanceInternalAsync<TPanel>(UIPanelDataBase data)
            where TPanel : UIPanelBase
        {
            if (!EnsureReadyForAsync(typeof(TPanel), nameof(OpenInstanceAsync)))
            {
                return null;
            }

            BeginInputTransition();
            try
            {
                string panelName = typeof(TPanel).Name;
                GameObject prefab = await _loadStrategy.LoadPanelPrefabAsync(panelName, _destroyCts.Token);
                if (_isDisposed || this == null || prefab == null)
                {
                    if (prefab == null && !_isDisposed)
                    {
                        Debug.LogError(
                            $"[UIKit] OpenInstanceAsync 失败: Prefab 加载为空, Panel={panelName}, Strategy={_loadStrategy?.GetType().Name ?? "null"}");
                    }

                    return null;
                }

                TPanel panel = InstantiatePanelComponent<TPanel>(prefab, panelName, isMultiInstance: true);
                if (panel == null)
                {
                    return null;
                }

                _multiInstancePanels.Add(panel);
                _multiInstanceNames[panel] = panelName;
                OpenExistingPanel(panel, data);
                await RunOpenAnimationSafeAsync(panel, _destroyCts.Token);
                return panel;
            }
            catch (OperationCanceledException)
            {
                return null;
            }
            finally
            {
                EndInputTransition();
            }
        }

        private void CloseInstanceInternal(UIPanelBase panel)
        {
            if (panel == null || _closingMultiInstances.Contains(panel))
            {
                return;
            }

            _closingMultiInstances.Add(panel);
            try
            {
                if (panel.gameObject != null && panel.gameObject.activeSelf)
                {
                    panel.OnClose();
                    if (panel != null && panel.CanvasGroup != null)
                    {
                        panel.CanvasGroup.interactable = false;
                        panel.CanvasGroup.blocksRaycasts = false;
                        panel.gameObject.SetActive(false);
                    }
                }
            }
            finally
            {
                _closingMultiInstances.Remove(panel);
            }

            RemoveFromStack(panel);
            HideOrDestroyModalBackdrop(panel, destroy: true);
            _multiInstancePanels.Remove(panel);

            if (_multiInstanceNames.TryGetValue(panel, out string panelName))
            {
                _multiInstanceNames.Remove(panel);
                ReleaseMultiInstancePrefabIfUnused(panel.GetType(), panelName);
            }

            if (panel != null && panel.gameObject != null)
            {
                Destroy(panel.gameObject);
            }
        }

        private async UniTask CloseInstanceInternalAsync(UIPanelBase panel)
        {
            if (panel == null || _closingMultiInstances.Contains(panel))
            {
                return;
            }

            BeginInputTransition();
            try
            {
                await RunCloseAnimationSafeAsync(panel, _destroyCts != null ? _destroyCts.Token : CancellationToken.None);
            }
            finally
            {
                EndInputTransition();
            }

            CloseInstanceInternal(panel);
        }

        private void ReleaseMultiInstancePrefabIfUnused(Type panelType, string panelName)
        {
            if (_panelCache.ContainsKey(panelType))
            {
                return;
            }

            for (int i = 0; i < _multiInstancePanels.Count; i++)
            {
                if (_multiInstancePanels[i] != null && _multiInstancePanels[i].GetType() == panelType)
                {
                    return;
                }
            }

            _loadStrategy?.UnloadPanelPrefab(panelName);
        }

        private void ClearMultiInstancePanels()
        {
            var snapshot = new List<UIPanelBase>(_multiInstancePanels);
            for (int i = snapshot.Count - 1; i >= 0; i--)
            {
                UIPanelBase panel = snapshot[i];
                if (panel == null)
                {
                    continue;
                }

                if (panel.gameObject != null && panel.gameObject.activeSelf && !_closingMultiInstances.Contains(panel))
                {
                    _closingMultiInstances.Add(panel);
                    try
                    {
                        panel.OnClose();
                    }
                    finally
                    {
                        _closingMultiInstances.Remove(panel);
                    }
                }

                HideOrDestroyModalBackdrop(panel, destroy: true);
                if (_multiInstanceNames.TryGetValue(panel, out string panelName))
                {
                    _multiInstanceNames.Remove(panel);
                    _loadStrategy?.UnloadPanelPrefab(panelName);
                }

                if (panel != null && panel.gameObject != null)
                {
                    Destroy(panel.gameObject);
                }
            }

            _multiInstancePanels.Clear();
            _multiInstanceNames.Clear();
            _closingMultiInstances.Clear();
        }
    }
}
