using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CreateStartMenuSceneTool
{
    private const string StartMenuScenePath = "Assets/Scenes/StartMenu.unity";
    private const string GameplayScenePath = "Assets/Scenes/PolytopeGameEnvironment.unity";

    [MenuItem("Tools/EAS/Add Start Menu To Current Scene")]
    public static void AddStartMenuToCurrentScene()
    {
        if (Object.FindFirstObjectByType<StartMenuManager>() == null)
        {
            var menuGo = new GameObject("StartMenuManager");
            menuGo.AddComponent<StartMenuManager>();
            EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        }

        EditorUtility.DisplayDialog(
            "Start Menu Added",
            "StartMenuManager berhasil ditambahkan ke scene aktif.\n\nSimpan scene (Ctrl+S) lalu tekan Play!",
            "OK");
    }

    [MenuItem("Tools/EAS/Create Start Menu Scene")]
    public static void CreateStartMenuScene()
    {
        Scene newScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var camGo = new GameObject("Main Camera");
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.05f, 0.05f, 0.07f, 1f);
        camGo.tag = "MainCamera";

        var menuGo = new GameObject("StartMenuManager");
        menuGo.AddComponent<StartMenuManager>();

        EditorSceneManager.SaveScene(newScene, StartMenuScenePath);
        AssetDatabase.Refresh();

        var scenes = new List<EditorBuildSettingsScene>
        {
            new EditorBuildSettingsScene(StartMenuScenePath, true),
            new EditorBuildSettingsScene(GameplayScenePath, true)
        };
        EditorBuildSettings.scenes = scenes.ToArray();

        Debug.Log("[CreateStartMenuSceneTool] StartMenu.unity created and added as Scene 0 in Build Settings.");
        EditorUtility.DisplayDialog(
            "Start Menu Ready",
            "Scene StartMenu.unity berhasil dibuat dan didaftarkan sebagai Scene 0 di Build Settings.\n\nTekan Play untuk mencoba Start Menu!",
            "OK");
    }
}
