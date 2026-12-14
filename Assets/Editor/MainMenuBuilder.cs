using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class MainMenuBuilder
{
    public const string ScenePath="Assets/Generated/MainMenu.unity";
    public static void Generate(Scene corridor)
    {
        var band=AssetDatabase.LoadAssetAtPath<FmBand>("Assets/Generated/CampaignBand.asset");
        if (!band) throw new InvalidOperationException("Missing campaign band for main menu");
        var menu=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
        SceneManager.SetActiveScene(menu);
        try
        {
            var root=new GameObject("Some Signal - Main Menu");
            var camera=root.AddComponent<Camera>();
            camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=new Color(.018f,.025f,.03f);
            camera.cullingMask=0;
            camera.allowHDR=false;
            camera.allowMSAA=false;
            camera.useOcclusionCulling=false;
            root.AddComponent<AudioListener>();
            root.AddComponent<SignalMainMenu>().band=band;
            if(!EditorSceneManager.SaveScene(menu,ScenePath))
                throw new InvalidOperationException("Unable to save main menu scene");
        }
        finally
        {
            SceneManager.SetActiveScene(corridor);
            EditorSceneManager.CloseScene(menu,true);
        }
    }
}
