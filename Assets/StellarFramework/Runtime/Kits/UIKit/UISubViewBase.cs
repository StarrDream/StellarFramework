using UnityEngine;

namespace StellarFramework.UI
{
    /// <summary>
    /// UIPanelBase 下属子视图 / 页签基类。
    /// 注册到宿主面板后，会自动跟随宿主面板执行初始化、隐藏和销毁清理，避免子页签泄漏监听或残留状态。
    /// </summary>
    public abstract class UISubViewBase : MonoBehaviour
    {
        /// <summary>所属宿主面板。</summary>
        public UIPanelBase OwnerPanel { get; private set; }

        /// <summary>是否已完成首次初始化。</summary>
        public bool IsInitialized { get; private set; }

        /// <summary>当前是否处于显示状态。</summary>
        public bool IsShown { get; private set; }

        /// <summary>是否已释放。</summary>
        public bool IsDisposed { get; private set; }

        internal void AttachToPanel(UIPanelBase owner)
        {
            OwnerPanel = owner;
            if (!IsInitialized)
            {
                IsInitialized = true;
                OnInit();
            }
        }

        /// <summary>显示该子视图并触发 <see cref="OnShow"/>。</summary>
        public void Show(UIPanelDataBase data = null)
        {
            if (IsDisposed)
            {
                return;
            }

            if (!IsInitialized)
            {
                IsInitialized = true;
                OnInit();
            }

            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }

            IsShown = true;
            OnShow(data);
        }

        /// <summary>隐藏该子视图并触发 <see cref="OnHide"/>。</summary>
        public void Hide()
        {
            if (!IsShown && !gameObject.activeSelf)
            {
                return;
            }

            if (IsShown)
            {
                IsShown = false;
                OnHide();
            }

            if (gameObject != null && gameObject.activeSelf)
            {
                gameObject.SetActive(false);
            }
        }

        internal void DisposeInternal()
        {
            if (IsDisposed)
            {
                return;
            }

            if (IsShown)
            {
                IsShown = false;
                OnHide();
            }

            IsDisposed = true;
            OnDispose();
            OwnerPanel = null;
        }

        protected virtual void OnDestroy()
        {
            DisposeInternal();
        }

        /// <summary>首次绑定到宿主面板时调用一次。</summary>
        protected virtual void OnInit()
        {
        }

        /// <summary>每次显示该子视图时调用。</summary>
        protected virtual void OnShow(UIPanelDataBase data)
        {
        }

        /// <summary>每次隐藏或宿主面板关闭时调用。</summary>
        protected virtual void OnHide()
        {
        }

        /// <summary>宿主面板销毁时调用，用于释放持久资源或订阅。</summary>
        protected virtual void OnDispose()
        {
        }
    }
}
