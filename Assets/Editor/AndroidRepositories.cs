#if UNITY_ANDROID
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor.Android;
using UnityEngine;

// Shared runners can hit Maven Central's IP rate limit while resolving the
// Android Gradle plugin. Preserve google(), the plugin portal and Central.
public sealed class AndroidRepositories : IPostGenerateGradleAndroidProject
{
    public int callbackOrder => 100;

    public void OnPostGenerateGradleAndroidProject(string path)
    {
        if (!Application.isBatchMode) return;
        string root = Directory.GetParent(path).FullName;
        foreach (string file in new[] { "settings.gradle", "build.gradle" })
        {
            string target = Path.Combine(root, file);
            if (!File.Exists(target)) continue;
            string original = File.ReadAllText(target);
            const string mirror = "https://maven-central.storage-download.googleapis.com/maven2/";
            if (original.Contains(mirror)) continue;
            string updated = Regex.Replace(original,
                @"(?m)^([ \t]*)(?=(?:gradlePluginPortal|mavenCentral)\s*\()",
                "$1maven { url = uri('" + mirror + "') }\n$1");
            if (updated == original) continue;
            File.WriteAllText(target, updated);
            Debug.Log("Configured Maven Central mirror in " + file);
        }
    }
}
#endif
