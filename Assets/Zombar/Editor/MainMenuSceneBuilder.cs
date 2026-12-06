using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Zombar;

namespace ZombarEditor
{
    public static class MainMenuSceneBuilder
    {
        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var view = new GameObject("Камера меню", typeof(Camera), typeof(AudioListener), typeof(BarHud));
            view.tag = "MainCamera";
            view.transform.position = Vector3.up * 1.64f;
            var camera = view.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.045f,.031f,.029f);
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/MainMenu.unity");
            EditorBuildSettings.scenes = new[] {
                new EditorBuildSettingsScene(scene.path, true),
                new EditorBuildSettingsScene("Assets/Scenes/ZombieBar.unity", true), new EditorBuildSettingsScene("Assets/Scenes/Death.unity", true)
            };
        }
    }
}
