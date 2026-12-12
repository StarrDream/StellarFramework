using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

namespace StellarFramework.UI
{
    /// <summary>
    /// UIKit 运行时管理器。
    /// 负责 UIRoot、Panel 缓存、异步并发加载、面板栈和加载策略生命周期。
    /// </summary>
    /// <remarks>
    /// UIKit 本身不决定资源系统，通过 <see cref="IUILoadStrategy"/> 与 Resources/ResKit/Addressables/YooAsset 解耦。
    /// 同步 API 只有在当前加载策略声明 SupportSyncLoad=true 时可用；不确定时优先使用 Async API。
    /// </remarks>
    [Singleton("Managers/UIKit", SingletonLifeCycle.Global, false)]
    public partial class UIKit : MonoSingleton<UIKit>
    {
        private const string UI_ROOT_NAME = "UIRoot";
        private static Func<UIKitSettings, IUILoadStrategy> _defaultLoadStrategyFactory =
            settings => new ResourcesUILoadStrategy(settings);

        private IUILoadStrategy _loadStrategy;
        private UIKitSettings _settings;
        private bool _isInitialized;
        private bool _isInitializing;
        private bool _isDisposed;

        /// <summary>初始化后实例化出的 UIRoot 根 Canvas。</summary>
        public Canvas RootCanvas { get; private set; }
        /// <summary>常驻 UI 使用的 Static Canvas。</summary>
        public Canvas StaticCanvas { get; private set; }
        /// <summary>常规页面/弹窗使用的 Dynamic Canvas。</summary>
        public Canvas DynamicCanvas { get; private set; }
        /// <summary>UIRoot 上的 CanvasScaler。</summary>
        public CanvasScaler RootScaler { get; private set; }
        /// <summary>UIRoot 中配置的 UI Camera；Overlay 模式下可以为空。</summary>
        public Camera UICamera { get; private set; }

        private readonly Dictionary<UIPanelBase.PanelLayer, Transform> _layers =
            new Dictionary<UIPanelBase.PanelLayer, Transform>();

        private readonly Dictionary<UIPanelBase.PanelCanvasRole, Dictionary<UIPanelBase.PanelLayer, Transform>>
            _roleLayers =
                new Dictionary<UIPanelBase.PanelCanvasRole, Dictionary<UIPanelBase.PanelLayer, Transform>>();

        private readonly Dictionary<
                UIPanelBase.PanelCanvasRole,
                Dictionary<UIPanelBase.PanelLayoutRegion, Dictionary<UIPanelBase.PanelLayer, Transform>>>
            _roleRegionLayers =
                new Dictionary<
                    UIPanelBase.PanelCanvasRole,
                    Dictionary<UIPanelBase.PanelLayoutRegion, Dictionary<UIPanelBase.PanelLayer, Transform>>>();

        private readonly Dictionary<Type, UIPanelBase> _panelCache =
            new Dictionary<Type, UIPanelBase>();

        private readonly Dictionary<Type, string> _panelNames =
            new Dictionary<Type, string>();

        private readonly Dictionary<Type, UniTaskCompletionSource<UIPanelBase>> _panelLoadingTasks =
            new Dictionary<Type, UniTaskCompletionSource<UIPanelBase>>();

        private readonly List<UIPanelBase> _panelStack = new List<UIPanelBase>(16);

        /// <summary>
        /// 正在执行 OnClose 的面板类型集合，用于拦截级联递归关闭。
        /// </summary>
        private readonly HashSet<Type> _closingPanels = new HashSet<Type>();

        private CancellationTokenSource _destroyCts = new CancellationTokenSource();
        private bool _stackCallbacksRegistered;

        #region 配置与初始化

        /// <summary>
        /// 在初始化前注入明确的加载策略。
        /// 初始化开始后不能再切换策略。
        /// </summary>
        public void Configure(IUILoadStrategy loadStrategy)
        {
            if (_isInitialized || _isInitializing)
            {
                Debug.LogError(
                    $"[UIKit] Configure 失败: UIKit 已初始化或正在初始化, CurrentStrategy={_loadStrategy?.GetType().Name ?? "null"}, NewStrategy={loadStrategy?.GetType().Name ?? "null"}");
                return;
            }

            if (loadStrategy == null)
            {
                Debug.LogError("[UIKit] Configure 失败: 传入的加载策略为空");
                return;
            }

            _loadStrategy = loadStrategy;
        }

        /// <summary>
        /// 在初始化前应用 UIKitSettings，并通过默认策略工厂创建加载策略。
        /// </summary>
        public void Configure(UIKitSettings settings)
        {
            if (_isInitialized || _isInitializing)
            {
                Debug.LogError("[UIKit] Configure failed: UIKit is already initialized or initializing.");
                return;
            }

            _settings = settings != null ? settings : UIKitSettings.LoadOrCreateDefault();
            _loadStrategy = CreateDefaultLoadStrategy(_settings);
        }

        /// <summary>
        /// 同步初始化 UIRoot。
        /// 当前策略必须支持同步加载。
        /// </summary>
        public void Init()
        {
            if (_isDisposed)
            {
                Debug.LogError("[UIKit] Init 失败: UIKit 已销毁");
                return;
            }

            if (_isInitialized)
            {
                return;
            }

            if (_isInitializing)
            {
                Debug.LogError("[UIKit] Init 失败: 当前正在初始化中");
                return;
            }

            _isInitializing = true;
            EnsureDefaultStrategy();

            if (_loadStrategy == null)
            {
                Debug.LogError("[UIKit] Init 失败: 加载策略为空");
                _isInitializing = false;
                return;
            }

            GameObject rootPrefab = _loadStrategy.LoadUIRoot();
            if (rootPrefab == null)
            {
                Debug.LogError($"[UIKit] Init 失败: UIRoot 加载为空, Strategy={_loadStrategy.GetType().Name}");
                _isInitializing = false;
                return;
            }

            if (!SetupUIRoot(rootPrefab))
            {
                Debug.LogError(
                    $"[UIKit] Init 失败: UIRoot 结构非法, Strategy={_loadStrategy.GetType().Name}, Prefab={rootPrefab.name}");
                _isInitializing = false;
                return;
            }

            _isInitialized = true;
            _isInitializing = false;
            RegisterStackCallbacks();
            LogKit.Log($"[UIKit] 同步初始化完成, Strategy={_loadStrategy.GetType().Name}");
        }

