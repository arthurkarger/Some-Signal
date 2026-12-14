using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
public static class SomeSignalAndroidBuild
{
    public static void Build(){
        if(EditorUserBuildSettings.activeBuildTarget!=BuildTarget.Android)throw new InvalidOperationException("Android target required");
        CorridorBuilder.Generate();
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-relayReview") >= 0) {
            WalkReview.Run();
            RadioReview.Run();
            PuzzleReview.Run();
            RelayReview.Capture();
        }
        PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android,"com.somesignal.game");
        PlayerSettings.bundleVersion="0.1.0";
        PlayerSettings.defaultInterfaceOrientation=UIOrientation.LandscapeLeft;
        PlayerSettings.Android.minSdkVersion=AndroidSdkVersions.AndroidApiLevel26;
        PlayerSettings.Android.targetArchitectures=AndroidArchitecture.ARM64;
        PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android,ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.useCustomKeystore=false;
        EditorUserBuildSettings.buildAppBundle=false;
        var args=Environment.GetCommandLineArgs();
        int i=Array.IndexOf(args,"-someSignalVersionCode");
        if(i>=0){if(i+1>=args.Length||!int.TryParse(args[i+1],out int code)||code<1||code>2100000000)throw new InvalidOperationException("Invalid version code");PlayerSettings.Android.bundleVersionCode=code;}
        i=Array.IndexOf(args,"-customBuildPath");
        string path=i>=0&&i+1<args.Length?args[i+1]:"build/Android/SomeSignal.apk";
        if(!path.EndsWith(".apk",StringComparison.OrdinalIgnoreCase))path=Path.Combine(path,"SomeSignal.apk");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
        AssetDatabase.SaveAssets();
        var result=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{MainMenuBuilder.ScenePath,"Assets/Generated/Corridor.unity"},locationPathName=path,target=BuildTarget.Android,options=BuildOptions.None});
        if(result.summary.result!=BuildResult.Succeeded)throw new InvalidOperationException("Build failed: "+result.summary.result);
    }
}
