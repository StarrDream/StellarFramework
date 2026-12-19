#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace StellarFramework.Editor.Modules
{
    [StellarTool("UIKit 工具", "框架核心", 0,
        RequiredAssemblyNames = new[] { "StellarFramework.UIKit" })]
    public class UIKitHubModule : ToolModule
    {
        public override string Icon => "d_Canvas Icon";
        public override string Description => L("UI 工作区管理与代码自动生成工具。", "UI workspace management and code auto-generation tools.");

        private string _newPanelName = "Panel_Main";

        // 路径配置缓存
        private string _scriptDir;
        private string _prefabDir;
        private string _sceneDir;

        // Canvas 配置缓存
        private Vector2 _resolution;
        private float _matchWidthOrHeight;

        public override void OnEnable()
        {
            base.OnEnable();
            // 加载配置，默认值放在 Assets 目录下，不污染框架内部
            _scriptDir = EditorPrefs.GetString("Stellar_UIKit_ScriptDir", "Assets/Scripts/UI/Panels");
            _prefabDir = EditorPrefs.GetString("Stellar_UIKit_PrefabDir", "Assets/Resources/UIPanel");
            _sceneDir = EditorPrefs.GetString("Stellar_UIKit_SceneDir", "Assets/Scenes/UI_Edit");

            _resolution.x = EditorPrefs.GetFloat("Stellar_UIKit_ResX", 1920f);
            _resolution.y = EditorPrefs.GetFloat("Stellar_UIKit_ResY", 1080f);
            _matchWidthOrHeight = EditorPrefs.GetFloat("Stellar_UIKit_Match", 0.5f);
        }

        public override void OnDisable()
        {
            base.OnDisable();
            // 保存配置
            EditorPrefs.SetString("Stellar_UIKit_ScriptDir", _scriptDir);
            EditorPrefs.SetString("Stellar_UIKit_PrefabDir", _prefabDir);
            EditorPrefs.SetString("Stellar_UIKit_SceneDir", _sceneDir);

            EditorPrefs.SetFloat("Stellar_UIKit_ResX", _resolution.x);
            EditorPrefs.SetFloat("Stellar_UIKit_ResY", _resolution.y);
            EditorPrefs.SetFloat("Stellar_UIKit_Match", _matchWidthOrHeight);
        }

        public override void OnGUI()
        {
            Section(L("1. 路径与环境配置 (自动保存)", "1. Paths & Environment (Auto-Saved)"));
            using (new GUILayout.VerticalScope(EditorStyles.helpBox))
            {
                _scriptDir = EditorGUILayout.TextField(L("脚本生成目录", "Script Output Directory"), _scriptDir);
                _prefabDir = EditorGUILayout.TextField(L("预制体保存目录", "Prefab Output Directory"), _prefabDir);
                _sceneDir = EditorGUILayout.TextField(L("工作区场景目录", "Workspace Scene Directory"), _sceneDir);

                GUILayout.Space(5);
                _resolution = EditorGUILayout.Vector2Field(L("Canvas 默认分辨率", "Default Canvas Resolution"), _resolution);
                _matchWidthOrHeight = EditorGUILayout.Slider(L("宽高匹配 (Match Width-Height)", "Match (Width-Height)"), _matchWidthOrHeight, 0f, 1f);
            }

            Section(L("2. 基础结构", "2. Core Structure"));
            EditorGUILayout.HelpBox(
                L("UIRoot 和 Panel Template 统一从这里创建；保留 Hierarchy 右键入口，避免把常用操作散落到顶层菜单。",
                    "Create UIRoot and Panel Templates here; Hierarchy context menu entries are kept to avoid cluttering top-level menus."),
                MessageType.Info);
            using (new GUILayout.HorizontalScope())
            {
                if (PrimaryButton(L("生成或覆盖 UIRoot", "Create or Overwrite UIRoot"), GUILayout.Height(30)))
                {
                    UIKitEditor.CreateUIRootPrefab();
                }

                GUI.enabled = Selection.activeGameObject != null;
                if (GUILayout.Button(L("在当前选中节点下创建 Panel Template", "Create Panel Template Under Selection"), GUILayout.Height(30)))
                {
                    UIKitEditor.CreatePanelTemplateUnderSelection();
                }

                GUI.enabled = true;
            }

            Section(L("3. UI 工作区 (Workspace)", "3. UI Workspace"));
            EditorGUILayout.HelpBox(
                L("输入面板名称，一键创建独立的带相机 UI 编辑场景、逻辑脚本与标准预制体(自带 root 节点)。",
                    "Enter a panel name to create an isolated UI editing scene with camera, logic script, and standard prefab (including root node)."),
                MessageType.Info);

            using (new GUILayout.HorizontalScope())
            {
                GUILayout.Label(L("面板名称:", "Panel Name:"), GUILayout.Width(80));
                _newPanelName = EditorGUILayout.TextField(_newPanelName);
                if (GUILayout.Button(L("创建工作区", "Create Workspace"), GUILayout.Width(120), GUILayout.Height(24)))
                {
                    UIKitCodeGen.CreateUIWorkspace(_newPanelName, _scriptDir, _prefabDir, _sceneDir, _resolution,
                        _matchWidthOrHeight);
                }
            }

            Section(L("4. 代码生成与自动绑定 (Auto Bind)", "4. Code Generation & Auto Bind"));
            EditorGUILayout.HelpBox(
                L("提示：你现在可以直接在 Project 窗口使用 [Assets/UIKit/生成 UI 绑定代码]，或在 Hierarchy 窗口使用 [GameObject/UIKit/生成 UI 绑定代码] 进行快速绑定，无需每次打开此面板。",
                    "Tip: You can also right-click in the Project window ([Assets/UIKit/生成 UI 绑定代码]) or Hierarchy window ([GameObject/UIKit/生成 UI 绑定代码]) for quick binding without opening this panel."),
                MessageType.Info);

            GameObject selectedObj = Selection.activeGameObject;
            bool isValidSelection = selectedObj != null;

            GUI.enabled = isValidSelection;
            if (PrimaryButton(L("对当前选中对象生成代码并绑定", "Generate Code & Bind Selected Object"), GUILayout.Height(34)))
            {
                GameObject prefabAsset = selectedObj;
                if (PrefabUtility.IsPartOfPrefabInstance(selectedObj))
                {
                    prefabAsset = PrefabUtility.GetCorrespondingObjectFromSource(selectedObj);
                }
                else if (!PrefabUtility.IsPartOfPrefabAsset(selectedObj))
                {
                    Window.ShowNotification(new GUIContent(L("请先将 UI 保存为 Prefab！", "Please save the UI as a Prefab first!")));
                    return;
                }

                UIKitCodeGen.GenerateAndBind(prefabAsset, null); // null 表示使用 EditorPrefs 中的默认路径
            }

            GUI.enabled = true;

            if (!isValidSelection)
            {
                GUILayout.Label(L("当前未选中任何 GameObject", "No GameObject currently selected"), EditorStyles.centeredGreyMiniLabel);
            }
        }
    }
}
#endif