        /// <summary>
        /// 异步初始化 UIRoot。
        /// 重复调用已初始化实例会直接返回；并发初始化调用不会启动第二份加载。
        /// </summary>
        public async UniTask InitAsync()
        {
            if (_isDisposed)
            {
                Debug.LogError("[UIKit] InitAsync 失败: UIKit 已销毁");
                return;
            }

            if (_isInitialized)
            {
                return;
            }

            if (_isInitializing)
            {
                return;
            }

            _isInitializing = true;
            try
            {
                EnsureDefaultStrategy();

                if (_loadStrategy == null)
                {
                    Debug.LogError("[UIKit] InitAsync 失败: 加载策略为空");
                    return;
                }

                GameObject rootPrefab = await _loadStrategy.LoadUIRootAsync(_destroyCts.Token);

                if (_isDisposed || this == null)
                {
                    return;
                }

                if (rootPrefab == null)
                {
                    Debug.LogError($"[UIKit] InitAsync 失败: UIRoot 加载为空, Strategy={_loadStrategy.GetType().Name}");
                    return;
                }

                if (!SetupUIRoot(rootPrefab))
                {
                    Debug.LogError(
                        $"[UIKit] InitAsync 失败: UIRoot 结构非法, Strategy={_loadStrategy.GetType().Name}, Prefab={rootPrefab.name}");
                    return;
                }

                _isInitialized = true;
                RegisterStackCallbacks();
                LogKit.Log($"[UIKit] 异步初始化完成, Strategy={_loadStrategy.GetType().Name}");
            }
            catch (OperationCanceledException)
            {
                if (!_isDisposed)
                {
                    LogKit.LogWarning("[UIKit] InitAsync 被取消");
                }
            }
            finally
            {
                _isInitializing = false;
            }
        }

        private void EnsureDefaultStrategy()
        {
            if (_loadStrategy != null)
            {
                return;
            }

            _settings = _settings != null ? _settings : UIKitSettings.LoadOrCreateDefault();
            _loadStrategy = CreateDefaultLoadStrategy(_settings);
        }

        /// <summary>
        /// 注册默认加载策略工厂。
        /// Adapter 可在启动阶段用此入口替换 Resources 默认策略，而不修改 UIKit Core。
        /// </summary>
        public static void RegisterDefaultLoadStrategyFactory(Func<UIKitSettings, IUILoadStrategy> factory)
        {
            if (factory == null)
            {
                Debug.LogError("[UIKit] RegisterDefaultLoadStrategyFactory failed: factory is null.");
                return;
            }

            _defaultLoadStrategyFactory = factory;
        }

        private static IUILoadStrategy CreateDefaultLoadStrategy(UIKitSettings settings)
        {
            return _defaultLoadStrategyFactory != null
                ? _defaultLoadStrategyFactory.Invoke(settings)
                : new ResourcesUILoadStrategy(settings);
        }

        private bool SetupUIRoot(GameObject rootPrefab)
        {
            if (rootPrefab == null)
            {
                Debug.LogError("[UIKit] SetupUIRoot 失败: rootPrefab 为空");
                return false;
            }

            if (RootCanvas != null)
            {
                Debug.LogError(
                    $"[UIKit] SetupUIRoot 失败: 已存在 UIRoot, CurrentCanvas={RootCanvas.gameObject.name}, NewPrefab={rootPrefab.name}");
                return false;
            }

            GameObject rootGo = Instantiate(rootPrefab);
            rootGo.name = UI_ROOT_NAME;

            Canvas rootCanvas = rootGo.GetComponent<Canvas>();
            CanvasScaler rootScaler = rootGo.GetComponent<CanvasScaler>();
            Camera uiCamera = rootGo.GetComponentInChildren<Camera>(true);

            if (rootCanvas == null)
            {
                Debug.LogError(
                    $"[UIKit] SetupUIRoot 失败: UIRoot 缺少 Canvas, GameObject={rootGo.name}, Prefab={rootPrefab.name}");
                Destroy(rootGo);
                return false;
            }

            Dictionary<UIPanelBase.PanelLayer, Transform> dynamicLayers;
            Dictionary<UIPanelBase.PanelLayer, Transform> staticLayers;
            if (!BuildLayerMap(rootGo.transform, UIPanelBase.PanelCanvasRole.Dynamic, out dynamicLayers) ||
                !BuildLayerMap(rootGo.transform, UIPanelBase.PanelCanvasRole.Static, out staticLayers))
            {
                Debug.LogError($"[UIKit] SetupUIRoot failed: UIRoot layer structure is invalid. Prefab={rootPrefab.name}");
                Destroy(rootGo);
                return false;
            }

            Dictionary<UIPanelBase.PanelLayer, Transform> dynamicSafeLayers =
                BuildSafeAreaLayerMap(
                    rootGo.transform,
                    UIPanelBase.PanelCanvasRole.Dynamic,
                    dynamicLayers);
            Dictionary<UIPanelBase.PanelLayer, Transform> staticSafeLayers =
                BuildSafeAreaLayerMap(
                    rootGo.transform,
                    UIPanelBase.PanelCanvasRole.Static,
                    staticLayers);

            rootGo.transform.SetParent(null, false);
            DontDestroyOnLoad(rootGo);

            RootCanvas = rootCanvas;
            DynamicCanvas = FindRoleCanvas(rootGo.transform, UIPanelBase.PanelCanvasRole.Dynamic) ?? rootCanvas;
            StaticCanvas = FindRoleCanvas(rootGo.transform, UIPanelBase.PanelCanvasRole.Static) ?? rootCanvas;
            RootScaler = rootScaler;
            UICamera = uiCamera;

            _layers.Clear();
            foreach (KeyValuePair<UIPanelBase.PanelLayer, Transform> pair in dynamicLayers)
            {
                _layers[pair.Key] = pair.Value;
            }

            _roleLayers.Clear();
            _roleLayers[UIPanelBase.PanelCanvasRole.Dynamic] = dynamicLayers;
            _roleLayers[UIPanelBase.PanelCanvasRole.Static] = staticLayers;

            _roleRegionLayers.Clear();
            _roleRegionLayers[UIPanelBase.PanelCanvasRole.Dynamic] =
                new Dictionary<UIPanelBase.PanelLayoutRegion, Dictionary<UIPanelBase.PanelLayer, Transform>>
                {
                    [UIPanelBase.PanelLayoutRegion.FullScreen] = dynamicLayers,
                    [UIPanelBase.PanelLayoutRegion.SafeArea] = dynamicSafeLayers
                };
            _roleRegionLayers[UIPanelBase.PanelCanvasRole.Static] =
                new Dictionary<UIPanelBase.PanelLayoutRegion, Dictionary<UIPanelBase.PanelLayer, Transform>>
                {
                    [UIPanelBase.PanelLayoutRegion.FullScreen] = staticLayers,
                    [UIPanelBase.PanelLayoutRegion.SafeArea] = staticSafeLayers
                };

            return true;
        }

