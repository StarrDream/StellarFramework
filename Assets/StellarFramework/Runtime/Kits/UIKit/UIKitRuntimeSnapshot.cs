using System.Collections.Generic;
using System.Text;

namespace StellarFramework.UI
{
    /// <summary>
    /// UIKit 当前运行状态的只读快照。
    /// 用于调试、自动测试和现场问题诊断，不参与 UI 业务状态。
    /// </summary>
    public sealed class UIKitRuntimeSnapshot
    {
        /// <summary>UIKit 是否已经完成初始化。</summary>
        public bool IsInitialized;
        /// <summary>UIKit 是否正处于初始化过程中。</summary>
        public bool IsInitializing;
        /// <summary>UIKit 实例是否已进入销毁状态。</summary>
        public bool IsDisposed;
        /// <summary>是否存在有效 RootCanvas。</summary>
        public bool HasRootCanvas;
        /// <summary>是否存在 StaticCanvas。</summary>
        public bool HasStaticCanvas;
        /// <summary>是否存在 DynamicCanvas。</summary>
        public bool HasDynamicCanvas;
        /// <summary>当前是否处于异步过渡/动画输入保护锁状态。</summary>
        public bool IsInputBlocked;
        /// <summary>当前加载策略类型名。</summary>
        public string LoadStrategyName;
        /// <summary>当前已创建并缓存的单例 Panel 类型名。</summary>
        public readonly List<string> CachedPanels = new List<string>();
        /// <summary>当前处于激活状态的单例 Panel 类型名。</summary>
        public readonly List<string> ActivePanels = new List<string>();
        /// <summary>当前正在异步加载的 Panel 类型名。</summary>
        public readonly List<string> LoadingPanels = new List<string>();
        /// <summary>当前存活的多实例 Panel 类型名。</summary>
        public readonly List<string> ActiveMultiInstancePanels = new List<string>();

        /// <summary>缓存 Panel 数量。</summary>
        public int CachedPanelCount => CachedPanels.Count;
        /// <summary>激活 Panel 数量。</summary>
        public int ActivePanelCount => ActivePanels.Count;
        /// <summary>异步加载中的 Panel 数量。</summary>
        public int LoadingPanelCount => LoadingPanels.Count;
        /// <summary>激活中的多实例 Panel 数量。</summary>
        public int ActiveMultiInstanceCount => ActiveMultiInstancePanels.Count;

        /// <summary>
        /// 创建一个未绑定 UIKit 实例的空快照。
        /// </summary>
        public static UIKitRuntimeSnapshot Empty(string reason)
        {
            return new UIKitRuntimeSnapshot
            {
                LoadStrategyName = reason
            };
        }

        /// <summary>
        /// 生成人类可读的多行诊断文本。
        /// </summary>
        public string ToMultilineString()
        {
            StringBuilder builder = new StringBuilder(256);
            builder.Append("[UIKitSnapshot] ");
            builder.Append("Initialized=").Append(IsInitialized);
            builder.Append(", Initializing=").Append(IsInitializing);
            builder.Append(", Disposed=").Append(IsDisposed);
            builder.Append(", Strategy=").Append(string.IsNullOrEmpty(LoadStrategyName) ? "null" : LoadStrategyName);
            builder.Append(", Root=").Append(HasRootCanvas);
            builder.Append(", StaticCanvas=").Append(HasStaticCanvas);
            builder.Append(", DynamicCanvas=").Append(HasDynamicCanvas);
            builder.Append(", Cached=").Append(CachedPanelCount);
            builder.Append(", Active=").Append(ActivePanelCount);
            builder.Append(", Loading=").Append(LoadingPanelCount);
            builder.Append(", MultiInstance=").Append(ActiveMultiInstanceCount);
            builder.Append(", InputBlocked=").Append(IsInputBlocked);
            builder.AppendLine();
            builder.Append("  CachedPanels: ").AppendLine(FormatList(CachedPanels));
            builder.Append("  ActivePanels: ").AppendLine(FormatList(ActivePanels));
            builder.Append("  LoadingPanels: ").AppendLine(FormatList(LoadingPanels));
            if (ActiveMultiInstancePanels.Count > 0)
            {
                builder.Append("  MultiInstancePanels: ").AppendLine(FormatList(ActiveMultiInstancePanels));
            }
            return builder.ToString();
        }

        /// <inheritdoc />
        public override string ToString()
        {
            return ToMultilineString();
        }

        private static string FormatList(List<string> values)
        {
            return values == null || values.Count == 0 ? "(none)" : string.Join(", ", values);
        }
    }
}
