using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using StellarFramework.Event;
using Object = UnityEngine.Object;

namespace StellarFramework.Editor.Modules
{
    /// <summary>
    /// EventKit 运行时事件链路追踪工具
    /// 职责：在 Editor 环境下通过反射穿透泛型静态类的物理隔离，可视化当前内存中活跃的事件与监听者。
    /// </summary>
    [StellarTool("EventKit 链路追踪", "框架核心", 2,
        RequiredAssemblyNames = new[] { "StellarFramework.EventKit" })]
    public class EventKitTrackerHubModule : ToolModule
    {
        public override string Icon => "d_EventSystem Icon";
        public override string Description => L(
            "实时监控 EventKit 中所有活跃的强类型事件，定位事件流转与监听者泄漏。",
            "Monitor all active strongly-typed events in EventKit in real time to trace event flow and listener leaks.");

        private bool _autoRefresh = true;
        private Vector2 _scrollPosition;
        private double _lastRefreshTime;
        private const double RefreshInterval = 1.0;

        private readonly List<EventSnapshot> _snapshots = new List<EventSnapshot>();
        private readonly Dictionary<string, bool> _foldoutStates = new Dictionary<string, bool>();

        // 反射缓存
        private Type _typeEventBoxGeneric;
        private bool _reflectionInitialized;

        private class EventSnapshot
        {
            public string EventName;
            public string EventCategory; // "TypeEvent"
            public int ListenerCount;
            public List<ListenerSnapshot> Listeners = new List<ListenerSnapshot>();
        }

        private class ListenerSnapshot
        {
            public string TargetName;
            public string MethodName;
            public Object TargetObject; // 用于在 Editor 中 Ping
        }

        public override void OnEnable()
        {
            InitializeReflection();
            RefreshSnapshots();
        }

        private void InitializeReflection()
        {
            if (_reflectionInitialized) return;

            try
            {
                // 获取 TypeEvent 的 EventBox<T>
                _typeEventBoxGeneric = typeof(GlobalTypeEvent).GetNestedType("EventBox`1", BindingFlags.NonPublic);
                _reflectionInitialized = _typeEventBoxGeneric != null;
            }
            catch (Exception e)
            {
                Debug.LogError($"[EventKitTracker] 反射初始化失败: {e.Message}");
            }
        }

        public override void OnGUI()
        {
            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox(L("事件链路追踪仅在游戏运行 (Play Mode) 时提供实时数据。", "Event tracking provides live data only during Play Mode."), MessageType.Info);
                return;
            }

            if (!_reflectionInitialized)
            {
                EditorGUILayout.HelpBox(L("反射初始化失败，无法读取事件缓存。", "Reflection initialization failed; unable to read event cache."), MessageType.Error);
                return;
            }

            DrawToolbar();
            HandleAutoRefresh();
            DrawEventList();
        }

        private void DrawToolbar()
        {
            using (new GUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                if (GUILayout.Button(L("手动刷新", "Refresh"), EditorStyles.toolbarButton, GUILayout.Width(80)))
                {
                    RefreshSnapshots();
                }

                _autoRefresh = GUILayout.Toggle(_autoRefresh, L("自动刷新 (1s)", "Auto Refresh (1s)"), EditorStyles.toolbarButton,
                    GUILayout.Width(115));

                GUILayout.FlexibleSpace();

                int totalListeners = _snapshots.Sum(s => s.ListenerCount);
                GUILayout.Label(L("活跃事件类: {0} | 监听者总数: {1}", "Active Events: {0} | Total Listeners: {1}", _snapshots.Count, totalListeners), EditorStyles.miniLabel);
            }
        }

        private void HandleAutoRefresh()
        {
            if (!_autoRefresh) return;

            if (EditorApplication.timeSinceStartup - _lastRefreshTime > RefreshInterval)
            {
                RefreshSnapshots();
                _lastRefreshTime = EditorApplication.timeSinceStartup;
                Window.Repaint();
            }
        }

        private void RefreshSnapshots()
        {
            _snapshots.Clear();
            ScanTypeEvents();

            // 排序：按监听者数量降序，再按名称升序
            _snapshots.Sort((a, b) =>
            {
                int countCompare = b.ListenerCount.CompareTo(a.ListenerCount);
                return countCompare != 0
                    ? countCompare
                    : string.Compare(a.EventName, b.EventName, StringComparison.Ordinal);
            });
        }