        private bool BuildLayerMap(Transform root, UIPanelBase.PanelCanvasRole role,
            out Dictionary<UIPanelBase.PanelLayer, Transform> layerMap)
        {
            layerMap = new Dictionary<UIPanelBase.PanelLayer, Transform>();
            Transform roleRoot = FindRoleRoot(root, role);
            if (roleRoot == null)
            {
                roleRoot = root;
            }

            Transform layerRoot = roleRoot.Find("FullScreenRoot") ?? roleRoot;

            foreach (UIPanelBase.PanelLayer layer in Enum.GetValues(typeof(UIPanelBase.PanelLayer)))
            {
                string layerName = layer.ToString();
                Transform layerTrans = layerRoot.Find(layerName);
                if (layerTrans == null && layerRoot != roleRoot)
                {
                    layerTrans = roleRoot.Find(layerName);
                }
                if (layerTrans == null && roleRoot != root)
                {
                    layerTrans = root.Find(layerName);
                }

                if (layerTrans == null)
                {
                    Debug.LogError(
                        $"[UIKit] Missing layer. Role={role}, Layer={layerName}, Root={root.gameObject.name}");
                    return false;
                }

                layerMap[layer] = layerTrans;
            }

            return true;
        }

        private Dictionary<UIPanelBase.PanelLayer, Transform> BuildSafeAreaLayerMap(
            Transform root,
            UIPanelBase.PanelCanvasRole role,
            Dictionary<UIPanelBase.PanelLayer, Transform> fullScreenFallback)
        {
            Transform roleRoot = FindRoleRoot(root, role) ?? root;
            Transform safeAreaRoot = roleRoot.Find("SafeAreaRoot");
            if (safeAreaRoot == null)
            {
                return fullScreenFallback;
            }

            var safeMap = new Dictionary<UIPanelBase.PanelLayer, Transform>();
            foreach (UIPanelBase.PanelLayer layer in Enum.GetValues(typeof(UIPanelBase.PanelLayer)))
            {
                Transform layerTrans = safeAreaRoot.Find(layer.ToString());
                if (layerTrans == null)
                {
                    Debug.LogWarning(
                        $"[UIKit] SafeAreaRoot exists but layer is missing. Role={role}, Layer={layer}. " +
                        "SafeArea panels fall back to FullScreen layers.");
                    return fullScreenFallback;
                }

                safeMap[layer] = layerTrans;
            }

            return safeMap;
        }

        private static Canvas FindRoleCanvas(Transform root, UIPanelBase.PanelCanvasRole role)
        {
            Transform roleRoot = FindRoleRoot(root, role);
            return roleRoot != null ? roleRoot.GetComponent<Canvas>() : null;
        }

        private static Transform FindRoleRoot(Transform root, UIPanelBase.PanelCanvasRole role)
        {
            if (root == null)
            {
                return null;
            }

            switch (role)
            {
                case UIPanelBase.PanelCanvasRole.Static:
                    return root.Find("StaticCanvas") ?? root.Find("Static");
                case UIPanelBase.PanelCanvasRole.Dynamic:
                    return root.Find("DynamicCanvas") ?? root.Find("Dynamic");
                default:
                    return null;
            }
        }

        /// <summary>
        /// 设置 UIRoot 的参考分辨率与 MatchWidthOrHeight。
        /// 仅在初始化完成、RootScaler 有效后调用。
        /// </summary>
        public void SetResolution(Vector2 resolution, float matchWidthOrHeight)
        {
            if (RootScaler == null)
            {
                Debug.LogError(
                    $"[UIKit] SetResolution 失败: RootScaler 为空, Resolution={resolution}, Match={matchWidthOrHeight}");
                return;
            }

            RootScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            RootScaler.referenceResolution = resolution;
            RootScaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            RootScaler.matchWidthOrHeight = matchWidthOrHeight;
        }

        #endregion

        #region 静态公开 API

        /// <summary>
        /// 同步打开 TPanel。等价于 <see cref="OpenPanel{TPanel}"/>。
        /// 已缓存但关闭的面板会复用原实例并再次调用 OnOpen。
        /// </summary>
        public static TPanel Open<TPanel>(UIPanelDataBase data = null) where TPanel : UIPanelBase
        {
            return OpenPanel<TPanel>(data);
        }

        /// <summary>
        /// 异步打开 TPanel。等价于 <see cref="OpenPanelAsync{TPanel}"/>。
        /// 同类型并发首次加载会共享一个加载任务。
        /// </summary>
        public static UniTask<TPanel> OpenAsync<TPanel>(UIPanelDataBase data = null) where TPanel : UIPanelBase
        {
            return OpenPanelAsync<TPanel>(data);
        }

        /// <summary>
        /// 同步打开面板并压入 UIKit 栈。
        /// 全屏面板会使被遮挡的下层面板进入 Pause/隐藏状态。
        /// </summary>
        public static TPanel Push<TPanel>(UIPanelDataBase data = null) where TPanel : UIPanelBase
        {
            TPanel panel = OpenPanel<TPanel>(data);
            if (panel != null && TryGetRuntimeInstance(nameof(Push), typeof(TPanel), out UIKit instance))
            {
                instance.PushToStack(panel);
            }

            return panel;
        }

        /// <summary>
        /// 异步打开面板并压入 UIKit 栈。
        /// </summary>
        public static async UniTask<TPanel> PushAsync<TPanel>(UIPanelDataBase data = null)
            where TPanel : UIPanelBase
        {
            TPanel panel = await OpenPanelAsync<TPanel>(data);
            if (panel != null && TryGetRuntimeInstance(nameof(PushAsync), typeof(TPanel), out UIKit instance))
            {
                instance.PushToStack(panel);
            }

            return panel;
        }

        /// <summary>
        /// 关闭当前栈顶 Panel，并恢复新的栈顶可见状态。
        /// </summary>
        public static void Pop()
        {
            if (!TryGetRuntimeInstance(nameof(Pop), null, out UIKit instance))
            {
                return;
            }

            instance.TryPop();
        }

        /// <summary>
        /// 连续弹出栈顶 Panel，直到 TPanel 成为目标栈位置。
        /// </summary>
        public static void PopTo<TPanel>() where TPanel : UIPanelBase
        {
            if (!TryGetRuntimeInstance(nameof(PopTo), typeof(TPanel), out UIKit instance))
            {
                return;
            }

            instance.TryPopTo<TPanel>();
        }

        /// <summary>
        /// 清空 UIKit 面板栈，并按正常 Close 语义处理栈内 Panel。
        /// </summary>
        public static void ClearStack()
        {
            if (!TryGetRuntimeInstance(nameof(ClearStack), null, out UIKit instance))
            {
                return;
            }

            instance.ClearStackInternal();
        }

