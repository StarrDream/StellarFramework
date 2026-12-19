using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using StellarFramework.Res;
using UnityEditor;
using UnityEngine;

namespace StellarFramework.Editor.Modules
{
    /// <summary>
    /// ResKit 运行时资源审计工具。
    /// </summary>
    [StellarTool("ResKit 资源审计", "资源管理", 2,
        RequiredAssemblyNames = new[] { "StellarFramework.ResKit" })]
    public class ResKitAuditHubModule : ToolModule
    {
        public override string Icon => "d_SettingsIcon";
        public override string Description => L(
            "实时监控 ResKit 资源驻留状态、引用计数与持有者，用于排查资源泄漏。",
            "Monitor resident ResKit assets, reference counts, and owners in real time to diagnose leaks.");

        private const double RefreshInterval = 1.0;

        private readonly List<ResDataSnapshot> _snapshotList = new List<ResDataSnapshot>();

        private bool _autoRefresh = true;
        private Vector2 _scrollPosition;
        private object _sharedCacheInstance;
        private FieldInfo _sharedCacheField;
        private MethodInfo _gcMethod;
        private double _lastRefreshTime;
        private string _assetsMapStatus;

        private sealed class ResDataSnapshot
        {
            public string Key;
            public string Path;
            public string LoaderName;
            public int RefCount;
            public readonly List<string> Owners = new List<string>();
            public bool IsExpanded;
        }

        public override void OnEnable()
        {
            InitializeReflection();
            RefreshSnapshot();
        }

        public override void OnGUI()
        {
            DrawAssetsMapTools();

            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox(
                    L("AssetsMap 维护功能可直接使用；资源驻留、引用计数与持有者审计仅在游戏运行 (Play Mode) 时提供实时数据。",
                      "AssetsMap tools are always available; live asset residency, reference counts, and owner auditing require Play Mode."),
                    MessageType.Info);
                return;
            }

            if (_sharedCacheField == null)
            {
                EditorGUILayout.HelpBox(L("反射初始化失败，无法读取资源缓存。", "Reflection initialization failed; unable to inspect resource cache."), MessageType.Error);
                return;
            }

            DrawToolbar();
            HandleAutoRefresh();
            DrawResourceList();
        }

