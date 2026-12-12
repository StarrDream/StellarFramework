using System;
using System.Collections.Generic;
using UnityEngine;

namespace StellarFramework.UI
{
    /// <summary>
    /// 融合 MSV 架构与 UIKit 生命周期的面板基类。
    /// 面板打开时自动执行 <see cref="OnBind"/>，关闭或销毁时自动执行 <see cref="OnUnbind"/> 并清理所有托管注销回调，
    /// 让业务 UI 零样板代码即可遵守“View 只读 Model + 调用 Service”边界。
    /// </summary>
    /// <remarks>
    /// 仅暴露 <see cref="IReadOnlyArchitecture"/>，业务子类通过 <c>this.GetReadOnlyModel&lt;T&gt;()</c> 读取状态，
    /// 通过 <c>this.GetService&lt;T&gt;()</c> 触发操作。
    /// </remarks>
    public abstract class StellarUIPanel : UIPanelBase, IView
    {
        private readonly List<Action> _cleanupActions = new List<Action>();
        private bool _isViewBound;

        /// <summary>该面板所属的只读 MSV 架构入口。</summary>
        public abstract IReadOnlyArchitecture Architecture { get; }

        /// <summary>面板打开时触发，用于订阅只读 Model 或事件。</summary>
        public abstract void OnBind();

        /// <summary>面板关闭或销毁时触发，用于解除自定义订阅。</summary>
        public abstract void OnUnbind();

        /// <summary>
        /// 注册一个随面板关闭/销毁自动执行的清理动作（例如注销事件或 Bindable 监听）。
        /// </summary>
        protected void RegisterCleanup(Action cleanupAction)
        {
            if (cleanupAction != null)
            {
                _cleanupActions.Add(cleanupAction);
            }
        }

        /// <summary>
        /// 注册一个随面板关闭/销毁自动释放的 <see cref="IDisposable"/> 资源（例如 <c>ResScope</c>）。
        /// </summary>
        protected void RegisterCleanup(IDisposable disposable)
        {
            if (disposable != null)
            {
                _cleanupActions.Add(disposable.Dispose);
            }
        }

        /// <inheritdoc />
        public override void OnOpen(UIPanelDataBase data)
        {
            base.OnOpen(data);
            EnsureUnbound();
            OnBind();
            _isViewBound = true;
        }

        /// <inheritdoc />
        public override void OnClose()
        {
            EnsureUnbound();
            base.OnClose();
        }

        protected override void OnDestroy()
        {
            EnsureUnbound();
            base.OnDestroy();
        }

        private void EnsureUnbound()
        {
            if (_isViewBound)
            {
                _isViewBound = false;
                OnUnbind();
            }

            if (_cleanupActions.Count == 0)
            {
                return;
            }

            for (int i = _cleanupActions.Count - 1; i >= 0; i--)
            {
                try
                {
                    _cleanupActions[i]?.Invoke();
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[StellarUIPanel] 执行清理动作异常: Panel={GetType().Name}, Exception={ex.Message}");
                }
            }

            _cleanupActions.Clear();
        }
    }
}