        /// <summary>
        /// 关闭 TPanel。destroyOnClose=false 时仅隐藏并保留缓存实例。
        /// </summary>
        public static void Close<TPanel>() where TPanel : UIPanelBase
        {
            ClosePanel<TPanel>();
        }

        /// <summary>
        /// 异步关闭 TPanel：先播放 <see cref="UIPanelBase.PlayCloseAnimationAsync"/>（期间保持防点穿锁），完成后隐藏或销毁。
        /// </summary>
        public static UniTask CloseAsync<TPanel>() where TPanel : UIPanelBase
        {
            return ClosePanelAsync<TPanel>();
        }

        /// <summary>
        /// 按泛型异步关闭 Panel（先播关闭动画，再执行标准关闭流程）。
        /// </summary>
        public static UniTask ClosePanelAsync<TPanel>() where TPanel : UIPanelBase
        {
            return ClosePanelAsync(typeof(TPanel));
        }

        /// <summary>
        /// 按运行时 Type 异步关闭 Panel。
        /// </summary>
        public static async UniTask ClosePanelAsync(Type panelType)
        {
            if (Instance == null)
            {
                Debug.LogError($"[UIKit] ClosePanelAsync 失败: UIKit 实例为空, PanelType={panelType?.Name ?? "null"}");
                return;
            }

            await Instance.ClosePanelInternalAsync(panelType);
        }

        /// <summary>
        /// 同步预加载 TPanel，只创建并缓存，不调用 OnOpen。
        /// </summary>
        public static TPanel Preload<TPanel>() where TPanel : UIPanelBase
        {
            return PreloadPanel<TPanel>();
        }

        /// <summary>
        /// 异步预加载 TPanel，只创建并缓存，不调用 OnOpen。
        /// </summary>
        public static UniTask<TPanel> PreloadAsync<TPanel>() where TPanel : UIPanelBase
        {
            return PreloadPanelAsync<TPanel>();
        }

        /// <summary>
        /// 捕获 UIKit 当前诊断快照。
        /// </summary>
        public static UIKitRuntimeSnapshot TakeSnapshot()
        {
            return Instance != null
                ? Instance.CreateSnapshot()
                : UIKitRuntimeSnapshot.Empty("UIKit instance is null");
        }

        /// <summary>
        /// 将当前 UIKit 快照输出到 LogKit。
        /// </summary>
        public static void LogSnapshot()
        {
            LogKit.Log(TakeSnapshot().ToMultilineString());
        }

        /// <summary>
        /// 重复执行指定 Panel 的打开/关闭，用于开发期缓存和生命周期压力检查。
        /// </summary>
        /// <remarks>这是诊断 API，不应放入正式业务流程。</remarks>
        public static async UniTask<UIKitRuntimeSnapshot> StressOpenCloseAsync<TPanel>(
            int iterations,
            UIPanelDataBase data = null,
            int yieldEvery = 1,
            CancellationToken cancellationToken = default)
            where TPanel : UIPanelBase
        {
            if (iterations < 0)
            {
                Debug.LogError($"[UIKit] StressOpenCloseAsync failed: iterations must be >= 0, Value={iterations}");
                return TakeSnapshot();
            }

            for (int i = 0; i < iterations; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                TPanel panel = await OpenAsync<TPanel>(data);
                if (panel == null)
                {
                    Debug.LogError(
                        $"[UIKit] StressOpenCloseAsync stopped: panel open failed, Panel={typeof(TPanel).Name}, Iteration={i + 1}/{iterations}");
                    break;
                }

                Close<TPanel>();

                if (yieldEvery > 0 && (i + 1) % yieldEvery == 0)
                {
                    await UniTask.Yield(cancellationToken);
                }
            }

            UIKitRuntimeSnapshot snapshot = TakeSnapshot();
            LogKit.Log(snapshot.ToMultilineString());
            return snapshot;
        }

        /// <summary>
        /// 同步打开指定 Panel。
        /// 若 Panel 已缓存则复用，否则通过加载策略创建。
        /// </summary>
        public static TPanel OpenPanel<TPanel>(UIPanelDataBase data = null) where TPanel : UIPanelBase
        {
            return TryGetRuntimeInstance(nameof(OpenPanel), typeof(TPanel), out UIKit instance)
                ? instance.OpenPanelInternalSync<TPanel>(data)
                : null;
        }

        /// <summary>
        /// 异步打开指定 Panel。
        /// 同类型并发首次加载会等待同一个创建任务，避免重复实例化。
        /// </summary>
        public static async UniTask<TPanel> OpenPanelAsync<TPanel>(UIPanelDataBase data = null)
            where TPanel : UIPanelBase
        {
            if (!TryGetRuntimeInstance(nameof(OpenPanelAsync), typeof(TPanel), out UIKit instance))
            {
                return null;
            }

            return await instance.OpenPanelInternalAsync<TPanel>(data);
        }

        /// <summary>
        /// 同步创建并缓存指定 Panel，但保持未打开状态。
        /// </summary>
        public static TPanel PreloadPanel<TPanel>() where TPanel : UIPanelBase
        {
            return TryGetRuntimeInstance(nameof(PreloadPanel), typeof(TPanel), out UIKit instance)
                ? instance.GetOrLoadPanelInternalSync<TPanel>()
                : null;
        }

        /// <summary>
        /// 异步创建并缓存指定 Panel，但保持未打开状态。
        /// </summary>
        public static async UniTask<TPanel> PreloadPanelAsync<TPanel>() where TPanel : UIPanelBase
        {
            if (!TryGetRuntimeInstance(nameof(PreloadPanelAsync), typeof(TPanel), out UIKit instance))
            {
                return null;
            }

            return await instance.GetOrLoadPanelInternalAsync<TPanel>();
        }

        /// <summary>
        /// 返回已经缓存的 TPanel，不触发加载。
        /// 未创建时返回 null。
        /// </summary>
        public static TPanel GetPanel<TPanel>() where TPanel : UIPanelBase
        {
            if (Instance == null)
            {
                Debug.LogError($"[UIKit] GetPanel 失败: UIKit 实例为空, Panel={typeof(TPanel).Name}");
                return null;
            }

            if (Instance._panelCache.TryGetValue(typeof(TPanel), out UIPanelBase panel))
            {
                return panel as TPanel;
            }

            return null;
        }

        /// <summary>
        /// 对已缓存 Panel 调用 OnRefresh。
        /// 不存在缓存实例时记录错误，不会隐式创建。
        /// </summary>
        public static void RefreshPanel<TPanel>(UIPanelDataBase data) where TPanel : UIPanelBase
        {
            if (Instance == null)
            {
                Debug.LogError($"[UIKit] RefreshPanel 失败: UIKit 实例为空, Panel={typeof(TPanel).Name}");
                return;
            }

            Instance.RefreshPanelInternal(typeof(TPanel), data);
        }