        private void ScanTypeEvents()
        {
            if (_typeEventBoxGeneric == null) return;

            // Unity 2019.2+ 使用 TypeCache；Unity 2018 使用反射回退。
            var eventTypes = GetTypeEventTypes();

            foreach (var type in eventTypes)
            {
                if (type.IsAbstract || type.IsInterface) continue;

                try
                {
                    Type boxType = _typeEventBoxGeneric.MakeGenericType(type);
                    FieldInfo subField = boxType.GetField("Subscribers", BindingFlags.Public | BindingFlags.Static);
                    if (subField == null) continue;

                    Delegate del = subField.GetValue(null) as Delegate;
                    if (del != null)
                    {
                        var invList = del.GetInvocationList();
                        if (invList.Length > 0)
                        {
                            var snapshot = new EventSnapshot
                            {
                                EventName = type.Name,
                                EventCategory = "TypeEvent",
                                ListenerCount = invList.Length
                            };

                            foreach (var d in invList)
                            {
                                snapshot.Listeners.Add(CreateListenerSnapshot(d));
                            }

                            _snapshots.Add(snapshot);
                        }
                    }
                }
                catch (Exception)
                {
                    // 忽略泛型实例化失败的异常（例如某些泛型约束不匹配的边缘情况）
                }
            }
        }

        private static IEnumerable<Type> GetTypeEventTypes()
        {
#if UNITY_2019_2_OR_NEWER
            return TypeCache.GetTypesDerivedFrom<ITypeEvent>();
#else
            return AppDomain.CurrentDomain.GetAssemblies()
                .SelectMany(GetLoadableTypes)
                .Where(type => type != null && typeof(ITypeEvent).IsAssignableFrom(type));
#endif
        }

#if !UNITY_2019_2_OR_NEWER
        private static IEnumerable<Type> GetLoadableTypes(Assembly assembly)
        {
            try
            {
                return assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException exception)
            {
                return exception.Types.Where(type => type != null);
            }
        }
#endif

        private ListenerSnapshot CreateListenerSnapshot(Delegate d)
        {
            var ls = new ListenerSnapshot();
            ls.MethodName = d.Method.Name;

            if (d.Target != null)
            {
                ls.TargetName = d.Target.GetType().Name;
                if (d.Target is Object unityObj)
                {
                    ls.TargetObject = unityObj;
                    ls.TargetName = unityObj.name + $" ({ls.TargetName})";
                }
            }
            else
            {
                ls.TargetName = L("静态方法", "Static Method");
            }

            // 识别编译器生成的闭包 (Lambda)
            if (ls.MethodName.Contains("<") && ls.MethodName.Contains(">"))
            {
                ls.MethodName = "[Lambda/Closure] " + ls.MethodName;
            }

            return ls;
        }

        private void DrawEventList()
        {
            if (_snapshots.Count == 0)
            {
                GUILayout.Space(20);
                GUILayout.BeginHorizontal();
                GUILayout.FlexibleSpace();
                GUILayout.Label(L("当前无活跃事件", "No active events"), EditorStyles.centeredGreyMiniLabel);
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
                return;
            }

            _scrollPosition = EditorGUILayout.BeginScrollView(_scrollPosition);

            foreach (var snap in _snapshots)
            {
                using (new GUILayout.VerticalScope("box"))
                {
                    // 1. 将变量声明提前到 using 块外部，扩大其作用域
                    bool isExp = false;

                    using (new GUILayout.HorizontalScope())
                    {
                        // 2. 这里不再使用 out bool，而是直接使用外部声明的 isExp
                        if (!_foldoutStates.TryGetValue(snap.EventName, out isExp))
                        {
                            isExp = false;
                        }

                        isExp = EditorGUILayout.Foldout(isExp, snap.EventName, true, EditorStyles.foldoutHeader);
                        _foldoutStates[snap.EventName] = isExp;

                        GUILayout.FlexibleSpace();

                        GUI.contentColor = snap.EventCategory == "TypeEvent"
                            ? new Color(0.4f, 0.8f, 1f)
                            : new Color(1f, 0.8f, 0.4f);
                        GUILayout.Label($"[{snap.EventCategory}]", EditorStyles.miniLabel, GUILayout.Width(80));
                        GUI.contentColor = Color.white;

                        GUILayout.Label(L("监听者: {0}", "Listeners: {0}", snap.ListenerCount), EditorStyles.boldLabel,
                            GUILayout.Width(90));
                    }

                    // 3. 现在这里可以正常访问到 isExp 了
                    if (isExp)
                    {
                        EditorGUI.indentLevel++;
                        foreach (var listener in snap.Listeners)
                        {
                            using (new GUILayout.HorizontalScope())
                            {
                                GUILayout.Label("->", GUILayout.Width(20));

                                if (listener.TargetObject != null)
                                {
                                    if (GUILayout.Button(listener.TargetName, EditorStyles.linkLabel,
                                            GUILayout.Width(200)))
                                    {
                                        EditorGUIUtility.PingObject(listener.TargetObject);
                                        Selection.activeObject = listener.TargetObject;
                                    }
                                }
                                else
                                {
                                    GUILayout.Label(listener.TargetName, GUILayout.Width(200));
                                }

                                GUILayout.Label($" :: {listener.MethodName}", EditorStyles.miniLabel);
                            }
                        }

                        EditorGUI.indentLevel--;
                    }
                }
            }

            EditorGUILayout.EndScrollView();
        }
    }
}
