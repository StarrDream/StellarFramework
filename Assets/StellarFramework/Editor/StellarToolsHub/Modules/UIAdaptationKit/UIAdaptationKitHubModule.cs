using System;
using System.Collections.Generic;
using System.Linq;
using StellarFramework.UI.Adaptation;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace StellarFramework.Editor.Modules
{
    [StellarTool("UIAdaptationKit", "框架核心", 5,
        RequiredAssemblyNames = new[]
        {
            "StellarFramework.UIAdaptationKit"
        })]
    public sealed class UIAdaptationKitHubModule : ToolModule
    {
        private UIAdaptationProfile _profile;
        private GameObject _targetRoot;
        private int _previewWidth = 1920;
        private int _previewHeight = 1080;
        private Vector4 _safeInsets;
        private bool _previewCutoutEnabled;
        private Rect _previewCutout;
        private RectTransform _variantRoot;
        private string _variantBreakpointId = "default";
        private Vector2 _validationScroll;
        private readonly List<string> _validationIssues = new List<string>();

        public override string Icon => "d_RectTransformBlueprint";
        public override string Description =>
            L("独立 UI 多尺寸适配：Safe Area、Cutout 精确避让、自动降级、Aspect Breakpoint、屏幕预览与布局风险检查。",
                "Standalone multi-resolution UI adaptation: Safe Area, precise cutout avoidance, automatic fallback, Aspect Breakpoints, device preview, and layout risk validation.");

        public override void OnSelectionChange()
        {
            if (Selection.activeGameObject != null)
            {
                _targetRoot = Selection.activeGameObject;
            }
        }

        public override void OnGUI()
        {
            DrawProfileSection();
            DrawPreviewSection();
            DrawControllerSection();
            DrawLayoutVariantSection();
            DrawValidationSection();
        }

        private void DrawProfileSection()
        {
            Section(L("适配配置 (Adaptation Profile)", "Adaptation Profile"));
            _profile = (UIAdaptationProfile)EditorGUILayout.ObjectField(
                L("配置文件", "Profile"),
                _profile,
                typeof(UIAdaptationProfile),
                false);

            if (_profile == null)
            {
                EditorGUILayout.HelpBox(
                    L("创建 UIAdaptationProfile 后可配置设计分辨率、默认 Match、Safe Area 与 Aspect Breakpoints。",
                        "Create a UIAdaptationProfile to configure design resolution, default Match, Safe Area, and Aspect Breakpoints."),
                    MessageType.Info);
                if (PrimaryButton(L("创建推荐 Adaptation Profile", "Create Recommended Adaptation Profile"), GUILayout.Height(28)))
                {
                    CreateRecommendedProfile();
                }
                return;
            }

            EditorGUILayout.LabelField(L("设计分辨率", "Design Resolution"), _profile.DesignResolution.ToString());
            EditorGUILayout.LabelField(
                L("默认 Match", "Default Match"),
                _profile.DefaultMatchWidthOrHeight.ToString("0.00"));
            EditorGUILayout.LabelField(
                L("安全区 (Safe Area)", "Safe Area"),
                _profile.ApplySafeArea ? L("已启用", "Enabled") : L("已禁用", "Disabled"));
            EditorGUILayout.LabelField(L("断点数量", "Breakpoints"), _profile.Breakpoints.Count.ToString());
        }

        private void DrawPreviewSection()
        {
            Section(L("设备预览 (Device Preview)", "Device Preview"));
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("16:9"))
                {
                    SetPreview(1920, 1080);
                }
                if (GUILayout.Button("20:9"))
                {
                    SetPreview(2400, 1080);
                }
                if (GUILayout.Button("4:3"))
                {
                    SetPreview(2048, 1536);
                }
                if (GUILayout.Button(L("19.5:9 竖屏", "19.5:9 Portrait")))
                {
                    SetPreview(1170, 2532);
                }
            }

            _previewWidth = Mathf.Max(1, EditorGUILayout.IntField(L("宽度", "Width"), _previewWidth));
            _previewHeight = Mathf.Max(1, EditorGUILayout.IntField(L("高度", "Height"), _previewHeight));
            _safeInsets = EditorGUILayout.Vector4Field(
                new GUIContent(L("安全区内边距 左/下/右/上", "Safe Insets L/B/R/T")),
                _safeInsets);

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField(L("挖孔/刘海预览 (Cutout Preview)", "Cutout Preview"), EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(L("无", "None")))
                {
                    _previewCutoutEnabled = false;
                }
                if (GUILayout.Button(L("居中挖孔", "Center Punch")))
                {
                    SetCutoutPreset(0.50f, 0.94f, 0.08f, 0.06f);
                }
                if (GUILayout.Button(L("灵动岛", "Dynamic Island")))
                {
                    SetCutoutPreset(0.50f, 0.92f, 0.24f, 0.07f);
                }
                if (GUILayout.Button(L("左侧挖孔", "Left Punch")))
                {
                    SetCutoutPreset(0.10f, 0.94f, 0.08f, 0.06f);
                }
            }

            _previewCutoutEnabled = EditorGUILayout.Toggle(
                L("启用模拟挖孔", "Enable Simulated Cutout"),
                _previewCutoutEnabled);
            if (_previewCutoutEnabled)
            {
                Vector4 cutout = EditorGUILayout.Vector4Field(
                    new GUIContent(L("挖孔区域 X/Y/W/H (px)", "Cutout X/Y/W/H (px)")),
                    new Vector4(
                        _previewCutout.x,
                        _previewCutout.y,
                        _previewCutout.width,
                        _previewCutout.height));
                _previewCutout = new Rect(
                    cutout.x,
                    cutout.y,
                    Mathf.Max(0f, cutout.z),
                    Mathf.Max(0f, cutout.w));
            }

            if (_profile == null)
            {
                return;
            }

            UIAdaptationBreakpoint breakpoint =
                _profile.ResolveBreakpoint(_previewWidth, _previewHeight, out float match);
            string breakpointName = breakpoint == null ? L("(默认)", "(Default)") : breakpoint.Id;
            float shapeAspect = UIAdaptationProfile.CalculateShapeAspect(
                _previewWidth,
                _previewHeight);
            UIAdaptationOrientation orientation = UIAdaptationProfile.ResolveOrientation(
                _previewWidth,
                _previewHeight);
            EditorGUILayout.HelpBox(
                L("长宽比={0:0.###}  方向={1}  断点={2}  Match={3:0.00}",
                    "Shape Aspect={0:0.###}  Orientation={1}  Breakpoint={2}  Match={3:0.00}",
                    shapeAspect,
                    orientation,
                    breakpointName,
                    match),
                MessageType.Info);

            Rect safeArea = BuildPreviewSafeArea();
            Vector2 anchorMin = new Vector2(
                safeArea.xMin / _previewWidth,
                safeArea.yMin / _previewHeight);
            Vector2 anchorMax = new Vector2(
                safeArea.xMax / _previewWidth,
                safeArea.yMax / _previewHeight);
            EditorGUILayout.LabelField(
                L("SafeArea 锚点", "SafeArea Anchors"),
                $"{anchorMin.x:0.###},{anchorMin.y:0.###} -> {anchorMax.x:0.###},{anchorMax.y:0.###}");
            EditorGUILayout.LabelField(
                L("模拟挖孔区域", "Simulated Cutouts"),
                _previewCutoutEnabled ? _previewCutout.ToString() : L("(无)", "(None)"));
        }

        private void DrawControllerSection()
        {
            Section(L("UIRoot 配置", "UIRoot"));
            if (PrimaryButton(L("一键创建独立 UIAdaptation Root", "Create Standalone UIAdaptation Root"), GUILayout.Height(30)))
            {
                CreateStandaloneAdaptationRoot();
            }

            _targetRoot = (GameObject)EditorGUILayout.ObjectField(
                L("目标根节点", "Target Root"),
                _targetRoot,
                typeof(GameObject),
                true);

            if (_targetRoot == null)
            {
                return;
            }

            UIAdaptationController controller = _targetRoot.GetComponent<UIAdaptationController>();
            CanvasScaler scaler = _targetRoot.GetComponent<CanvasScaler>();
            RectTransform[] safeAreaRoots = FindSafeAreaRoots(_targetRoot.transform);

            EditorGUILayout.LabelField("CanvasScaler", scaler == null ? L("缺失", "Missing") : L("正常", "OK"));
            EditorGUILayout.LabelField(
                L("适配控制器", "Adaptation Controller"),
                controller == null ? L("缺失", "Missing") : L("正常", "OK"));
            EditorGUILayout.LabelField(
                L("SafeArea 根节点", "SafeArea Roots"),
                safeAreaRoots.Length == 0
                    ? L("缺失", "Missing")
                    : string.Join(", ", safeAreaRoots.Select(root => BuildPath(_targetRoot.transform, root))));

            UICutoutAwareLayout[] avoidanceLayouts =
                _targetRoot.GetComponentsInChildren<UICutoutAwareLayout>(true);
            EditorGUILayout.LabelField(L("避让布局组件", "Display Avoidance"), avoidanceLayouts.Length.ToString());
            foreach (UICutoutAwareLayout avoidance in avoidanceLayouts)
            {
                EditorGUILayout.LabelField(
                    BuildPath(_targetRoot.transform, avoidance.transform),
                    L("模式={0} / 降级={1} / 生效={2}",
                        "Mode={0} / Fallback={1} / Effective={2}",
                        avoidance.Mode,
                        avoidance.Fallback,
                        avoidance.EffectiveMode));
            }

            if (avoidanceLayouts.Length > 0)
            {
                EditorGUILayout.HelpBox(
                    L("UI 作者只选择设计意图：SafeArea=整块避让，PreciseCutout=仅避危险区。生产环境推荐 Fallback=Automatic。",
                        "UI authors only choose design intent: SafeArea = full safe-area inset, PreciseCutout = avoid hazard zones only. Fallback=Automatic is recommended for production."),
                    MessageType.Info);
            }

            using (new EditorGUI.DisabledScope(_profile == null || scaler == null))
            {
                if (PrimaryButton(
                        controller == null
                            ? L("添加并配置 Adaptation Controller", "Add & Configure Adaptation Controller")
                            : L("更新 Controller 配置", "Update Controller Configuration"),
                        GUILayout.Height(30)))
                {
                    if (controller == null)
                    {
                        controller = Undo.AddComponent<UIAdaptationController>(_targetRoot);
                    }
                    else
                    {
                        Undo.RecordObject(controller, "Configure UI Adaptation Controller");
                    }
                    controller.ConfigureSafeAreaRoots(_profile, safeAreaRoots);
                    EditorUtility.SetDirty(controller);
                }

                if (GUILayout.Button(L("应用当前 Preview 到选中 UIRoot", "Apply Current Preview to Selected UIRoot"), GUILayout.Height(26)))
                {
                    if (controller == null)
                    {
                        controller = Undo.AddComponent<UIAdaptationController>(_targetRoot);
                        controller.ConfigureSafeAreaRoots(_profile, safeAreaRoots);
                    }
                    Undo.RecordObject(scaler, "Preview UI Adaptation");
                    foreach (RectTransform safeAreaRoot in safeAreaRoots)
                    {
                        Undo.RecordObject(safeAreaRoot, "Preview Safe Area");
                    }
                    controller.Apply(
                        _previewWidth,
                        _previewHeight,
                        BuildPreviewSafeArea(),
                        BuildPreviewCutouts());
                    foreach (UILayoutVariant variant in
                             _targetRoot.GetComponentsInChildren<UILayoutVariant>(true))
                    {
                        Undo.RecordObject(variant, "Preview Layout Variant");
                        variant.ApplyVariant(controller.CurrentBreakpointId);
                    }
                    foreach (UICutoutAwareLayout cutoutLayout in
                             _targetRoot.GetComponentsInChildren<UICutoutAwareLayout>(true))
                    {
                        Undo.RegisterFullObjectHierarchyUndo(
                            cutoutLayout.gameObject,
                            "Preview Cutout Aware Layout");
                        cutoutLayout.CaptureCurrentLayout();
                        cutoutLayout.ApplyGeometry(controller.CurrentGeometry);
                    }
                    EditorUtility.SetDirty(controller);
                }
            }
        }

        private void DrawLayoutVariantSection()
        {
            Section(L("布局变体 (Layout Variant)", "Layout Variant"));
            EditorGUILayout.HelpBox(
                L("Breakpoint 只决定何时切换；具体 Tablet / Tall / Landscape 布局由设计师调整后 Capture。Runtime 仅在 Breakpoint 变化时应用一次快照。",
                    "Breakpoints only decide when to switch; concrete Tablet / Tall / Landscape layouts are adjusted by designers and captured. At runtime, snapshots are applied once when the breakpoint changes."),
                MessageType.Info);

            _variantRoot = (RectTransform)EditorGUILayout.ObjectField(
                L("变体根节点", "Variant Root"),
                _variantRoot,
                typeof(RectTransform),
                true);
            _variantBreakpointId = EditorGUILayout.TextField(
                L("断点 ID", "Breakpoint ID"),
                _variantBreakpointId);

            if (_variantRoot == null && _targetRoot != null)
            {
                _variantRoot = _targetRoot.GetComponent<RectTransform>();
            }

            using (new EditorGUI.DisabledScope(_variantRoot == null || _targetRoot == null))
            {
                if (PrimaryButton(L("捕获当前布局", "Capture Current Layout"), GUILayout.Height(30)))
                {
                    CaptureLayoutVariant();
                }
            }

            if (_variantRoot == null)
            {
                return;
            }

            UILayoutVariant layout = _variantRoot.GetComponent<UILayoutVariant>();
            if (layout == null)
            {
                EditorGUILayout.LabelField(L("变体组件", "Variant Component"), L("缺失", "Missing"));
                return;
            }

            EditorGUILayout.LabelField(
                L("已捕获变体", "Captured Variants"),
                layout.Variants.Count == 0
                    ? L("(无)", "(None)")
                    : string.Join(", ", layout.Variants
                        .Where(item => item != null)
                        .Select(item => item.BreakpointId)));
            using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(_variantBreakpointId)))
            {
                if (GUILayout.Button(L("应用该 Variant 预览", "Preview This Variant"), GUILayout.Height(26)))
                {
                    Undo.RegisterFullObjectHierarchyUndo(
                        _variantRoot.gameObject,
                        "Preview Layout Variant");
                    if (!layout.ApplyVariant(_variantBreakpointId))
                    {
                        EditorUtility.DisplayDialog(
                            L("UIKit 布局变体", "UIKit Layout Variant"),
                            L("未找到 Breakpoint '{0}' 的布局快照。", "No layout snapshot found for Breakpoint '{0}'.", _variantBreakpointId),
                            L("确定", "OK"));
                    }
                }
            }
        }

        private void CaptureLayoutVariant()
        {
            UIAdaptationController controller =
                _targetRoot.GetComponent<UIAdaptationController>();
            UILayoutVariant layout = _variantRoot.GetComponent<UILayoutVariant>();
            if (layout == null)
            {
                layout = Undo.AddComponent<UILayoutVariant>(_variantRoot.gameObject);
            }
            else
            {
                Undo.RecordObject(layout, "Capture Layout Variant");
            }

            UILayoutTargetState[] states =
                layout.CaptureCurrentHierarchy(_variantRoot, true);
            layout.Configure(controller, layout.Variants
                .Where(item => item != null)
                .ToArray());
            layout.SetVariant(_variantBreakpointId, states);
            EditorUtility.SetDirty(layout);
        }

        private void DrawValidationSection()
        {
            Section(L("风险检查 (Validator)", "Validator"));
            using (new EditorGUI.DisabledScope(_targetRoot == null || _profile == null))
            {
                if (GUILayout.Button(L("检查当前 UIRoot / Panel", "Validate Selected UIRoot / Panel"), GUILayout.Height(28)))
                {
                    RunValidation();
                }
            }

            if (_validationIssues.Count == 0)
            {
                EditorGUILayout.HelpBox(
                    L("暂无检查结果或未发现明显适配风险。", "No validation results yet, or no obvious adaptation risks detected."),
                    MessageType.Info);
                return;
            }

            _validationScroll = EditorGUILayout.BeginScrollView(
                _validationScroll,
                GUILayout.MinHeight(120),
                GUILayout.MaxHeight(320));
            foreach (string issue in _validationIssues)
            {
                EditorGUILayout.HelpBox(issue, MessageType.Warning);
            }
            EditorGUILayout.EndScrollView();
        }

        private void RunValidation()
        {
            _validationIssues.Clear();
            if (_targetRoot == null || _profile == null)
            {
                return;
            }

            CanvasScaler scaler = _targetRoot.GetComponent<CanvasScaler>();
            if (scaler == null)
            {
                _validationIssues.Add(L("UIRoot 缺少 CanvasScaler。", "UIRoot is missing a CanvasScaler."));
            }
            else if (scaler.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize)
            {
                _validationIssues.Add(
                    L("CanvasScaler 不是 ScaleWithScreenSize，无法按 Profile 进行一致适配。",
                        "CanvasScaler is not set to ScaleWithScreenSize and cannot adapt consistently with the Profile."));
            }

            RectTransform[] safeAreaRoots = FindSafeAreaRoots(_targetRoot.transform);
            if (_profile.ApplySafeArea && safeAreaRoots.Length == 0)
            {
                _validationIssues.Add(
                    L("Profile 启用了 Safe Area，但当前层级没有名为 SafeAreaRoot 的 RectTransform。",
                        "Profile enables Safe Area, but no RectTransform named SafeAreaRoot was found in the hierarchy."));
            }

            foreach (UICutoutAwareLayout cutoutLayout in
                     _targetRoot.GetComponentsInChildren<UICutoutAwareLayout>(true))
            {
                if (cutoutLayout.Mode != UIDisplayAvoidanceMode.None && cutoutLayout.Targets.Count == 0)
                {
                    _validationIssues.Add(
                        L("{0} 启用了 {1}，但没有 Target；危险区策略不会移动任何 UI。",
                            "{0} enables {1} but has no Targets; avoidance policy will not move any UI.",
                            BuildPath(_targetRoot.transform, cutoutLayout.transform),
                            cutoutLayout.Mode));
                }

                if (cutoutLayout.Fallback == UIDisplayFallbackMode.None &&
                    cutoutLayout.Mode != UIDisplayAvoidanceMode.None)
                {
                    _validationIssues.Add(
                        L("{0} 的 Fallback=None。若系统缺少可靠 SafeArea/Cutout 数据，关键 UI 可能无法安全降级；固定硬件项目之外建议使用 Automatic。",
                            "{0} has Fallback=None. If reliable SafeArea/Cutout data is unavailable, critical UI may fail to degrade safely; Automatic is recommended except for fixed-hardware targets.",
                            BuildPath(_targetRoot.transform, cutoutLayout.transform)));
                }

                if (cutoutLayout.Mode == UIDisplayAvoidanceMode.PreciseCutout &&
                    cutoutLayout.Source == UICutoutSource.Manual &&
                    cutoutLayout.ManualExclusions.Count == 0)
                {
                    _validationIssues.Add(
                        L("{0} 使用 Manual Cutout Source，但没有配置 Manual Exclusion Zone；运行时会直接进入 fallback。",
                            "{0} uses Manual Cutout Source without any Manual Exclusion Zone configured; it will immediately fall back at runtime.",
                            BuildPath(_targetRoot.transform, cutoutLayout.transform)));
                }
            }

            Vector2 design = _profile.DesignResolution;
            foreach (RectTransform rect in _targetRoot.GetComponentsInChildren<RectTransform>(true))
            {
                if (rect == _targetRoot.transform || safeAreaRoots.Contains(rect))
                {
                    continue;
                }

                bool fixedCenterAnchor =
                    Vector2.Distance(rect.anchorMin, new Vector2(0.5f, 0.5f)) < 0.001f &&
                    Vector2.Distance(rect.anchorMax, new Vector2(0.5f, 0.5f)) < 0.001f;
                if (!fixedCenterAnchor)
                {
                    continue;
                }

                float xRisk = Mathf.Abs(rect.anchoredPosition.x) / Mathf.Max(1f, design.x);
                float yRisk = Mathf.Abs(rect.anchoredPosition.y) / Mathf.Max(1f, design.y);
                if (xRisk > 0.30f || yRisk > 0.30f)
                {
                    _validationIssues.Add(
                        L("{0} 靠近设计边缘但 Anchor 固定在中心；多比例屏幕可能发生漂移。",
                            "{0} is near the design edge with a fixed center Anchor; it may drift on different aspect ratios.",
                            BuildPath(_targetRoot.transform, rect)));
                }
            }

            ValidateBreakpointOverlap();
        }

        private void ValidateBreakpointOverlap()
        {
            IReadOnlyList<UIAdaptationBreakpoint> breakpoints = _profile.Breakpoints;
            for (int i = 0; i < breakpoints.Count; i++)
            {
                UIAdaptationBreakpoint left = breakpoints[i];
                if (left == null)
                {
                    continue;
                }
                for (int j = i + 1; j < breakpoints.Count; j++)
                {
                    UIAdaptationBreakpoint right = breakpoints[j];
                    if (right == null)
                    {
                        continue;
                    }

                    bool sameOrientation =
                        left.Orientation == UIAdaptationOrientation.Any ||
                        right.Orientation == UIAdaptationOrientation.Any ||
                        left.Orientation == right.Orientation;
                    bool overlap =
                        Mathf.Max(left.MinAspect, right.MinAspect) <=
                        Mathf.Min(left.MaxAspect, right.MaxAspect);
                    if (sameOrientation && overlap)
                    {
                        _validationIssues.Add(
                            L("Breakpoint '{0}' 与 '{1}' 的 Aspect 区间重叠；当前按数组先后顺序命中。",
                                "Breakpoints '{0}' and '{1}' have overlapping Aspect ranges; currently matched by array order.",
                                left.Id,
                                right.Id));
                    }
                }
            }
        }

        private void CreateRecommendedProfile()
        {
            string path = EditorUtility.SaveFilePanelInProject(
                L("创建 UI 适配配置", "Create UI Adaptation Profile"),
                "UIAdaptationProfile",
                "asset",
                L("选择 Adaptation Profile 保存位置", "Choose a save location for the Adaptation Profile"));
            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            var tablet = new UIAdaptationBreakpoint();
            tablet.Configure(
                "tablet",
                1.00f,
                1.59f,
                UIAdaptationOrientation.Any,
                0.70f);
            var phone = new UIAdaptationBreakpoint();
            phone.Configure(
                "phone",
                1.60f,
                1.94f,
                UIAdaptationOrientation.Any,
                0.50f);
            var phoneTall = new UIAdaptationBreakpoint();
            phoneTall.Configure(
                "phone_tall",
                1.95f,
                2.60f,
                UIAdaptationOrientation.Any,
                0.35f);

            UIAdaptationProfile profile = ScriptableObject.CreateInstance<UIAdaptationProfile>();
            profile.Configure(
                new Vector2(_previewWidth, _previewHeight),
                0.5f,
                true,
                new[] { tablet, phone, phoneTall });
            AssetDatabase.CreateAsset(profile, path);
            AssetDatabase.SaveAssets();
            _profile = profile;
            Selection.activeObject = profile;
            EditorGUIUtility.PingObject(profile);
        }

        private void CreateStandaloneAdaptationRoot()
        {
            UIAdaptationProfile profile = _profile != null
                ? _profile
                : GetOrCreateDefaultProfileAsset();

            var root = new GameObject(
                "UIAdaptationRoot",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(GraphicRaycaster),
                typeof(UIAdaptationController));
            Undo.RegisterCreatedObjectUndo(root, "Create UIAdaptation Root");

            Canvas canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            CanvasScaler scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = profile.DesignResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = profile.DefaultMatchWidthOrHeight;

            RectTransform fullScreenRoot = CreateStretchRoot(root.transform, "FullScreenRoot");
            RectTransform safeAreaRoot = CreateStretchRoot(root.transform, "SafeAreaRoot");
            fullScreenRoot.SetSiblingIndex(0);
            safeAreaRoot.SetSiblingIndex(1);

            UIAdaptationController controller = root.GetComponent<UIAdaptationController>();
            controller.Configure(profile, safeAreaRoot);
            controller.ApplyCurrentScreen();

            _profile = profile;
            _targetRoot = root;
            Selection.activeGameObject = root;
            EditorGUIUtility.PingObject(root);
        }

        private UIAdaptationProfile GetOrCreateDefaultProfileAsset()
        {
            const string folder = "Assets/UIAdaptation";
            const string path = folder + "/UIAdaptationProfile.asset";
            UIAdaptationProfile existing = AssetDatabase.LoadAssetAtPath<UIAdaptationProfile>(path);
            if (existing != null)
            {
                return existing;
            }

            if (!AssetDatabase.IsValidFolder(folder))
            {
                AssetDatabase.CreateFolder("Assets", "UIAdaptation");
            }

            var tablet = new UIAdaptationBreakpoint();
            tablet.Configure("tablet", 1.00f, 1.59f, UIAdaptationOrientation.Any, 0.70f);
            var phone = new UIAdaptationBreakpoint();
            phone.Configure("phone", 1.60f, 1.94f, UIAdaptationOrientation.Any, 0.50f);
            var phoneTall = new UIAdaptationBreakpoint();
            phoneTall.Configure("phone_tall", 1.95f, 2.60f, UIAdaptationOrientation.Any, 0.35f);

            UIAdaptationProfile profile = ScriptableObject.CreateInstance<UIAdaptationProfile>();
            profile.Configure(
                new Vector2(1920f, 1080f),
                0.5f,
                true,
                new[] { tablet, phone, phoneTall });
            AssetDatabase.CreateAsset(profile, path);
            AssetDatabase.SaveAssets();
            return profile;
        }

        private static RectTransform CreateStretchRoot(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(go, $"Create {name}");
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }

        private void SetPreview(int width, int height)
        {
            _previewWidth = width;
            _previewHeight = height;
            _safeInsets = Vector4.zero;
            _previewCutoutEnabled = false;
        }

        private void SetCutoutPreset(
            float normalizedCenterX,
            float normalizedCenterY,
            float normalizedWidth,
            float normalizedHeight)
        {
            float width = _previewWidth * Mathf.Clamp01(normalizedWidth);
            float height = _previewHeight * Mathf.Clamp01(normalizedHeight);
            float centerX = _previewWidth * Mathf.Clamp01(normalizedCenterX);
            float centerY = _previewHeight * Mathf.Clamp01(normalizedCenterY);
            _previewCutout = new Rect(
                centerX - width * 0.5f,
                centerY - height * 0.5f,
                width,
                height);
            _previewCutoutEnabled = true;
        }

        private Rect BuildPreviewSafeArea()
        {
            float left = Mathf.Clamp(_safeInsets.x, 0f, _previewWidth);
            float bottom = Mathf.Clamp(_safeInsets.y, 0f, _previewHeight);
            float right = Mathf.Clamp(_safeInsets.z, 0f, _previewWidth - left);
            float top = Mathf.Clamp(_safeInsets.w, 0f, _previewHeight - bottom);
            return Rect.MinMaxRect(
                left,
                bottom,
                _previewWidth - right,
                _previewHeight - top);
        }

        private Rect[] BuildPreviewCutouts()
        {
            if (!_previewCutoutEnabled ||
                _previewCutout.width <= 0f ||
                _previewCutout.height <= 0f)
            {
                return Array.Empty<Rect>();
            }

            float xMin = Mathf.Clamp(_previewCutout.xMin, 0f, _previewWidth);
            float yMin = Mathf.Clamp(_previewCutout.yMin, 0f, _previewHeight);
            float xMax = Mathf.Clamp(_previewCutout.xMax, xMin, _previewWidth);
            float yMax = Mathf.Clamp(_previewCutout.yMax, yMin, _previewHeight);
            if (xMax <= xMin || yMax <= yMin)
            {
                return Array.Empty<Rect>();
            }

            return new[] { Rect.MinMaxRect(xMin, yMin, xMax, yMax) };
        }

        private static RectTransform[] FindSafeAreaRoots(Transform root)
        {
            return root == null
                ? Array.Empty<RectTransform>()
                : root.GetComponentsInChildren<RectTransform>(true)
                    .Where(rect =>
                        string.Equals(
                            rect.name,
                            "SafeAreaRoot",
                            StringComparison.OrdinalIgnoreCase))
                    .ToArray();
        }

        private static string BuildPath(Transform root, Transform target)
        {
            var names = new List<string>();
            Transform current = target;
            while (current != null)
            {
                names.Add(current.name);
                if (current == root)
                {
                    break;
                }
                current = current.parent;
            }
            names.Reverse();
            return string.Join("/", names);
        }
    }
}