        /// <summary>
        /// 按 TPanel 类型关闭 Panel。
        /// </summary>
        public static void ClosePanel<TPanel>() where TPanel : UIPanelBase
        {
            if (Instance == null)
            {
                Debug.LogError($"[UIKit] ClosePanel 失败: UIKit 实例为空, Panel={typeof(TPanel).Name}");
                return;
            }

            Instance.ClosePanelInternal(typeof(TPanel));
        }

        /// <summary>
        /// 按运行时 Type 关闭 Panel。
        /// </summary>
        public static void ClosePanel(Type panelType)
        {
            if (Instance == null)
            {
                Debug.LogError($"[UIKit] ClosePanel(Type) 失败: UIKit 实例为空, PanelType={panelType?.Name ?? "null"}");
                return;
            }

            Instance.ClosePanelInternal(panelType);
        }

        /// <summary>
        /// 关闭所有已缓存 Panel。
        /// destroyOnClose=false 的面板仍会留在缓存中。
        /// </summary>
        public static void CloseAllPanels()
        {
            if (Instance == null)
            {
                Debug.LogError("[UIKit] CloseAllPanels 失败: UIKit 实例为空");
                return;
            }

            CloseAllInstances();
            List<Type> keys = new List<Type>(Instance._panelCache.Keys);
            for (int i = 0; i < keys.Count; i++)
            {
                Instance.ClosePanelInternal(keys[i]);
            }
        }

        /// <summary>
        /// 强制关闭并销毁全部 Panel，同时释放对应加载策略句柄。
        /// </summary>
        /// <remarks>
        /// 适合测试、场景体系重置或 UIKit 彻底清理；普通页面切换优先使用 Close/Pop。
        /// </remarks>
        public static void DestroyAllPanels()
        {
            if (Instance == null)
            {
                Debug.LogError("[UIKit] DestroyAllPanels 失败: UIKit 实例为空");
                return;
            }

            List<Type> keys = new List<Type>(Instance._panelCache.Keys);
            for (int i = 0; i < keys.Count; i++)
            {
                Type panelType = keys[i];
                if (!Instance._panelCache.TryGetValue(panelType, out UIPanelBase panel) || panel == null)
                {
                    continue;
                }

                // 跳过正在执行 OnClose 的面板，避免双重关闭。
                if (Instance._closingPanels.Contains(panelType))
                {
                    continue;
                }

                if (panel.gameObject.activeSelf)
                {
                    // 与 ClosePanelInternal 一致：OnClose 期间标记为"关闭中"，
                    // 防止 OnPanelClosedGlobal 订阅者在回调中再次关闭同一面板导致双重关闭/递归。
                    Instance._closingPanels.Add(panelType);
                    try
                    {
                        panel.OnClose();
                    }
                    finally
                    {
                        Instance._closingPanels.Remove(panelType);
                    }

                    // OnClose 中可能销毁了面板，必须检查后再访问 CanvasGroup / gameObject。
                    if (panel == null)
                    {
                        Instance._panelCache.Remove(panelType);
                        Instance._panelNames.Remove(panelType);
                        continue;
                    }

                    panel.CanvasGroup.interactable = false;
                    panel.CanvasGroup.blocksRaycasts = false;
                    panel.gameObject.SetActive(false);
                }

                if (Instance._panelNames.TryGetValue(panelType, out string panelName))
                {
                    Instance._loadStrategy?.UnloadPanelPrefab(panelName);
                }

                Instance.HideOrDestroyModalBackdrop(panel, destroy: true);
                if (panel.gameObject != null)
                {
                    Destroy(panel.gameObject);
                }
            }

            Instance.ClearMultiInstancePanels();
            Instance._panelCache.Clear();
            Instance._panelNames.Clear();
            Instance._panelLoadingTasks.Clear();
            Instance._layerNextOrderOffset.Clear();

            LogKit.Log("[UIKit] 已强制销毁所有面板并清理缓存");
        }

        #endregion

        #region 内部逻辑 - 获取或加载

        private TPanel GetOrLoadPanelInternalSync<TPanel>() where TPanel : UIPanelBase
        {
            if (!EnsureReadyForSync(typeof(TPanel), "GetOrLoadPanel"))
            {
                return null;
            }

            if (_panelCache.TryGetValue(typeof(TPanel), out UIPanelBase cachedPanel))
            {
                return cachedPanel as TPanel;
            }

            return CreatePanelSync<TPanel>();
        }

        private async UniTask<TPanel> GetOrLoadPanelInternalAsync<TPanel>() where TPanel : UIPanelBase
        {
            if (!EnsureReadyForAsync(typeof(TPanel), "GetOrLoadPanelAsync"))
            {
                return null;
            }

            Type panelType = typeof(TPanel);

            if (_panelCache.TryGetValue(panelType, out UIPanelBase cachedPanel))
            {
                return cachedPanel as TPanel;
            }

            if (_panelLoadingTasks.TryGetValue(panelType, out UniTaskCompletionSource<UIPanelBase> loadingTask))
            {
                UIPanelBase existingLoadingPanel = await loadingTask.Task;
                return existingLoadingPanel as TPanel;
            }

            UniTaskCompletionSource<UIPanelBase> loadingSource = new UniTaskCompletionSource<UIPanelBase>();
            _panelLoadingTasks[panelType] = loadingSource;

            UIPanelBase createdPanel = null;
            try
            {
                createdPanel = await CreatePanelAsyncInternal<TPanel>(_destroyCts.Token);
                loadingSource.TrySetResult(createdPanel);
            }
            catch (OperationCanceledException)
            {
                loadingSource.TrySetCanceled();
                return null;
            }
            catch (Exception ex)
            {
                loadingSource.TrySetException(ex);
                throw;
            }
            finally
            {
                _panelLoadingTasks.Remove(panelType);
            }

            if (_isDisposed || this == null)
            {
                return null;
            }

            return createdPanel as TPanel;
        }

        #endregion

        #region 内部逻辑 - 打开

        private TPanel OpenPanelInternalSync<TPanel>(UIPanelDataBase data) where TPanel : UIPanelBase
        {
            TPanel panel = GetOrLoadPanelInternalSync<TPanel>();
            if (panel == null)
            {
                Debug.LogError(
                    $"[UIKit] OpenPanel 失败: 面板创建失败, Panel={typeof(TPanel).Name}, DataType={data?.GetType().Name ?? "null"}");
                return null;
            }

            OpenExistingPanel(panel, data);
            return panel;
        }

