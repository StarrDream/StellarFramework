using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace StellarFramework.Editor.Modules
{
    // =========================================================
    // 常用工具组
    // =========================================================

    [StellarTool("批量重命名", "常用工具", 0)]
    public class BatchRenameModule : ToolModule
    {
        public override string Icon => "d_TextAsset Icon";
        public override string Description => L(
            "支持前缀、后缀、数字编号替换。支持场景物体和资源文件。",
            "Batch rename with prefix, suffix, and numbered indexing for scene objects and project assets.");

        private string _renameBase = "Object";
        private string _renamePrefix = "";
        private string _renameSuffix = "";
        private int _renameStartIndex = 0;
        private int _renameDigits = 2;
        private bool _renameReplaceAll = true;

        public override void OnGUI()
        {
            using (new GUILayout.VerticalScope(EditorStyles.helpBox))
            {
                _renameReplaceAll = EditorGUILayout.Toggle(L("完全替换原名", "Replace Original Name"), _renameReplaceAll);
                if (_renameReplaceAll) _renameBase = EditorGUILayout.TextField(L("基础名", "Base Name"), _renameBase);

                using (new GUILayout.HorizontalScope())
                {
                    _renamePrefix = EditorGUILayout.TextField(L("前缀", "Prefix"), _renamePrefix);
                    _renameSuffix = EditorGUILayout.TextField(L("后缀", "Suffix"), _renameSuffix);
                }

                _renameStartIndex = EditorGUILayout.IntField(L("起始编号", "Start Index"), _renameStartIndex);
                _renameDigits = EditorGUILayout.IntSlider(L("编号位数", "Index Digits"), _renameDigits, 1, 5);

                GUILayout.Space(10);
                if (PrimaryButton(L("执行重命名", "Rename Selected")))
                {
                    ExecuteRename();
                }
            }
        }

        private void ExecuteRename()
        {
            Object[] os = Selection.objects;
            if (os.Length == 0)
            {
                Window.ShowNotification(new GUIContent(L("未选中任何对象", "No objects selected")));
                return;
            }

            Undo.RecordObjects(os, "Batch Rename");
            for (int i = 0; i < os.Length; i++)
            {
                string idx = (_renameStartIndex + i).ToString("D" + _renameDigits);
                string b = _renameReplaceAll ? _renameBase : os[i].name;
                string n = $"{_renamePrefix}{b}_{idx}{_renameSuffix}";

                if (AssetDatabase.Contains(os[i]))
                    AssetDatabase.RenameAsset(AssetDatabase.GetAssetPath(os[i]), n);
                else
                    os[i].name = n;
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[BatchRename] 已重命名 {os.Length} 个对象");
        }
    }

    [StellarTool("变换工具集", "常用工具", 1)]
    public class TransformToolsModule : ToolModule
    {
        public override string Icon => "d_MoveTool";
        public override string Description => L(
            "包含物理对齐、阵列复制、随机变换、等距对齐等功能。",
            "Includes physics ground snap, offset duplication, random transforms, and alignment/distribution.");

        // Physics Snap
        private int _groundLayerMask = -1;

        // Layout
        private Vector3 _duplicateOffset = new Vector3(2, 0, 0);

        // Random
        private float _minScale = 0.8f, _maxScale = 1.2f;

        private bool _randYRotation = true;

        // Align
        private int _alignAxis = 0;
        private bool _alignMode = false;

        public override void OnGUI()
        {
            Section(L("物理对齐 (Snap to Ground)", "Physics Align (Snap to Ground)"));
            using (new GUILayout.VerticalScope(EditorStyles.helpBox))
            {
                _groundLayerMask = EditorGUILayout.MaskField(L("地面层级", "Ground Layers"), _groundLayerMask,
                    UnityEditorInternal.InternalEditorUtility.layers);
                if (PrimaryButton(L("⬇️ 选中物体对齐地面", "⬇️ Snap Selected to Ground"))) SnapToGround();
            }

            Section(L("布局助手", "Layout Helper"));
            using (new GUILayout.VerticalScope(EditorStyles.helpBox))
            {
                _duplicateOffset = EditorGUILayout.Vector3Field(L("阵列偏移量", "Duplicate Offset"), _duplicateOffset);
                if (GUILayout.Button(L("📋 偏移复制并移动", "📋 Duplicate with Offset"))) DuplicateWithOffset();
                if (GUILayout.Button(L("📁 快速打组 (Parent)", "📁 Quick Group (Parent)"))) QuickGroup();
            }

            Section(L("随机变换", "Random Transform"));
            using (new GUILayout.VerticalScope(EditorStyles.helpBox))
            {
                _randYRotation = EditorGUILayout.Toggle(L("随机 Y 轴旋转", "Random Y Rotation"), _randYRotation);
                using (new GUILayout.HorizontalScope())
                {
                    _minScale = EditorGUILayout.FloatField(L("最小缩放", "Min Scale"), _minScale);
                    _maxScale = EditorGUILayout.FloatField(L("最大缩放", "Max Scale"), _maxScale);
                }

                if (GUILayout.Button(L("🎲 应用随机效果", "🎲 Apply Randomization"))) ApplyRandomization();
            }

            Section(L("对齐与分布", "Align & Distribute"));
            using (new GUILayout.VerticalScope(EditorStyles.helpBox))
            {
                _alignAxis = EditorGUILayout.Popup(
                    L("轴向", "Axis"),
                    _alignAxis,
                    new[] { L("X 轴", "X Axis"), L("Y 轴", "Y Axis"), L("Z 轴", "Z Axis") });
                _alignMode = EditorGUILayout.Toggle(L("等距分布模式", "Even Distribution Mode"), _alignMode);
                if (GUILayout.Button(_alignMode ? L("📏 执行等距分布", "📏 Distribute Evenly") : L("📐 执行对齐", "📐 Align Selected"))) AlignAndDistribute();
            }
        }

        private void SnapToGround()
        {
            Transform[] ts = Selection.transforms;
            Undo.RecordObjects(ts, "Snap To Ground");
            foreach (var t in ts)
            {
                float hgt = 2.0f;
                if (t.TryGetComponent<Renderer>(out var r)) hgt = r.bounds.size.y + 0.5f;

                if (Physics.Raycast(t.position + Vector3.up * hgt, Vector3.down, out RaycastHit h, 2000f,
                        _groundLayerMask))
                {
                    Vector3 p = h.point;
                    if (t.TryGetComponent<Renderer>(out var ren)) p.y += (t.position.y - ren.bounds.min.y);
                    t.position = p;
                }
            }
        }

        private void DuplicateWithOffset()
        {
            GameObject act = Selection.activeGameObject;
            if (act == null) return;
            GameObject n = Object.Instantiate(act, act.transform.parent);
            n.name = act.name;
            Undo.RegisterCreatedObjectUndo(n, "Duplicate Offset");
            n.transform.position = act.transform.position + _duplicateOffset;
            Selection.activeGameObject = n;
        }

        private void QuickGroup()
        {
            Transform[] ss = Selection.transforms;
            if (ss.Length == 0) return;
            GameObject p = new GameObject("Group_New");
            Undo.RegisterCreatedObjectUndo(p, "Quick Group");
            p.transform.position = ss[0].position;
            foreach (var t in ss) Undo.SetTransformParent(t, p.transform, "Group");
            Selection.activeGameObject = p;
        }

        private void ApplyRandomization()
        {
            Undo.RecordObjects(Selection.transforms, "Randomize");
            foreach (var t in Selection.transforms)
            {
                if (_randYRotation) t.Rotate(0, UnityEngine.Random.Range(0, 360f), 0);
                t.localScale = Vector3.one * UnityEngine.Random.Range(_minScale, _maxScale);
            }
        }

        private void AlignAndDistribute()
        {
            Transform[] transforms = Selection.transforms;
            if (transforms.Length < 2) return;
            Undo.RecordObjects(transforms, "Align/Distribute");

            if (_alignMode) // 分布
            {
                var sorted = transforms.OrderBy(t => GetAxisValue(t.position, _alignAxis)).ToList();
                float start = GetAxisValue(sorted[0].position, _alignAxis);
                float end = GetAxisValue(sorted.Last().position, _alignAxis);
                float step = (end - start) / (sorted.Count - 1);

                for (int i = 0; i < sorted.Count; i++)
                {
                    Vector3 pos = sorted[i].position;
                    SetAxisValue(ref pos, _alignAxis, start + step * i);
                    sorted[i].position = pos;
                }
            }
            else // 对齐
            {
                float avg = transforms.Average(t => GetAxisValue(t.position, _alignAxis));
                foreach (var t in transforms)
                {
                    Vector3 pos = t.position;
                    SetAxisValue(ref pos, _alignAxis, avg);
                    t.position = pos;
                }
            }
        }

        private float GetAxisValue(Vector3 v, int axis) => axis == 0 ? v.x : (axis == 1 ? v.y : v.z);

        private void SetAxisValue(ref Vector3 v, int axis, float val)
        {
            if (axis == 0) v.x = val;
            else if (axis == 1) v.y = val;
            else v.z = val;
        }
    }

    [StellarTool("材质与资源工具", "常用工具", 2)]
    public class SmartMaterialModule : ToolModule
    {
        public override string Icon => "d_Material Icon";
        public override string Description => L(
            "PBR 材质一键生成，以及 UI/TMP 批量设置。",
            "One-click PBR material generation and batch UI/TMP component setup.");

        // PBR
        private readonly string[] _albedoKeys = { "_albedo", "_basecolor", "_maintex", "diffuse" };
        private readonly string[] _normalKeys = { "_normal", "_bump", "_n" };
        private readonly string[] _maskKeys = { "_mask", "_metallic", "_ao", "_roughness" };

#if STELLARFRAMEWORK_UGUI
        // UGUI is optional for ToolsHub.Core; standalone consumers without it retain the PBR/TMP tools.
        private Material _targetImageMat;
#endif
        private UnityEngine.Object _targetFont; // TMP_FontAsset

        public override void OnGUI()
        {
            Section(L("PBR 智能材质生成", "Smart PBR Material Generator"));
            EditorGUILayout.HelpBox(
                L("选中包含贴图的文件夹或多张贴图，根据命名规则自动生成材质。",
                  "Select a folder of textures or multiple textures to generate materials automatically from naming conventions."),
                MessageType.Info);
            if (PrimaryButton(L("✨ 识别并生成材质", "✨ Detect & Generate Materials"))) CreateMaterialsFromSelection();

#if STELLARFRAMEWORK_UGUI
            Section(L("UI Image 材质批量设置", "Batch UI Image Material"));
            _targetImageMat = (Material)EditorGUILayout.ObjectField(L("目标材质", "Target Material"), _targetImageMat, typeof(Material), false);
            if (GUILayout.Button(L("应用到选中物体 (含子物体)", "Apply to Selected (Include Children)"))) ApplyImageMaterial();
#endif

            Section(L("TMP 字体批量设置", "Batch TMP Font"));
            _targetFont = EditorGUILayout.ObjectField(L("目标字体 (SDF)", "Target Font (SDF)"), _targetFont, typeof(Object), false); // 弱引用避免依赖
            if (GUILayout.Button(L("应用到选中物体 (含子物体)", "Apply to Selected (Include Children)"))) ApplyTMPFont();
        }

        private void CreateMaterialsFromSelection()
        {
            var textures = Selection.GetFiltered<Texture2D>(SelectionMode.DeepAssets);
            if (textures.Length == 0)
            {
                Debug.LogWarning("未选中贴图");
                return;
            }

            var groups = textures.GroupBy(t => t.name.Split('_')[0]).ToList();
            int count = 0;

            foreach (var group in groups)
            {
                string baseName = group.Key;
                string path = System.IO.Path.GetDirectoryName(AssetDatabase.GetAssetPath(group.First()));
                string matPath = $"{path}/{baseName}_Mat.mat";

                Shader shader = FindPreferredLitShader();
                if (shader == null)
                {
                    Debug.LogWarning("[SmartMaterialModule] Could not resolve a preferred lit shader.");
                    continue;
                }

                Material mat = new Material(shader);
                foreach (var tex in group)
                {
                    string lower = tex.name.ToLower();
                    if (_albedoKeys.Any(k => lower.Contains(k)))
                    {
                        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                        if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
                    }
                    else if (_normalKeys.Any(k => lower.Contains(k)))
                    {
                        if (mat.HasProperty("_BumpMap")) mat.SetTexture("_BumpMap", tex);
                        if (mat.HasProperty("_NormalMap")) mat.SetTexture("_NormalMap", tex);
                    }
                    else if (_maskKeys.Any(k => lower.Contains(k)) && mat.HasProperty("_MetallicGlossMap"))
                    {
                        mat.SetTexture("_MetallicGlossMap", tex);
                    }
                }

                AssetDatabase.CreateAsset(mat, matPath);
                count++;
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"生成了 {count} 个材质");
        }

        private static Shader FindPreferredLitShader()
        {
            return Shader.Find("Universal Render Pipeline/Lit") ??
                   Shader.Find("HDRP/Lit") ??
                   Shader.Find("Standard");
        }

#if STELLARFRAMEWORK_UGUI
        private void ApplyImageMaterial()
        {
            if (_targetImageMat == null) return;
            foreach (var go in Selection.gameObjects)
            {
                var imgs = go.GetComponentsInChildren<UnityEngine.UI.Image>(true);
                Undo.RecordObjects(imgs, "Set Image Material");
                foreach (var img in imgs) img.material = _targetImageMat;
            }
        }
#endif

        private void ApplyTMPFont()
        {
            if (_targetFont == null) return;
            foreach (var go in Selection.gameObjects)
            {
                var tmps = go.GetComponentsInChildren<Component>(true)
                    .Where(c => c.GetType().Name.Contains("TextMeshPro")).ToArray();
                Undo.RecordObjects(tmps, "Set TMP Font");
                foreach (var tmp in tmps)
                {
                    var prop = tmp.GetType().GetProperty("font");
                    if (prop != null) prop.SetValue(tmp, _targetFont);
                }
            }
        }
    }

    [StellarTool("场景优化与清理", "常用工具", 3)]
    public class SceneOptimizationModule : ToolModule
    {
        public override string Icon => "d_SceneViewTools";
        public override string Description => L(
            "Missing Script 清理、重复物体查找、批量静态设置、Prefab 替换。",
            "Clean up Missing Scripts, find duplicate objects, batch set static flags, and replace with Prefabs.");

        private GameObject _replacementPrefab;
        private bool _batchContributeGI = true;
        private bool _batchReflectionProbe = true;
        private bool _batchOccluder = false;
        private bool _batchBatching = false;

        public override void OnGUI()
        {
            Section(L("Missing Script 清理", "Missing Script Cleanup"));
            if (DangerButton(L("⚠️ 清理当前场景 Missing Scripts", "⚠️ Clean Missing Scripts in Active Scene"))) FindAndCleanMissingScripts();

            Section(L("重复物体查找", "Duplicate Object Finder"));
            if (GUILayout.Button(L("🔍 扫描重复物体 (位置/旋转/Mesh)", "🔍 Scan Duplicate Objects (Pos/Mesh)"))) FindDuplicateObjects();

            Section(L("资产替换", "Prefab Replacement"));
            _replacementPrefab =
                (GameObject)EditorGUILayout.ObjectField(L("替换为", "Replace With"), _replacementPrefab, typeof(GameObject), false);
            if (GUILayout.Button(L("🔄 替换选中物体", "🔄 Replace Selected Objects"))) ReplaceWithPrefab();

            Section(L("批量静态设置", "Batch Static Flags"));
            using (new GUILayout.HorizontalScope())
            {
                _batchContributeGI = EditorGUILayout.ToggleLeft("GI", _batchContributeGI, GUILayout.Width(40));
                _batchBatching = EditorGUILayout.ToggleLeft("Batching", _batchBatching, GUILayout.Width(70));
                _batchOccluder = EditorGUILayout.ToggleLeft("Occluder", _batchOccluder, GUILayout.Width(70));
                _batchReflectionProbe =
                    EditorGUILayout.ToggleLeft("Reflect", _batchReflectionProbe, GUILayout.Width(60));
            }

            if (GUILayout.Button(L("⚙️ 应用静态标志", "⚙️ Apply Static Flags"))) ApplyStaticFlags();
        }

        private void FindAndCleanMissingScripts()
        {
            var roots = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();
            int count = 0;
            foreach (var root in roots) count += ProcessClean(root);
            Debug.Log($"清理了 {count} 个 Missing Scripts");
        }

        private int ProcessClean(GameObject go)
        {
            int c = GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go);
            foreach (Transform child in go.transform) c += ProcessClean(child.gameObject);
            return c;
        }

        private void FindDuplicateObjects()
        {
            var all = Object.FindObjectsOfType<MeshFilter>();
            var duplicates = new List<GameObject>();
            var processed = new HashSet<MeshFilter>();

            for (int i = 0; i < all.Length; i++)
            {
                if (processed.Contains(all[i])) continue;
                var mf1 = all[i];
                for (int j = i + 1; j < all.Length; j++)
                {
                    var mf2 = all[j];
                    if (processed.Contains(mf2)) continue;

                    if (mf1.sharedMesh == mf2.sharedMesh &&
                        Vector3.Distance(mf1.transform.position, mf2.transform.position) < 0.01f)
                    {
                        duplicates.Add(mf2.gameObject);
                        processed.Add(mf2);
                    }
                }
            }

            Selection.objects = duplicates.ToArray();
            Debug.Log($"发现 {duplicates.Count} 个重复物体");
        }

        private void ReplaceWithPrefab()
        {
            if (_replacementPrefab == null) return;
            var selection = Selection.gameObjects;
            Undo.RecordObjects(selection, "Replace Prefab");
            foreach (var go in selection)
            {
                var n = (GameObject)PrefabUtility.InstantiatePrefab(_replacementPrefab, go.transform.parent);
                n.transform.SetPositionAndRotation(go.transform.position, go.transform.rotation);
                n.transform.localScale = go.transform.localScale;
                Undo.RegisterCreatedObjectUndo(n, "Replace");
                Undo.DestroyObjectImmediate(go);
            }
        }

        private void ApplyStaticFlags()
        {
            var flags = (StaticEditorFlags)0;
            if (_batchContributeGI) flags |= StaticEditorFlags.ContributeGI;
            if (_batchBatching) flags |= StaticEditorFlags.BatchingStatic;
            if (_batchOccluder) flags |= StaticEditorFlags.OccluderStatic;
            if (_batchReflectionProbe) flags |= StaticEditorFlags.ReflectionProbeStatic;

            foreach (var go in Selection.gameObjects)
            {
                Undo.RecordObject(go, "Set Static");
                GameObjectUtility.SetStaticEditorFlags(go, flags);
            }
        }
    }

    // =========================================================
    // 生产力组
    // =========================================================

    [StellarTool("烘焙助手", "生产力", 0)]
    public class BakeToolsModule : ToolModule
    {
        public override string Icon => "d_Lighting";
        public override string Description => L("快速切换烘焙质量预设。", "Quickly switch lighting bake quality presets.");

        private bool _isPreview = true;
        private int _presetIndex = 0;

        private static string[] GetPresets() => new[]
        {
            L("极速预览", "Fast Preview"),
            L("中等质量", "Medium Quality"),
            L("生产级", "Production"),
            L("影视级", "Cinematic")
        };

        public override void OnGUI()
        {
            using (new GUILayout.HorizontalScope())
            {
                GUI.color = _isPreview ? new Color(0.4f, 1f, 0.4f) : new Color(1f, 0.4f, 0.4f);
                if (GUILayout.Button(_isPreview ? L("当前：预览模式", "Mode: Preview") : L("当前：生产模式", "Mode: Production"), GUILayout.Height(30)))
                    _isPreview = !_isPreview;
                GUI.color = Color.white;
            }

            _presetIndex = EditorGUILayout.Popup(L("质量预设", "Quality Preset"), _presetIndex, GetPresets());

            if (PrimaryButton(L("应用设置到 Lighting Settings", "Apply to Lighting Settings")))
            {
                ApplyLightingSettings();
            }

            if (GUILayout.Button(L("🔥 开始烘焙", "🔥 Start Baking")))
            {
                if (Lightmapping.isRunning) Lightmapping.ForceStop();
                else Lightmapping.BakeAsync();
            }
        }

        private void ApplyLightingSettings()
        {
            string[] presets = GetPresets();
            Debug.Log($"应用预设: {presets[_presetIndex]} (模式: {(_isPreview ? "Preview" : "Production")})");
        }
    }

    [StellarTool("快速创建", "生产力", 1)]
    public class QuickCreateModule : ToolModule
    {
        public override string Icon => "d_CreateAddNew";
        public override string Description => L(
            "快速创建常用物体到当前视图中心或选中物体位置。",
            "Quickly create common objects at the selected object or Scene view pivot.");

        public override void OnGUI()
        {
            Section(L("基础几何体", "Primitives"));
            Row(() => CreatePrim(PrimitiveType.Cube), "Cube", "PreMatCube");
            Row(() => CreatePrim(PrimitiveType.Sphere), "Sphere", "PreMatSphere");
            Row(() => CreatePrim(PrimitiveType.Plane), "Plane", "PreMatCylinder");

            Section(L("灯光与探针", "Lights & Probes"));
            Row(() => CreateObj("Directional Light", typeof(Light)), "Dir Light", "DirectionalLight Icon");
            Row(() => CreateObj("Point Light", typeof(Light)), "Point Light", "Light Icon");
            Row(() => CreateObj("Reflection Probe", typeof(ReflectionProbe)), "Refl Probe", "ReflectionProbe Icon");
        }

        private void Row(Action action, string name, string icon)
        {
            if (GUILayout.Button(new GUIContent("  " + name, EditorGUIUtility.IconContent(icon).image),
                    Window.SidebarButtonStyle))
                action();
        }

        private void CreatePrim(PrimitiveType type)
        {
            var go = GameObject.CreatePrimitive(type);
            Place(go);
        }

        private void CreateObj(string name, Type comp)
        {
            var go = new GameObject(name);
            if (comp != null) go.AddComponent(comp);
            Place(go);
        }

        private void Place(GameObject go)
        {
            if (Selection.activeTransform != null) go.transform.position = Selection.activeTransform.position;
            else if (SceneView.lastActiveSceneView != null) go.transform.position = SceneView.lastActiveSceneView.pivot;
            Selection.activeGameObject = go;
            Undo.RegisterCreatedObjectUndo(go, "Create " + go.name);
        }
    }

    [StellarTool("Mesh 合并碰撞体生成工具", "生产力", 0)]
    public class CombinedMeshColliderHubModule : ToolModule
    {
        private readonly CombinedMeshColliderWindow _panel = new CombinedMeshColliderWindow();

        public override string Icon => "d_ScriptableObject Icon";
        public override string Description => L(
            "在 ToolsHub 内使用 Mesh 合并碰撞体生成工具。",
            "Use the Combined Mesh Collider generator inside ToolsHub.");

        public override void OnGUI()
        {
            _panel.DrawLegacyContent(Window);
        }

        public override VisualElement CreateView() => _panel.CreateView(Window);
        public override void OnEnable() => _panel.Activate(Window);
        public override void OnDisable() => _panel.Deactivate();
        public override void OnSelectionChange() => _panel.HandleSelectionChange();
    }
    // =========================================================
    // 框架核心组
    // =========================================================

    [StellarTool("字典序列化 (增强)", "常用工具", 20)]
    public class DictionarySerializerHubModule : ToolModule
    {
        private readonly DictionarySerializerWindow _panel = new DictionarySerializerWindow();

        public override string Icon => "d_ScriptableObject Icon";
        public override string Description => L(
            "在 ToolsHub 内增强编辑 Dictionary / List / Array。",
            "Enhanced Dictionary / List / Array editor inside ToolsHub.");

        public override void OnGUI()
        {
            _panel.DrawLegacyContent(Window);
        }

        public override VisualElement CreateView() => _panel.CreateView(Window);
        public override void OnEnable() => _panel.Activate(Window);
        public override void OnDisable() => _panel.Deactivate();
        public override void OnSelectionChange() => _panel.HandleSelectionChange();
    }

#if STELLARFRAMEWORK_NEWTONSOFT_JSON
    [StellarTool("列表序列化 (增强)", "常用工具", 21)]
    public class ListSerializerWindowHubModule : ToolModule
    {
        private readonly ListSerializerWindow _panel = new ListSerializerWindow();

        public override string Icon => "d_ScriptableObject Icon";
        public override string Description => L(
            "在 ToolsHub 内分页浏览并编辑 List / Array。",
            "Paginated List / Array browser and editor inside ToolsHub.");

        public override void OnGUI()
        {
            _panel.DrawLegacyContent(Window);
        }

        public override VisualElement CreateView() => _panel.CreateView(Window);
        public override void OnEnable() => _panel.Activate(Window);
        public override void OnDisable() => _panel.Deactivate();
        public override void OnSelectionChange() => _panel.HandleSelectionChange();
    }
#endif

    [StellarTool("脚本内容复制", "常用工具", 22)]
    public class FolderCopyHubModule : ToolModule
    {
        private readonly FolderContentCopyTool _panel = new FolderContentCopyTool();

        public override string Icon => "d_Folder Icon";
        public override string Description => L(
            "在 ToolsHub 内批量整理并复制脚本上下文。",
            "Batch collect and copy script contents as context inside ToolsHub.");

        public override void OnGUI()
        {
            _panel.DrawLegacyContent(Window);
        }

        public override VisualElement CreateView() => _panel.CreateView(Window);
        public override void OnEnable() => _panel.Activate(Window);
        public override void OnDisable() => _panel.Deactivate();
        public override void OnSelectionChange() => _panel.HandleSelectionChange();
    }

    // =========================================================
    // 初始化目录
    // =========================================================

    [StellarTool("创建初始化目录", "常用工具", 23)]
    public class InitProjectFoldersModule : ToolModule
    {
        public override string Icon => "d_Folder Icon";
        public override string Description => L(
            "在 Assets/_Project 下创建项目初始化目录结构。",
            "Create the standard initial project folder structure under Assets/_Project.");

        private const string ProjectRoot = "Assets/_Project";

        private static readonly string[] Folders =
        {
            "Art",
            "Audio",
            "Configs",
            "Prefabs",
            "Scenes",
            "Scripts",
            "Addressables",
            "Resources",
            "Tests",
            "Tools",
            "ThirdParty"
        };

        public override void OnGUI()
        {
            EditorGUILayout.HelpBox(
                L("在 {0} 下创建项目初始化目录结构，并生成业务入口模板（GameApp / GameEntry）。\n已存在的目录或脚本会跳过，不会覆盖任何内容。",
                  "Create the initial project folder structure under {0} and generate starter entry templates (GameApp / GameEntry).\nExisting folders or scripts are skipped and never overwritten.",
                  ProjectRoot),
                MessageType.Info);

            if (PrimaryButton(L("创建初始化目录", "Create Initial Project Folders")))
            {
                CreateFolders();
            }
        }

        private void CreateFolders()
        {
            if (!AssetDatabase.IsValidFolder(ProjectRoot))
            {
                AssetDatabase.CreateFolder("Assets", "_Project");
            }

            int created = 0;
            for (int i = 0; i < Folders.Length; i++)
            {
                string folderPath = ProjectRoot + "/" + Folders[i];
                if (AssetDatabase.IsValidFolder(folderPath))
                {
                    continue;
                }

                AssetDatabase.CreateFolder(ProjectRoot, Folders[i]);
                created++;
            }

            // 生成业务入口模板（已存在则跳过，绝不覆盖用户代码）。
            WriteTemplateFileIfMissing(ProjectRoot + "/Scripts/GameApp.cs", GameAppTemplate);
            WriteTemplateFileIfMissing(ProjectRoot + "/Scripts/GameEntry.cs", GameEntryTemplate);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[创建初始化目录] 完成，新增 {created} 个目录，位置：{ProjectRoot}");
            Window.ShowNotification(new GUIContent(L("已创建 {0} 个目录 + 业务入口模板", "Created {0} folders + starter entry templates", created)));
        }

        private static void WriteTemplateFileIfMissing(string assetPath, string content)
        {
            if (File.Exists(ToAbsoluteProjectPath(assetPath)))
            {
                return;
            }

            File.WriteAllText(ToAbsoluteProjectPath(assetPath), content);
        }

        private static string ToAbsoluteProjectPath(string assetRelativePath)
        {
            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName ?? Application.dataPath;
            return Path.Combine(projectRoot, assetRelativePath.Replace('/', Path.DirectorySeparatorChar));
        }

        // 模板内容暴露给测试验证（GameEntryPolicyTests）。
        public const string GameAppTemplate =
            "using StellarFramework;\n" +
            "\n" +
            "// 你的游戏架构入口\n" +
            "public class GameApp : Architecture<GameApp>\n" +
            "{\n" +
            "    protected override void InitModules()\n" +
            "    {\n" +
            "    }\n" +
            "}\n";

        public const string GameEntryTemplate =
            "using UnityEngine;\n" +
            "\n" +
            "/// <summary>\n" +
            "/// 你的游戏入口\n" +
            "/// 我负责拉起全局业务架构，不在这里承载业务逻辑。\n" +
            "/// </summary>\n" +
            "public class GameEntry : MonoBehaviour\n" +
            "{\n" +
            "    private bool _isStarted;\n" +
            "\n" +
            "    private void Start()\n" +
            "    {\n" +
            "        if (_isStarted)\n" +
            "        {\n" +
            "            Debug.LogWarning($\"[GameEntry] 重复启动已忽略, TriggerObject={gameObject.name}\");\n" +
            "            return;\n" +
            "        }\n" +
            "\n" +
            "        _isStarted = true;\n" +
            "\n" +
            "        if (GameApp.Interface == null)\n" +
            "        {\n" +
            "            Debug.LogError($\"[GameEntry] 启动失败: GameApp.Interface 为空, TriggerObject={gameObject.name}\");\n" +
            "            return;\n" +
            "        }\n" +
            "\n" +
            "        GameApp.Interface.Init();\n" +
            "        Debug.Log($\"[GameEntry] 业务架构初始化完成, TriggerObject={gameObject.name}\");\n" +
            "    }\n" +
            "\n" +
            "    private void OnApplicationQuit()\n" +
            "    {\n" +
            "        if (!_isStarted)\n" +
            "        {\n" +
            "            return;\n" +
            "        }\n" +
            "\n" +
            "        if (GameApp.Interface != null && GameApp.Interface.State == StellarFramework.ArchitectureState.Initialized)\n" +
            "        {\n" +
            "            GameApp.Interface.Dispose();\n" +
            "        }\n" +
            "\n" +
            "        _isStarted = false;\n" +
            "    }\n" +
            "}\n";
    }
}
