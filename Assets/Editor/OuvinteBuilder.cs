using System.IO;
using UnityEditor;
using UnityEngine;

public static partial class CorridorBuilder
{
    static GameObject BuildOuvinte()
    {
        const string folder = Art + "Models/Ouvinte/";
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(folder + "Ouvinte.fbx");
        if (!model) return PeripheralSpiritAsset.Find();

        var shader = Load<Shader>("Assets/Shaders/Study.shader");
        var root = new GameObject("Ouvinte");
        try
        {
            var body = Object.Instantiate(model, root.transform, false);
            body.name = "Ouvinte_II";
            var parts = body.GetComponentsInChildren<MeshRenderer>();
            if (parts.Length != 5) throw new InvalidDataException("Unexpected Ouvinte FBX layout");
            foreach (var part in parts)
            {
                string map = "Detalhes";
                float rough;
                switch (part.name)
                {
                    case "Skin": map = "Pele"; rough = .59f; break;
                    case "Fabric": map = "Crepe"; rough = .76f; break;
                    case "Hair": rough = .46f; break;
                    case "Brass": rough = .34f; break;
                    case "Glass":
                        // Face the player (+Z) regardless of the FBX axis conversion.
                        if (part.bounds.center.z < 0) body.transform.Rotate(0, 180, 0, Space.World);
                        rough = .235f;
                        break;
                    default: throw new InvalidDataException("Unknown Ouvinte part " + part.name);
                }
                var mat = GetOrCreate("Ouvinte_" + part.name + ".mat", () => new Material(shader));
                mat.shader = shader;
                mat.SetTexture("_BaseMap", Load<Texture2D>(folder + map + ".png"));
                mat.SetTexture("_Surface", map == "Detalhes" ? null : Load<Texture2D>(folder + map + "_Surface.png"));
                mat.SetTexture("_Probe", Load<Cubemap>(Art + "Lighting/Study.exr"));
                mat.SetTexture("_SplitSum", Load<Texture2D>(Art + "Lighting/SplitSum.png"));
                mat.SetFloat("_ProbeDiffuse", 1);
                mat.SetFloat("_Strength", map == "Detalhes" ? 0 : 1);
                mat.SetFloat("_Rough", rough);
                mat.SetFloat("_Metal", part.name == "Brass" ? .83f : 0);
                mat.SetFloat("_Cull", part.name == "Fabric" ? 0 : 2);
                part.sharedMaterial = mat;
            }
            return PrefabUtility.SaveAsPrefabAsset(root, Root + "/Ouvinte.prefab");
        }
        finally { Object.DestroyImmediate(root); }
    }
}