        private async UniTask<TPanel> OpenPanelInternalAsync<TPanel>(UIPanelDataBase data) where TPanel : UIPanelBase
        {
            BeginInputTransition();
            try
            {
                TPanel panel = await GetOrLoadPanelInternalAsync<TPanel>();
                if (_isDisposed || this == null)
                {
                    return null;
                }

                if (panel == null)
                {
                    Debug.LogError(
                        $"[UIKit] OpenPanelAsync 失败: 面板创建失败, Panel={typeof(TPanel).Name}, DataType={data?.GetType().Name ?? "null"}");
                    return null;
                }

                OpenExistingPanel(panel, data);
                await RunOpenAnimationSafeAsync(panel, _destroyCts != null ? _destroyCts.Token : CancellationToken.None);
                return panel;
            }
            finally
            {
                EndInputTransition();
            }
        }

        private void OpenExistingPanel(UIPanelBase panel, UIPanelDataBase data)
        {
            if (panel == null)
            {
                Debug.LogError($"[UIKit] OpenExistingPanel 失败: panel 为空, DataType={data?.GetType().Name ?? "null"}");
                return;
            }

            if (!panel.gameObject.activeSelf)
            {
                panel.gameObject.SetActive(true);
            }

            ApplyPanelSortingOrder(panel);
            AttachOrShowModalBackdrop(panel);
            panel.transform.SetAsLastSibling();
            panel.CanvasGroup.alpha = 1f;
            panel.CanvasGroup.interactable = true;
            panel.CanvasGroup.blocksRaycasts = true;
            panel.OnOpen(data);
        }

        private static async UniTask RunOpenAnimationSafeAsync(UIPanelBase panel, CancellationToken token)
        {
            if (panel == null)
            {
                return;
            }

            try
            {
                await panel.PlayOpenAnimationAsync(token);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                Debug.LogError($"[UIKit] PlayOpenAnimationAsync 异常: Panel={panel.GetType().Name}, Exception={ex.Message}");
            }
        }

        private static async UniTask RunCloseAnimationSafeAsync(UIPanelBase panel, CancellationToken token)
        {
            if (panel == null || !panel.gameObject.activeSelf)
            {
                return;
            }

            if (panel.CanvasGroup != null)
            {
                panel.CanvasGroup.interactable = false;
                panel.CanvasGroup.blocksRaycasts = false;
            }

            try
            {
                await panel.PlayCloseAnimationAsync(token);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                Debug.LogError($"[UIKit] PlayCloseAnimationAsync 异常: Panel={panel.GetType().Name}, Exception={ex.Message}");
            }
        }

        #endregion

        #region 内部逻辑 - 刷新

        private void RefreshPanelInternal(Type panelType, UIPanelDataBase data)
        {
            if (panelType == null)
            {
                Debug.LogError(
                    $"[UIKit] RefreshPanelInternal 失败: panelType 为空, DataType={data?.GetType().Name ?? "null"}");
                return;
            }

            if (!_panelCache.TryGetValue(panelType, out UIPanelBase panel) || panel == null)
            {
                Debug.LogError(
                    $"[UIKit] RefreshPanelInternal 失败: 面板未缓存, Panel={panelType.Name}, DataType={data?.GetType().Name ?? "null"}");
                return;
            }

            panel.OnRefresh(data);
        }

        #endregion

        #region 内部逻辑 - 关闭

        private async UniTask ClosePanelInternalAsync(Type panelType)
        {
            if (panelType == null || !_panelCache.TryGetValue(panelType, out UIPanelBase panel) || panel == null)
            {
                return;
            }

            if (_closingPanels.Contains(panelType))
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

            ClosePanelInternal(panelType);
        }

        private void ClosePanelInternal(Type panelType)
        {
            if (panelType == null)
            {
                Debug.LogError("[UIKit] ClosePanelInternal 失败: panelType 为空");
                return;
            }

            if (!_panelCache.TryGetValue(panelType, out UIPanelBase panel) || panel == null)
            {
                return;
            }

            // 防重入：OnClose 触发 OnPanelClosedGlobal 时，若订阅者再次关闭同类型面板，
            // 直接拦截，避免级联递归导致栈溢出。
            if (_closingPanels.Contains(panelType))
            {
                return;
            }

            if (panel.gameObject.activeSelf)
            {
                _closingPanels.Add(panelType);
                try
                {
                    panel.OnClose();

                    // OnClose 中可能销毁了面板（如 DestroyOnClose 或业务代码 Destroy），
                    // 必须检查后再访问 CanvasGroup / gameObject，否则 NRE / MissingReferenceException。
                    if (panel == null)
                    {
                        _panelCache.Remove(panelType);
                        _panelNames.Remove(panelType);
                        return;
                    }

                    panel.CanvasGroup.interactable = false;
                    panel.CanvasGroup.blocksRaycasts = false;
                    panel.gameObject.SetActive(false);
                }
                finally
                {
                    _closingPanels.Remove(panelType);
                }
            }

            RemoveFromStack(panel);

            if (!panel.DestroyOnClose)
            {
                HideOrDestroyModalBackdrop(panel, destroy: false);
                return;
            }

            HideOrDestroyModalBackdrop(panel, destroy: true);
            if (_panelNames.TryGetValue(panelType, out string panelName))
            {
                _loadStrategy?.UnloadPanelPrefab(panelName);
                _panelNames.Remove(panelType);
            }

            _panelCache.Remove(panelType);
            Destroy(panel.gameObject);
        }

        #endregion

        #region 内部逻辑 - 创建面板

        private TPanel CreatePanelSync<TPanel>() where TPanel : UIPanelBase
        {
            Type panelType = typeof(TPanel);
            string panelName = panelType.Name;

            GameObject prefab = _loadStrategy.LoadPanelPrefab(panelName);
            if (prefab == null)
            {
                Debug.LogError(
                    $"[UIKit] CreatePanelSync 失败: Prefab 加载为空, Panel={panelName}, Strategy={_loadStrategy?.GetType().Name ?? "null"}");
                return null;
            }

            return CreatePanelFromPrefab<TPanel>(prefab, panelName);
        }

        private async UniTask<UIPanelBase> CreatePanelAsyncInternal<TPanel>(CancellationToken token)
            where TPanel : UIPanelBase
        {
            Type panelType = typeof(TPanel);
            string panelName = panelType.Name;

            GameObject prefab = await _loadStrategy.LoadPanelPrefabAsync(panelName, token);
            if (token.IsCancellationRequested || _isDisposed || this == null)
            {
                return null;
            }

            if (prefab == null)
            {
                Debug.LogError(
                    $"[UIKit] CreatePanelAsync 失败: Prefab 加载为空, Panel={panelName}, Strategy={_loadStrategy?.GetType().Name ?? "null"}");
                return null;
            }

            return CreatePanelFromPrefab<TPanel>(prefab, panelName);
        }

