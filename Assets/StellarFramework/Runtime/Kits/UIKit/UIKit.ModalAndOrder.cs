using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace StellarFramework.UI
{
    public partial class UIKit
    {
        private const int LayerOrderStride = 1000;

        private readonly Dictionary<UIPanelBase, GameObject> _modalBackdrops =
            new Dictionary<UIPanelBase, GameObject>();

        private readonly Dictionary<UIPanelBase.PanelLayer, int> _layerNextOrderOffset =
            new Dictionary<UIPanelBase.PanelLayer, int>();

        private GameObject _inputShieldObject;
        private int _activeTransitionCount;

        /// <summary>是否启用过渡动画/异步加载期的透明防点穿遮罩（默认 true）。</summary>
        public static bool EnableTransitionInputShield { get; set; } = true;

        /// <summary>当前是否存在正在执行过渡或异步打开/关闭锁的面板。</summary>
        public static bool IsInputBlocked => Instance != null && Instance._activeTransitionCount > 0;

        /// <summary>
        /// 获取指定逻辑层的基础 sortingOrder（每层间隔 1000，留足每层最多多个面板及内部特效区间）。
        /// </summary>
        public static int GetLayerBaseSortingOrder(UIPanelBase.PanelLayer layer)
        {
            return (int)layer * LayerOrderStride;
        }

        private void BeginInputTransition()
        {
            _activeTransitionCount++;
            UpdateInputShieldVisibility();
        }

        private void EndInputTransition()
        {
            _activeTransitionCount = Mathf.Max(0, _activeTransitionCount - 1);
            UpdateInputShieldVisibility();
        }

        private void UpdateInputShieldVisibility()
        {
            if (_isDisposed || RootCanvas == null)
            {
                return;
            }

            bool shouldBlock = EnableTransitionInputShield && _activeTransitionCount > 0;
            if (!shouldBlock)
            {
                if (_inputShieldObject != null && _inputShieldObject.activeSelf)
                {
                    _inputShieldObject.SetActive(false);
                }

                return;
            }

            EnsureInputShieldCreated();
            if (_inputShieldObject != null)
            {
                _inputShieldObject.transform.SetAsLastSibling();
                if (!_inputShieldObject.activeSelf)
                {
                    _inputShieldObject.SetActive(true);
                }
            }
        }

        private void EnsureInputShieldCreated()
        {
            if (_inputShieldObject != null)
            {
                return;
            }

            Transform parent = null;
            if (!TryGetLayer(
                    UIPanelBase.PanelCanvasRole.Dynamic,
                    UIPanelBase.PanelLayoutRegion.FullScreen,
                    UIPanelBase.PanelLayer.System,
                    out parent) ||
                parent == null)
            {
                parent = RootCanvas != null ? RootCanvas.transform : null;
            }

            if (parent == null)
            {
                return;
            }

            var shield = new GameObject("[UIKit_InputShield]", typeof(RectTransform), typeof(Image));
            shield.transform.SetParent(parent, false);
            var rt = shield.GetComponent<RectTransform>();
            rt.FillParent();
            var img = shield.GetComponent<Image>();
            img.color = Color.clear;
            img.raycastTarget = true;
            shield.SetActive(false);
            _inputShieldObject = shield;
        }

        private void ApplyPanelSortingOrder(UIPanelBase panel)
        {
            if (panel == null || !panel.OverrideSortingOrder)
            {
                return;
            }

            if (!_layerNextOrderOffset.TryGetValue(panel.Layer, out int offset))
            {
                offset = 0;
            }

            int baseOrder = GetLayerBaseSortingOrder(panel.Layer);
            int assigned = baseOrder + offset;
            _layerNextOrderOffset[panel.Layer] = offset + panel.SortingOrderStep;

            Canvas canvas = panel.GetComponent<Canvas>();
            if (canvas == null)
            {
                canvas = panel.gameObject.AddComponent<Canvas>();
            }

            canvas.overrideSorting = true;
            canvas.sortingOrder = assigned;

            if (panel.GetComponent<GraphicRaycaster>() == null)
            {
                panel.gameObject.AddComponent<GraphicRaycaster>();
            }

            panel.AssignedSortingOrder = assigned;
        }

        private void AttachOrShowModalBackdrop(UIPanelBase panel)
        {
            if (panel == null || !panel.UseModalBackdrop)
            {
                return;
            }

            if (!_modalBackdrops.TryGetValue(panel, out GameObject backdrop) || backdrop == null)
            {
                Transform parent = panel.transform.parent;
                if (parent == null)
                {
                    return;
                }

                backdrop = new GameObject($"[ModalBackdrop_{panel.GetType().Name}]",
                    typeof(RectTransform), typeof(Image), typeof(Button));
                backdrop.transform.SetParent(parent, false);
                var rt = backdrop.GetComponent<RectTransform>();
                rt.FillParent();

                var img = backdrop.GetComponent<Image>();
                img.color = panel.BackdropColor;
                img.raycastTarget = true;

                var button = backdrop.GetComponent<Button>();
                button.transition = Selectable.Transition.None;
                UIPanelBase capturedPanel = panel;
                button.onClick.AddListener(() =>
                {
                    if (capturedPanel == null || !capturedPanel.CloseOnBackdropClick)
                    {
                        return;
                    }

                    if (capturedPanel.IsMultiInstance)
                    {
                        CloseInstance(capturedPanel);
                    }
                    else
                    {
                        ClosePanel(capturedPanel.GetType());
                    }
                });

                _modalBackdrops[panel] = backdrop;
            }
            else
            {
                var img = backdrop.GetComponent<Image>();
                if (img != null)
                {
                    img.color = panel.BackdropColor;
                }
            }

            backdrop.SetActive(true);
            backdrop.transform.SetAsLastSibling();
            panel.transform.SetAsLastSibling();

            if (panel.OverrideSortingOrder)
            {
                Canvas backdropCanvas = backdrop.GetComponent<Canvas>();
                if (backdropCanvas == null)
                {
                    backdropCanvas = backdrop.AddComponent<Canvas>();
                }

                backdropCanvas.overrideSorting = true;
                backdropCanvas.sortingOrder = panel.AssignedSortingOrder - 1;
                if (backdrop.GetComponent<GraphicRaycaster>() == null)
                {
                    backdrop.AddComponent<GraphicRaycaster>();
                }
            }
        }

        private void HideOrDestroyModalBackdrop(UIPanelBase panel, bool destroy)
        {
            if (panel == null || !_modalBackdrops.TryGetValue(panel, out GameObject backdrop))
            {
                return;
            }

            if (destroy)
            {
                _modalBackdrops.Remove(panel);
                if (backdrop != null)
                {
                    Destroy(backdrop);
                }
            }
            else if (backdrop != null)
            {
                backdrop.SetActive(false);
            }
        }

        private void ClearModalAndOrderState()
        {
            foreach (GameObject backdrop in _modalBackdrops.Values)
            {
                if (backdrop != null)
                {
                    if (Application.isPlaying)
                    {
                        Destroy(backdrop);
                    }
                    else
                    {
                        DestroyImmediate(backdrop);
                    }
                }
            }

            _modalBackdrops.Clear();
            _layerNextOrderOffset.Clear();
            _activeTransitionCount = 0;

            if (_inputShieldObject != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(_inputShieldObject);
                }
                else
                {
                    DestroyImmediate(_inputShieldObject);
                }

                _inputShieldObject = null;
            }
        }
    }
}
