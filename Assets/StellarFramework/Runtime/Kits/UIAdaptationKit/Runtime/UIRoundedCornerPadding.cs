using UnityEngine;

namespace StellarFramework.UI.Adaptation
{
    /// <summary>
    /// 可选的局部圆角避让组件：适合挂在全屏 HUD 容器或单个贴角按钮组上。
    /// 当设备存在圆角屏边缘半径时，自动将该 RectTransform 的四角向内收缩安全距离（避免被硬件圆角裁切），
    /// 禁用时自动恢复原始布局偏移。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class UIRoundedCornerPadding : MonoBehaviour
    {
        [SerializeField] private UIAdaptationController _controller;
        [SerializeField, Range(0f, 1f)] private float _insetFactor = 0.30f;
        [SerializeField] private bool _applyLeft = true;
        [SerializeField] private bool _applyRight = true;
        [SerializeField] private bool _applyTop = true;
        [SerializeField] private bool _applyBottom = true;

        private RectTransform _rectTransform;
        private Vector2 _baselineOffsetMin;
        private Vector2 _baselineOffsetMax;
        private bool _baselineCaptured;

        public UIAdaptationController Controller => _controller;

        private void Awake()
        {
            _rectTransform = GetComponent<RectTransform>();
        }

        private void OnEnable()
        {
            if (_rectTransform == null)
            {
                _rectTransform = GetComponent<RectTransform>();
            }

            ResolveController();
            CaptureBaseline();

            if (_controller != null)
            {
                _controller.DisplayGeometryChanged += HandleDisplayGeometryChanged;
                if (_controller.HasCurrentGeometry)
                {
                    ApplyGeometry(_controller.CurrentGeometry);
                }
            }
        }

        private void OnDisable()
        {
            if (_controller != null)
            {
                _controller.DisplayGeometryChanged -= HandleDisplayGeometryChanged;
            }

            RestoreBaseline();
        }

        public void Configure(
            UIAdaptationController controller,
            float insetFactor = 0.30f,
            bool applyLeft = true,
            bool applyRight = true,
            bool applyTop = true,
            bool applyBottom = true)
        {
            if (_controller != null && isActiveAndEnabled)
            {
                _controller.DisplayGeometryChanged -= HandleDisplayGeometryChanged;
            }

            RestoreBaseline();
            _controller = controller;
            _insetFactor = Mathf.Clamp01(insetFactor);
            _applyLeft = applyLeft;
            _applyRight = applyRight;
            _applyTop = applyTop;
            _applyBottom = applyBottom;
            CaptureBaseline();

            if (_controller != null && isActiveAndEnabled)
            {
                _controller.DisplayGeometryChanged += HandleDisplayGeometryChanged;
                if (_controller.HasCurrentGeometry)
                {
                    ApplyGeometry(_controller.CurrentGeometry);
                }
            }
        }

        public void ApplyGeometry(UIDisplayGeometry geometry)
        {
            if (_rectTransform == null)
            {
                _rectTransform = GetComponent<RectTransform>();
            }

            if (!_baselineCaptured)
            {
                CaptureBaseline();
            }

            if (!geometry.HasRoundedCorners || geometry.Width <= 0 || geometry.Height <= 0)
            {
                RestoreBaseline();
                return;
            }

            Canvas canvas = _rectTransform.GetComponentInParent<Canvas>();
            float scaleFactor = (canvas != null && canvas.scaleFactor > 0.0001f) ? canvas.scaleFactor : 1f;
            float factor = Mathf.Clamp01(_insetFactor);
            UIRoundedCornerInsets corners = geometry.RoundedCorners;

            float left = _applyLeft ? Mathf.Max(corners.TopLeft, corners.BottomLeft) * factor / scaleFactor : 0f;
            float right = _applyRight ? Mathf.Max(corners.TopRight, corners.BottomRight) * factor / scaleFactor : 0f;
            float bottom = _applyBottom ? Mathf.Max(corners.BottomLeft, corners.BottomRight) * factor / scaleFactor : 0f;
            float top = _applyTop ? Mathf.Max(corners.TopLeft, corners.TopRight) * factor / scaleFactor : 0f;

            _rectTransform.offsetMin = _baselineOffsetMin + new Vector2(left, bottom);
            _rectTransform.offsetMax = _baselineOffsetMax - new Vector2(right, top);
        }

        private void CaptureBaseline()
        {
            if (_rectTransform == null)
            {
                return;
            }

            _baselineOffsetMin = _rectTransform.offsetMin;
            _baselineOffsetMax = _rectTransform.offsetMax;
            _baselineCaptured = true;
        }

        private void RestoreBaseline()
        {
            if (_rectTransform == null || !_baselineCaptured)
            {
                return;
            }

            _rectTransform.offsetMin = _baselineOffsetMin;
            _rectTransform.offsetMax = _baselineOffsetMax;
        }

        private void HandleDisplayGeometryChanged(UIDisplayGeometry geometry)
        {
            ApplyGeometry(geometry);
        }

        private void ResolveController()
        {
            if (_controller != null)
            {
                return;
            }

            _controller = GetComponentInParent<UIAdaptationController>();
            if (_controller == null)
            {
                _controller = FindObjectOfType<UIAdaptationController>();
            }
        }
    }
}
