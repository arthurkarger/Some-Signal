using System;
using System.IO;
using UnityEditor;
using UnityEngine;

internal static class PeripheralSpiritAsset
{
    static string Normalize(string value)
    {
        return value.ToLowerInvariant().Replace(" ","").Replace("_","").Replace("-","").Replace("í","i");
    }

    public static GameObject Find()
    {
        var resource=Resources.Load<GameObject>("Paranormal/Spirit");
        if (resource) return resource;
        foreach (var guid in AssetDatabase.FindAssets("t:Prefab",new[]{"Assets/Art/Models"}))
        {
            var path=AssetDatabase.GUIDToAssetPath(guid);
            if (!Matches(path)) continue;
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (model) return model;
        }
        foreach (var guid in AssetDatabase.FindAssets("t:Model",new[]{"Assets/Art/Models"}))
        {
            var path=AssetDatabase.GUIDToAssetPath(guid);
            if (!Matches(path)) continue;
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (model) return model;
        }
        Debug.LogWarning("Peripheral spirit inactive: original spirit model not imported. See Docs/FM.md.");
        return null;
    }

    static bool Matches(string path)
    {
        string name=Normalize(Path.GetFileNameWithoutExtension(path));
        return name=="spirit" || name=="ghost" || name=="aouvinte" || name=="ouvinte" ||
            name=="listener" || name=="thelistener" || name=="espirito";
    }
}