        private void DrawAssetsMapTools()
        {
            Section("AssetsMap");
            EditorGUILayout.LabelField(
                L("维护 backend-neutral 的 Assets/... 资源键常量。自动生成器会在相关资源变化时更新；这里提供显式手动重建入口。",
                  "Maintains backend-neutral Assets/... resource key constants. Auto-regenerates on asset changes; use below to rebuild manually."),
                EditorStyles.wordWrappedMiniLabel);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (PrimaryButton(L("重建 AssetsMap", "Rebuild AssetsMap"), GUILayout.Width(150)))
                {
                    bool changed = AssetsMapGenerator.GenerateIfNeeded();
                    _assetsMapStatus = changed
                        ? L("AssetsMap 已重新生成并导入。", "AssetsMap regenerated and imported.")
                        : L("AssetsMap 已是最新，无需改写。", "AssetsMap is already up to date.");
                    Debug.Log("[ResKit] " + _assetsMapStatus);
                }

                if (GUILayout.Button(L("定位生成文件", "Locate File"), GUILayout.Width(120)))
                {
                    UnityEngine.Object asset =
                        AssetDatabase.LoadMainAssetAtPath(AssetsMapGenerator.OutputAssetPath);
                    if (asset != null)
                    {
                        EditorGUIUtility.PingObject(asset);
                        Selection.activeObject = asset;
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(_assetsMapStatus))
            {
                EditorGUILayout.HelpBox(_assetsMapStatus, MessageType.None);
            }
        }

        private void InitializeReflection()
        {
            Type resMgrType = typeof(ResKit).Assembly.GetType("StellarFramework.Res.ResMgr");
            if (resMgrType == null)
            {
                Debug.LogError("[ResKitAuditHubModule] 初始化失败：无法通过反射获取 StellarFramework.Res.ResMgr 类型，请检查命名空间或类名是否变更。");
                return;
            }

            _sharedCacheField = resMgrType.GetField("_sharedCache", BindingFlags.NonPublic | BindingFlags.Static);
            if (_sharedCacheField == null)
            {
                Debug.LogError("[ResKitAuditHubModule] 初始化失败：无法获取 _sharedCache 字段。");
                return;
            }

            _gcMethod = resMgrType.GetMethod("GarbageCollect", BindingFlags.Public | BindingFlags.Static);
        }

        private void DrawToolbar()
        {
            using (new GUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                if (GUILayout.Button(L("手动刷新", "Refresh"), EditorStyles.toolbarButton, GUILayout.Width(80)))
                {
                    RefreshSnapshot();
                }

                _autoRefresh = GUILayout.Toggle(_autoRefresh, L("自动刷新 (1s)", "Auto Refresh (1s)"), EditorStyles.toolbarButton,
                    GUILayout.Width(115));

                GUILayout.FlexibleSpace();

                GUILayout.Label(L("驻留总数: {0}", "Resident: {0}", _snapshotList.Count), EditorStyles.miniLabel);

                if (GUILayout.Button(L("强制 GC 与卸载", "Force GC & Unload"), EditorStyles.toolbarButton, GUILayout.Width(130)))
                {
                    ExecuteGarbageCollect();
                }
            }
        }

        private void HandleAutoRefresh()
        {
            if (!_autoRefresh)
            {
                return;
            }

            if (EditorApplication.timeSinceStartup - _lastRefreshTime <= RefreshInterval)
            {
                return;
            }

            RefreshSnapshot();
            _lastRefreshTime = EditorApplication.timeSinceStartup;
            Window.Repaint();
        }

        private void RefreshSnapshot()
        {
            if (_sharedCacheField == null)
            {
                return;
            }

            _sharedCacheInstance = _sharedCacheField.GetValue(null);
            if (!(_sharedCacheInstance is IDictionary dict))
            {
                return;
            }

            Dictionary<string, bool> expandStates = new Dictionary<string, bool>();
            foreach (ResDataSnapshot snap in _snapshotList)
            {
                expandStates[snap.Key] = snap.IsExpanded;
            }

            _snapshotList.Clear();

            foreach (DictionaryEntry kvp in dict)
            {
                if (!(kvp.Value is ResData resData))
                {
                    continue;
                }

                ResDataSnapshot snapshot = new ResDataSnapshot
                {
                    Key = kvp.Key.ToString(),
                    Path = resData.Path,
                    LoaderName = resData.LoaderName,
                    RefCount = resData.RefCount
                };

                if (expandStates.TryGetValue(snapshot.Key, out bool isExpanded))
                {
                    snapshot.IsExpanded = isExpanded;
                }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
                if (resData.Owners != null)
                {
                    foreach (string owner in resData.Owners)
                    {
                        snapshot.Owners.Add(owner);
                    }
                }
#endif
                _snapshotList.Add(snapshot);
            }

            _snapshotList.Sort((a, b) =>
            {
                int refCompare = b.RefCount.CompareTo(a.RefCount);
                return refCompare != 0
                    ? refCompare
                    : string.Compare(a.Path, b.Path, StringComparison.Ordinal);
            });
        }

        private void DrawResourceList()
        {
            if (_snapshotList.Count == 0)
            {
                GUILayout.Space(20);
                GUILayout.BeginHorizontal();
                GUILayout.FlexibleSpace();
                GUILayout.Label(L("当前无驻留资源", "No resident resources"), EditorStyles.centeredGreyMiniLabel);
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
                return;
            }

            _scrollPosition = EditorGUILayout.BeginScrollView(_scrollPosition);

            foreach (ResDataSnapshot snap in _snapshotList)
            {
                using (new GUILayout.VerticalScope("box"))
                {
                    using (new GUILayout.HorizontalScope())
                    {
                        snap.IsExpanded = EditorGUILayout.Foldout(snap.IsExpanded, snap.Path, true,
                            EditorStyles.foldoutHeader);

                        GUILayout.FlexibleSpace();
                        GUILayout.Label($"[{snap.LoaderName}]", EditorStyles.miniLabel, GUILayout.Width(100));

                        Color defaultColor = GUI.contentColor;
                        if (snap.RefCount == 0)
                        {
                            GUI.contentColor = Color.red;
                        }
                        else if (snap.RefCount > 5)
                        {
                            GUI.contentColor = Color.cyan;
                        }

                        GUILayout.Label($"Ref: {snap.RefCount}", EditorStyles.boldLabel, GUILayout.Width(60));
                        GUI.contentColor = defaultColor;
                    }

                    if (!snap.IsExpanded)
                    {
                        continue;
                    }

                    EditorGUI.indentLevel++;
                    if (snap.Owners.Count == 0)
                    {
                        EditorGUILayout.LabelField(L("无明确持有者（可能存在泄漏或处于对象池游离状态）", "No explicit owner (possible leak or pooled asset)"), Window.DangerButtonStyle);
                    }
                    else
                    {
                        foreach (string owner in snap.Owners)
                        {
                            EditorGUILayout.LabelField($"-> {owner}", EditorStyles.miniLabel);
                        }
                    }

                    EditorGUI.indentLevel--;
                }
            }

            EditorGUILayout.EndScrollView();
        }

        private void ExecuteGarbageCollect()
        {
            if (_gcMethod == null)
            {
                Debug.LogError("[ResKitAuditHubModule] 无法调用 GarbageCollect 方法。");
                return;
            }

            _gcMethod.Invoke(null, null);
            RefreshSnapshot();
            Window.ShowNotification(new GUIContent(L("已触发强制 GC 与资源卸载", "Forced GC & resource unload triggered")));
        }
    }
}
