using System;
using System.Collections;
using UnityEngine;

namespace StellarFramework
{
    /// <summary>
    /// 标准化游戏启动生命周期阶段。
    /// </summary>
    public enum StellarBootstrapState
    {
        Idle = 0,
        Booting = 1,
        Running = 2,
        Failed = 3,
        ShutDown = 4
    }

    /// <summary>
    /// StellarFramework 统一启动基类（Golden Path）。
    /// 按固定顺序编排：日志 → 基础设施与配置 → 资源/热更初始化 → MSV 架构初始化 → 进入首界面/首场景，
    /// 并在退出或销毁时按逆序释放架构与资源，消除各项目手写启动顺序的踩坑成本。
    /// </summary>
    /// <remarks>
    /// 本类位于 Runtime Core，零外部包依赖（使用原生协程驱动异步步骤）；子类可按项目已安装的 Kit 自由组合接入。
    /// </remarks>
    public abstract class StellarBootstrapBase : MonoBehaviour
    {
        [Tooltip("启用后启动宿主对象跨场景常驻。")]
        [SerializeField] private bool dontDestroyOnLoad = true;

        [Tooltip("是否在 Start 时自动启动引导流程；测试或自定义时机启动时可关闭后手动调用 StartBootstrap()。")]
        [SerializeField] private bool autoStart = true;

        private IDisposable _architecture;
        private bool _hasShutDown;

        /// <summary>当前启动器状态。</summary>
        public StellarBootstrapState State { get; private set; } = StellarBootstrapState.Idle;

        /// <summary>启动失败时记录的异常；正常运行时为 null。</summary>
        public Exception LastError { get; private set; }

        protected virtual void Awake()
        {
            if (dontDestroyOnLoad && Application.isPlaying)
            {
                DontDestroyOnLoad(gameObject);
            }
        }

        protected virtual void Start()
        {
            if (autoStart)
            {
                StartBootstrap();
            }
        }

        /// <summary>启动标准引导流程。已启动或正在启动时重复调用会被安全忽略。</summary>
        public void StartBootstrap()
        {
            if (State != StellarBootstrapState.Idle)
            {
                return;
            }

            StartCoroutine(RunBootstrapRoutine());
        }

        private IEnumerator RunBootstrapRoutine()
        {
            State = StellarBootstrapState.Booting;
            LastError = null;

            if (!TryExecuteSync(OnConfigureLogging, nameof(OnConfigureLogging))) yield break;
            if (!TryExecuteSync(OnConfigureServices, nameof(OnConfigureServices))) yield break;

            IEnumerator resourceStep = null;
            try
            {
                resourceStep = OnInitializeResources();
            }
            catch (Exception ex)
            {
                FailBootstrap(nameof(OnInitializeResources), ex);
                yield break;
            }

            if (resourceStep != null)
            {
                while (true)
                {
                    object current;
                    try
                    {
                        if (!resourceStep.MoveNext()) break;
                        current = resourceStep.Current;
                    }
                    catch (Exception ex)
                    {
                        FailBootstrap(nameof(OnInitializeResources), ex);
                        yield break;
                    }

                    yield return current;
                }
            }

            try
            {
                _architecture = OnCreateAndInitArchitecture();
            }
            catch (Exception ex)
            {
                FailBootstrap(nameof(OnCreateAndInitArchitecture), ex);
                yield break;
            }

            IEnumerator readyStep = null;
            try
            {
                readyStep = OnGameReady();
            }
            catch (Exception ex)
            {
                FailBootstrap(nameof(OnGameReady), ex);
                yield break;
            }

            if (readyStep != null)
            {
                while (true)
                {
                    object current;
                    try
                    {
                        if (!readyStep.MoveNext()) break;
                        current = readyStep.Current;
                    }
                    catch (Exception ex)
                    {
                        FailBootstrap(nameof(OnGameReady), ex);
                        yield break;
                    }

                    yield return current;
                }
            }

            State = StellarBootstrapState.Running;
        }

        /// <summary>步骤 1：配置日志级别、模块 Channel 与可选真机文件日志。</summary>
        protected virtual void OnConfigureLogging()
        {
        }

        /// <summary>步骤 2：配置 SettingsKit / SaveKit / HttpKit / AudioKit / LocalizationKit 等基础服务。</summary>
        protected virtual void OnConfigureServices()
        {
        }

        /// <summary>步骤 3：初始化 ResKit 后端、可选内容/代码热更新及首屏资源预加载。</summary>
        protected virtual IEnumerator OnInitializeResources()
        {
            yield break;
        }

        /// <summary>
        /// 步骤 4：初始化项目 MSV <see cref="Architecture{T}"/> 并返回其 <see cref="IDisposable"/> 实例，
        /// 退出时由基类统一调用 Dispose。
        /// </summary>
        protected virtual IDisposable OnCreateAndInitArchitecture()
        {
            return null;
        }

        /// <summary>步骤 5：架构就绪后进入首界面（例如初始化 UIKit 并打开首页 Panel）或切换主场景。</summary>
        protected virtual IEnumerator OnGameReady()
        {
            yield break;
        }

        /// <summary>启动任一阶段抛出未处理异常时回调，便于展示兜底弹窗或上报错误。</summary>
        protected virtual void OnBootstrapFailed(string stageName, Exception exception)
        {
            Debug.LogError($"[StellarBootstrap] 启动失败于阶段 {stageName}: {exception}");
        }

        /// <summary>应用退出或宿主销毁时触发，用于释放自定义资源（执行于架构 Dispose 之前）。</summary>
        protected virtual void OnShutdown()
        {
        }

        protected virtual void OnApplicationQuit()
        {
            ShutdownInternal();
        }

        protected virtual void OnDestroy()
        {
            ShutdownInternal();
        }

        /// <summary>显式执行幂等关闭流程。</summary>
        public void Shutdown()
        {
            ShutdownInternal();
        }

        private void ShutdownInternal()
        {
            if (_hasShutDown)
            {
                return;
            }

            _hasShutDown = true;

            try
            {
                OnShutdown();
            }
            catch (Exception ex)
            {
                Debug.LogError($"[StellarBootstrap] OnShutdown 异常: {ex}");
            }

            if (_architecture != null)
            {
                try
                {
                    _architecture.Dispose();
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[StellarBootstrap] Architecture Dispose 异常: {ex}");
                }

                _architecture = null;
            }

            State = StellarBootstrapState.ShutDown;
        }

        private bool TryExecuteSync(Action action, string stageName)
        {
            try
            {
                action?.Invoke();
                return true;
            }
            catch (Exception ex)
            {
                FailBootstrap(stageName, ex);
                return false;
            }
        }

        private void FailBootstrap(string stageName, Exception exception)
        {
            LastError = exception;
            State = StellarBootstrapState.Failed;
            OnBootstrapFailed(stageName, exception);
        }
    }
}
