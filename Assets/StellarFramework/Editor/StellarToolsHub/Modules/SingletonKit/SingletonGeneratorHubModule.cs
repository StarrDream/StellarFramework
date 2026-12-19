#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace StellarFramework.Editor.Modules
{
    [StellarTool("SingletonKit 注册表", "框架核心", 3,
        RequiredAssemblyNames = new[] { "StellarFramework.Singleton.Editor" })]
    public sealed class SingletonGeneratorHubModule : ToolModule
    {
        public override string Icon => "d_ScriptableObject Icon";
        public override string Description => L(
            "生成 SingletonRegister，确保运行时静态注册表与当前代码保持一致。",
            "Generate SingletonRegister to keep the runtime static registry in sync with current code.");

        public override void OnGUI()
        {
            EditorGUILayout.HelpBox(
                L("构建前会自动执行一次。这里保留手动入口，方便在编辑器内立即刷新单例静态注册表。",
                    "Runs automatically before build. Use this manual trigger to immediately refresh the singleton static registry in the Editor."),
                MessageType.Info);

            if (PrimaryButton(L("立即生成 SingletonRegister", "Generate SingletonRegister Now"), GUILayout.Height(34)))
            {
                SingletonGenerator.Generate();
            }
        }
    }
}
#endif
