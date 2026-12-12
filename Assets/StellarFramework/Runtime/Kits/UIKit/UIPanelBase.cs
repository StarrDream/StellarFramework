using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace StellarFramework.UI
{
    /// <summary>
    /// UIKit 面板数据基类。
    /// 需要向 Panel 传参时定义强类型子类，而不是使用 Dictionary/object 弱类型传递。
    /// </summary>
    public abstract class UIPanelDataBase
    {
    }

    /// <summary>
    /// UIKit 面板基类。
    /// 提供层级、Canvas 角色、模态遮罩、SortingOrder 分段、异步过渡动画、SubView 托管和标准生命周期回调。
    /// </summary>
    /// <remarks>
    /// OnInit 只在面板实例首次创建时调用；OnOpen 可在缓存面板每次重新打开时重复调用。
    /// destroyOnClose=false 时 Close 只隐藏并保留实例；true 时 Close 后实例会被销毁并从缓存移除。
    /// </remarks>
    [RequireComponent(typeof(CanvasGroup))]
    public abstract class UIPanelBase : MonoBehaviour
    {
        /// <summary>Panel 在对应 Canvas 下的渲染/逻辑层级。</summary>
        public enum PanelLayer
        {
            Bottom = 0,
            Middle = 1,
            Top = 2,
            Popup = 3,
            System = 4
        }

        /// <summary>
        /// Panel 使用的 Canvas 角色。
        /// Dynamic 适合常规可切换页面，Static 适合常驻 HUD 等内容。
        /// </summary>
        public enum PanelCanvasRole
        {
            Dynamic = 0,
            Static = 1
        }

        /// <summary>
        /// Panel 在 UIRoot 中使用的布局区域。
        /// FullScreen 适合背景、遮罩、转场和必须铺满屏幕的页面；
        /// SafeArea 适合顶部导航、按钮、文字等需要避开刘海/圆角区域的交互内容。
        /// </summary>
        public enum PanelLayoutRegion
        {
            FullScreen = 0,
            SafeArea = 1
        }

        [Header("Base")]
        [SerializeField] protected PanelLayer layer = PanelLayer.Middle;
        [SerializeField] protected PanelCanvasRole canvasRole = PanelCanvasRole.Dynamic;
        [SerializeField] protected PanelLayoutRegion layoutRegion = PanelLayoutRegion.FullScreen;
        [SerializeField] protected bool destroyOnClose = false;

        [Header("Stack")]
        [Tooltip("Fullscreen panels pause and hide lower stack panels.")]
        [SerializeField] protected bool isFullScreen = false;

        [Header("Modal & Sorting")]
        [Tooltip("打开时自动在面板后方生成全屏模态遮罩。")]
        [SerializeField] protected bool useModalBackdrop = false;
        [Tooltip("启用模态遮罩时，点击遮罩空白处是否自动关闭本面板。")]
        [SerializeField] protected bool closeOnBackdropClick = true;
        [Tooltip("模态遮罩颜色与透明度。")]
        [SerializeField] protected Color backdropColor = new Color(0f, 0f, 0f, 0.6f);
        [Tooltip("启用后由 UIKit 按层分配独立 Canvas sortingOrder 区间，便于面板内嵌粒子或 3D 模型排序。")]
        [SerializeField] protected bool overrideSortingOrder = false;
        [Tooltip("每个面板保留的 sortingOrder 区间宽度（默认 100，可供内部特效使用 [order+1 .. order+99]）。")]
        [SerializeField] protected int sortingOrderStep = 100;

        [Header("Root")]
        [Tooltip("面板主内容根节点。未显式绑定时优先查找名为 root 的子节点，不存在则自动回退到面板自身 GameObject。")]
        [SerializeField] private GameObject rootNode;

        private CanvasGroup _canvasGroup;
        private RectTransform _rectTransform;
        private GameObject _rootObj;
        private readonly List<UISubViewBase> _subViews = new List<UISubViewBase>();

        /// <summary>配置的面板层级。</summary>
        public PanelLayer Layer => layer;
        /// <summary>配置的 Canvas 角色。</summary>
        public PanelCanvasRole CanvasRole => canvasRole;
        /// <summary>Panel 使用全屏区域还是 Safe Area 区域。</summary>
        public PanelLayoutRegion LayoutRegion => layoutRegion;
        /// <summary>关闭时是否销毁实例而不是缓存隐藏。</summary>
        public bool DestroyOnClose => destroyOnClose;
        /// <summary>是否作为全屏栈面板处理。</summary>
        public bool IsFullScreen => isFullScreen;
        /// <summary>打开时是否启用自动模态遮罩。</summary>
        public bool UseModalBackdrop => useModalBackdrop;
        /// <summary>点击模态遮罩空白处时是否自动关闭本面板。</summary>
        public bool CloseOnBackdropClick => closeOnBackdropClick;
        /// <summary>模态遮罩颜色。</summary>
        public Color BackdropColor => backdropColor;
        /// <summary>是否由 UIKit 分配独立 Canvas sortingOrder 分段。</summary>
        public bool OverrideSortingOrder => overrideSortingOrder;
        /// <summary>面板 sortingOrder 分段步长（至少为 1）。</summary>
        public int SortingOrderStep => Mathf.Max(1, sortingOrderStep);
        /// <summary>由 UIKit 分配的当前 Canvas sortingOrder；未启用独立排序时为 0。</summary>
        public int AssignedSortingOrder { get; internal set; }
        /// <summary>是否为多实例打开模式创建的实例。</summary>
        public bool IsMultiInstance { get; internal set; }

        /// <summary>
        /// 任意 Panel 执行 OnClose 时触发的全局通知。
        /// 适合场景级导航器更新入口状态，不建议承载具体业务逻辑。
        /// </summary>
        public static event Action<UIPanelBase> OnPanelClosedGlobal;

        /// <summary>当前 Panel 的 CanvasGroup，首次访问时缓存组件引用。</summary>
        public CanvasGroup CanvasGroup
        {
            get
            {
                if (_canvasGroup == null)
                {
                    _canvasGroup = GetComponent<CanvasGroup>();
                }

                return _canvasGroup;
            }
        }

        /// <summary>当前 Panel 的 RectTransform，首次访问时缓存组件引用。</summary>
        public RectTransform RectTransform
        {
            get
            {
                if (_rectTransform == null)
                {
                    _rectTransform = GetComponent<RectTransform>();
                }

                return _rectTransform;
            }
        }

        /// <summary>
        /// Panel 主内容根节点。
        /// 优先使用 Inspector 绑定；未绑定时查找名为 "root" 的子节点；若仍不存在则平滑回退为面板自身 GameObject。
        /// </summary>
        public GameObject Root
        {
            get
            {
                if (_rootObj != null)
                {
                    return _rootObj;
                }

                if (rootNode != null)
                {
                    _rootObj = rootNode;
                    return _rootObj;
                }

                Transform rootTrans = transform.Find("root");
                _rootObj = rootTrans != null ? rootTrans.gameObject : gameObject;
                return _rootObj;
            }
        }

        /// <summary>面板实例首次创建完成后的初始化回调。</summary>
        public virtual void OnInit()
        {
        }

        /// <summary>每次打开面板时调用。</summary>
        public virtual void OnOpen(UIPanelDataBase data)
        {
        }

        /// <summary>对已打开/缓存面板应用新数据时调用。</summary>
        public virtual void OnRefresh(UIPanelDataBase data)
        {
        }

        /// <summary>
        /// 面板关闭时调用。重写时若需要保留 SubView 自动隐藏与全局关闭通知，应调用 base.OnClose()。
        /// </summary>
        public virtual void OnClose()
        {
            HideAllSubViews();
            OnPanelClosedGlobal?.Invoke(this);
        }

        /// <summary>被更高层全屏面板压入栈上方时调用。</summary>
        public virtual void OnPause()
        {
        }

        /// <summary>重新成为栈顶活动面板时调用。</summary>
        public virtual void OnResume()
        {
        }

        /// <summary>
        /// 异步打开过渡动画钩子。默认立即完成；子类可重写播放入场动画，期间 UIKit 自动保持防点穿保护。
        /// </summary>
        public virtual UniTask PlayOpenAnimationAsync(CancellationToken cancellationToken)
        {
            return UniTask.CompletedTask;
        }

        /// <summary>
        /// 异步关闭过渡动画钩子（由 <see cref="UIKit.CloseAsync{TPanel}"/> 或 <see cref="UIKit.CloseInstanceAsync"/> 驱动）。
        /// </summary>
        public virtual UniTask PlayCloseAnimationAsync(CancellationToken cancellationToken)
        {
            return UniTask.CompletedTask;
        }

        #region SubView 生命周期托管

        /// <summary>注册子视图到本面板；子视图将自动初始化并在宿主关闭/销毁时同步隐藏与释放。</summary>
        public TSubView RegisterSubView<TSubView>(TSubView subView) where TSubView : UISubViewBase
        {
            if (subView == null)
            {
                return null;
            }

            if (!_subViews.Contains(subView))
            {
                _subViews.Add(subView);
            }

            subView.AttachToPanel(this);
            return subView;
        }

        /// <summary>显示指定子视图；若尚未注册则自动注册到本面板。</summary>
        public void ShowSubView(UISubViewBase subView, UIPanelDataBase data = null)
        {
            if (subView == null)
            {
                return;
            }

            RegisterSubView(subView);
            subView.Show(data);
        }

        /// <summary>隐藏指定子视图。</summary>
        public void HideSubView(UISubViewBase subView)
        {
            subView?.Hide();
        }

        /// <summary>隐藏全部已托管子视图。</summary>
        public void HideAllSubViews()
        {
            for (int i = 0; i < _subViews.Count; i++)
            {
                if (_subViews[i] != null)
                {
                    _subViews[i].Hide();
                }
            }
        }

        /// <summary>主动释放全部已托管子视图；运行时会在 <see cref="OnDestroy"/> 中自动调用。</summary>
        public void DisposeSubViews()
        {
            for (int i = _subViews.Count - 1; i >= 0; i--)
            {
                if (_subViews[i] != null)
                {
                    _subViews[i].DisposeInternal();
                }
            }

            _subViews.Clear();
        }

        protected virtual void OnDestroy()
        {
            DisposeSubViews();
        }

        #endregion

        protected bool TryGetPanelData<T>(UIPanelDataBase data, out T typedData) where T : UIPanelDataBase
        {
            typedData = null;
            if (data == null)
            {
                Debug.LogError(
                    $"[UIPanelBase] Panel data is null. Panel={GetType().Name}, Expected={typeof(T).Name}");
                return false;
            }

            typedData = data as T;
            if (typedData != null)
            {
                return true;
            }

            Debug.LogError(
                $"[UIPanelBase] Panel data type mismatch. Panel={GetType().Name}, Expected={typeof(T).Name}, Actual={data.GetType().Name}");
            return false;
        }

        protected void CloseSelf()
        {
            if (IsMultiInstance)
            {
                UIKit.CloseInstance(this);
                return;
            }

            UIKit.ClosePanel(GetType());
        }
    }
}
