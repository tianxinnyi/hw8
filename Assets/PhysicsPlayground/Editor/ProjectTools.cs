using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PhysicsPlayground.EditorTools
{
    /// <summary>编辑器工具：一键生成演示场景并写入 Build Settings。</summary>
    public static class ProjectTools
    {
        private const string ScenePath = "Assets/Scenes/Playground.unity";

        [MenuItem("物理游乐场/生成演示场景", false, 10)]
        public static void GenerateScene()
        {
            if (!Directory.Exists("Assets/Scenes")) Directory.CreateDirectory("Assets/Scenes");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject("物理游乐场");
            go.AddComponent<PlaygroundApp>();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);

            var scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            EditorBuildSettings.scenes = scenes;

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[物理游乐场] 已生成场景: " + ScenePath);
        }

        [MenuItem("物理游乐场/打开演示场景", false, 11)]
        public static void OpenScene()
        {
            if (File.Exists(ScenePath)) EditorSceneManager.OpenScene(ScenePath);
            else GenerateScene();
        }

        [MenuItem("物理游乐场/进入播放模式", false, 12)]
        public static void Play()
        {
            if (!File.Exists(ScenePath)) GenerateScene();
            else EditorSceneManager.OpenScene(ScenePath);
            EditorApplication.isPlaying = true;
        }

        /// <summary>批处理入口：Unity -batchmode -executeMethod PhysicsPlayground.EditorTools.ProjectTools.GenerateSceneBatch</summary>
        public static void GenerateSceneBatch()
        {
            GenerateScene();
        }
    }
}