        private TPanel CreatePanelFromPrefab<TPanel>(GameObject prefab, string panelName) where TPanel : UIPanelBase
        {
            TPanel panel = InstantiatePanelComponent<TPanel>(prefab, panelName, isMultiInstance: false);
            if (panel == null)
            {
                return null;
            }

            Type panelType = typeof(TPanel);
            _panelCache[panelType] = panel;
            _panelNames[panelType] = panelName;
            return panel;
        }

        private TPanel InstantiatePanelComponent<TPanel>(GameObject prefab, string panelName, bool isMultiInstance)
            where TPanel : UIPanelBase
        {
            if (_isDisposed)
            {
                return null;
            }

            if (prefab == null)
            {
                Debug.LogError($"[UIKit] CreatePanelFromPrefab 失败: prefab 为空, Panel={panelName}");
                return null;
            }

            GameObject go = Instantiate(prefab);
            go.name = panelName;

            TPanel panel = go.GetComponent<TPanel>();
            if (panel == null)
            {
                Debug.LogError($"[UIKit] CreatePanelFromPrefab 失败: 预制体缺少目标组件, Panel={panelName}, GameObject={go.name}");
                Destroy(go);
                return null;
            }

            if (!TryGetLayer(
                    panel.CanvasRole,
                    panel.LayoutRegion,
                    panel.Layer,
                    out Transform layerTrans) ||
                layerTrans == null)
            {
                Debug.LogError(
                    $"[UIKit] CreatePanelFromPrefab 失败: 层级不存在, Panel={panelName}, " +
                    $"CanvasRole={panel.CanvasRole}, LayoutRegion={panel.LayoutRegion}, Layer={panel.Layer}");
                Destroy(go);
                return null;
            }

            go.transform.SetParent(layerTrans, false);

            RectTransform rt = panel.RectTransform;
            if (rt == null)
            {
                Debug.LogError(
                    $"[UIKit] CreatePanelFromPrefab 失败: RectTransform 获取为空, Panel={panelName}, GameObject={go.name}");
                Destroy(go);
                return null;
            }

            rt.FillParent();
            rt.localPosition = Vector3.zero;
            go.SetActive(false);

            panel.IsMultiInstance = isMultiInstance;
            panel.OnInit();
            return panel;
        }

        private bool TryGetLayer(
            UIPanelBase.PanelCanvasRole role,
            UIPanelBase.PanelLayoutRegion region,
            UIPanelBase.PanelLayer layer,
            out Transform layerTrans)
        {
            layerTrans = null;
            if (_roleRegionLayers.TryGetValue(
                    role,
                    out Dictionary<
                        UIPanelBase.PanelLayoutRegion,
                        Dictionary<UIPanelBase.PanelLayer, Transform>> regionMap) &&
                regionMap.TryGetValue(
                    region,
                    out Dictionary<UIPanelBase.PanelLayer, Transform> layerMap) &&
                layerMap.TryGetValue(layer, out layerTrans) &&
                layerTrans != null)
            {
                return true;
            }

            if (_roleLayers.TryGetValue(role, out Dictionary<UIPanelBase.PanelLayer, Transform> roleMap) &&
                roleMap.TryGetValue(layer, out layerTrans) &&
                layerTrans != null)
            {
                return true;
            }

            return _layers.TryGetValue(layer, out layerTrans) && layerTrans != null;
        }

        #endregion

        #region 内部逻辑 - 堆栈

        private void RegisterStackCallbacks()
        {
            if (_stackCallbacksRegistered)
            {
                return;
            }

            UIPanelBase.OnPanelClosedGlobal += HandlePanelClosed;
            _stackCallbacksRegistered = true;
        }

        private void UnregisterStackCallbacks()
        {
            if (!_stackCallbacksRegistered)
            {
                return;
            }

            UIPanelBase.OnPanelClosedGlobal -= HandlePanelClosed;
            _stackCallbacksRegistered = false;
        }

        private void PushToStack(UIPanelBase panel)
        {
            if (panel == null)
            {
                LogKit.LogError("[UIKit] PushToStack 失败: panel 为空");
                return;
            }

            CleanupInvalidStackPanels();

            int existedIndex = _panelStack.IndexOf(panel);
            if (existedIndex >= 0)
            {
                _panelStack.RemoveAt(existedIndex);
            }

            _panelStack.Add(panel);
            EvaluateStackVisibility();
        }

        private void RemoveFromStack(UIPanelBase panel)
        {
            if (panel == null)
            {
                return;
            }

            CleanupInvalidStackPanels();

            if (_panelStack.Remove(panel))
            {
                EvaluateStackVisibility();
            }
        }

        private UIPanelBase PeekStack()
        {
            CleanupInvalidStackPanels();

            if (_panelStack.Count == 0)
            {
                return null;
            }

            return _panelStack[_panelStack.Count - 1];
        }

        private bool TryPop()
        {
            UIPanelBase top = PeekStack();
            if (top == null)
            {
                LogKit.LogWarning("[UIKit] Pop skipped: stack is empty.");
                return false;
            }

            ClosePanel(top.GetType());
            return true;
        }

        private bool TryPopTo<TPanel>() where TPanel : UIPanelBase
        {
            CleanupInvalidStackPanels();

            if (_panelStack.Count == 0)
            {
                LogKit.LogWarning($"[UIKit] PopTo skipped: stack is empty, TargetPanel={typeof(TPanel).Name}");
                return false;
            }

            for (int i = _panelStack.Count - 1; i >= 0; i--)
            {
                UIPanelBase panel = _panelStack[i];
                if (panel == null)
                {
                    continue;
                }

                if (panel is TPanel)
                {
                    EvaluateStackVisibility();
                    return true;
                }

                ClosePanel(panel.GetType());
            }

            LogKit.LogWarning($"[UIKit] PopTo failed: target panel was not found in stack. TargetPanel={typeof(TPanel).Name}");
            return false;
        }

        private void ClearStackInternal()
        {
            CleanupInvalidStackPanels();

            if (_panelStack.Count == 0)
            {
                LogKit.LogWarning("[UIKit] ClearStack skipped: stack is empty.");
                return;
            }

            for (int i = _panelStack.Count - 1; i >= 0; i--)
            {
                UIPanelBase panel = _panelStack[i];
                if (panel == null)
                {
                    continue;
                }

                ClosePanel(panel.GetType());
            }

            _panelStack.Clear();
        }

        private void HandlePanelClosed(UIPanelBase panel)
        {
            RemoveFromStack(panel);
        }

        private void EvaluateStackVisibility()
        {
            CleanupInvalidStackPanels();

            int topFullscreenIndex = -1;
            for (int i = _panelStack.Count - 1; i >= 0; i--)
            {
                UIPanelBase panel = _panelStack[i];
                if (panel == null)
                {
                    continue;
                }

                if (panel.IsFullScreen)
                {
                    topFullscreenIndex = i;
                    break;
                }
            }

            for (int i = 0; i < _panelStack.Count; i++)
            {
                UIPanelBase panel = _panelStack[i];
                if (panel == null)
                {
                    continue;
                }

                bool visible = topFullscreenIndex < 0 || i >= topFullscreenIndex;
                ApplyStackVisible(panel, visible);
            }
        }

        private void ApplyStackVisible(UIPanelBase panel, bool visible)
        {
            if (panel == null)
            {
                return;
            }

            CanvasGroup group = panel.CanvasGroup;
            if (group == null)
            {
                LogKit.LogError(
                    $"[UIKit] ApplyStackVisible 失败: CanvasGroup 为空, Panel={panel.GetType().Name}, TriggerObject={panel.gameObject.name}, Visible={visible}");
                return;
            }

            bool wasVisible = group.alpha > 0.01f;

            group.alpha = visible ? 1f : 0f;
            group.interactable = visible;
            group.blocksRaycasts = visible;

            if (visible && !wasVisible)
            {
                panel.OnResume();
            }
            else if (!visible && wasVisible)
            {
                panel.OnPause();
            }
        }

        private void CleanupInvalidStackPanels()
        {
            for (int i = _panelStack.Count - 1; i >= 0; i--)
            {
                UIPanelBase panel = _panelStack[i];
                if (panel == null || panel.gameObject == null)
                {
                    _panelStack.RemoveAt(i);
                }
            }
        }

        #endregion

        #region 诊断

        private UIKitRuntimeSnapshot CreateSnapshot()
        {
            UIKitRuntimeSnapshot snapshot = new UIKitRuntimeSnapshot
            {
                IsInitialized = _isInitialized,
                IsInitializing = _isInitializing,
                IsDisposed = _isDisposed,
                HasRootCanvas = RootCanvas != null,
                HasStaticCanvas = StaticCanvas != null,
                HasDynamicCanvas = DynamicCanvas != null,
                IsInputBlocked = _activeTransitionCount > 0,
                LoadStrategyName = _loadStrategy != null ? _loadStrategy.GetType().Name : "null"
            };

            foreach (KeyValuePair<Type, UIPanelBase> pair in _panelCache)
            {
                string panelName = pair.Key != null ? pair.Key.Name : "null";
                snapshot.CachedPanels.Add(panelName);

                UIPanelBase panel = pair.Value;
                if (panel != null && panel.gameObject != null && panel.gameObject.activeSelf)
                {
                    snapshot.ActivePanels.Add(panelName);
                }
            }

            for (int i = 0; i < _multiInstancePanels.Count; i++)
            {
                UIPanelBase multiPanel = _multiInstancePanels[i];
                if (multiPanel != null && multiPanel.gameObject != null && multiPanel.gameObject.activeSelf)
                {
                    snapshot.ActiveMultiInstancePanels.Add(multiPanel.GetType().Name);
                }
            }

            foreach (Type loadingType in _panelLoadingTasks.Keys)
            {
                snapshot.LoadingPanels.Add(loadingType != null ? loadingType.Name : "null");
            }

            snapshot.CachedPanels.Sort(StringComparer.Ordinal);
            snapshot.ActivePanels.Sort(StringComparer.Ordinal);
            snapshot.LoadingPanels.Sort(StringComparer.Ordinal);
            snapshot.ActiveMultiInstancePanels.Sort(StringComparer.Ordinal);
            return snapshot;
        }

        #endregion

        #region 内部逻辑 - 校验

        private bool EnsureReadyForSync(Type panelType, string apiName)
        {
            if (_isDisposed)
            {
                Debug.LogError($"[UIKit] {apiName} 失败: UIKit 已销毁, Panel={panelType?.Name ?? "null"}");
                return false;
            }

            if (!_isInitialized)
            {
                Debug.LogError($"[UIKit] {apiName} 失败: UIKit 未初始化, Panel={panelType?.Name ?? "null"}");
                return false;
            }

            if (_loadStrategy == null)
            {
                Debug.LogError($"[UIKit] {apiName} 失败: 加载策略为空, Panel={panelType?.Name ?? "null"}");
                return false;
            }

            if (!_loadStrategy.SupportSyncLoad)
            {
                Debug.LogError(
                    $"[UIKit] {apiName} 失败: 当前加载策略不支持同步加载, Panel={panelType?.Name ?? "null"}, Strategy={_loadStrategy.GetType().Name}");
                return false;
            }

            return true;
        }

        private bool EnsureReadyForAsync(Type panelType, string apiName)
        {
            if (_isDisposed)
            {
                Debug.LogError($"[UIKit] {apiName} 失败: UIKit 已销毁, Panel={panelType?.Name ?? "null"}");
                return false;
            }

            if (!_isInitialized)
            {
                Debug.LogError($"[UIKit] {apiName} 失败: UIKit 未初始化, Panel={panelType?.Name ?? "null"}");
                return false;
            }

            if (_loadStrategy == null)
            {
                Debug.LogError($"[UIKit] {apiName} 失败: 加载策略为空, Panel={panelType?.Name ?? "null"}");
                return false;
            }

            return true;
        }

        #endregion

        protected override void OnDestroy()
        {
            _isDisposed = true;
            UnregisterStackCallbacks();

            if (_destroyCts != null)
            {
                _destroyCts.Cancel();
                _destroyCts.Dispose();
                _destroyCts = null;
            }

            if (_loadStrategy != null)
            {
                _loadStrategy.ReleaseAll();
                _loadStrategy = null;
            }

            if (RootCanvas != null && RootCanvas.gameObject != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(RootCanvas.gameObject);
                }
                else
                {
                    DestroyImmediate(RootCanvas.gameObject);
                }
            }

            ClearMultiInstancePanels();
            ClearModalAndOrderState();

            _panelLoadingTasks.Clear();
            _panelCache.Clear();
            _panelNames.Clear();
            _panelStack.Clear();
            _closingPanels.Clear();
            _layers.Clear();
            _roleLayers.Clear();
            _roleRegionLayers.Clear();

            RootCanvas = null;
            StaticCanvas = null;
            DynamicCanvas = null;
            RootScaler = null;
            UICamera = null;

            base.OnDestroy();
        }

        private static bool TryGetRuntimeInstance(string apiName, Type panelType, out UIKit instance)
        {
            instance = Instance;
            if (instance != null)
            {
                return true;
            }

            Debug.LogError($"[UIKit] {apiName} 失败: UIKit 实例为空, Panel={panelType?.Name ?? "null"}");
            return false;
        }
    }
}
