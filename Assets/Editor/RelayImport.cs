using System;
using UnityEditor;
using UnityEngine;

// Synchronous import rules also apply to clean GameCI checkouts with no Library cache.
sealed class RelayImport : AssetPostprocessor
{
    public override uint GetVersion() => 4;

    void OnPreprocessModel()
    {
        if (!assetPath.StartsWith("Assets/Art/Models/", StringComparison.Ordinal)) return;
        var model = (ModelImporter)assetImporter;
        model.materialImportMode = ModelImporterMaterialImportMode.None;
        model.importAnimation = false;
        model.importCameras = model.importLights = false;
        model.importNormals = ModelImporterNormals.Import;
        model.importTangents = ModelImporterTangents.CalculateMikk;
        model.generateSecondaryUV = false;
        model.bakeAxisConversion = true;
        model.isReadable = false;
        model.meshCompression = ModelImporterMeshCompression.Off;
    }

    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith("Assets/Art/", StringComparison.Ordinal)) return;
        var t = (TextureImporter)assetImporter;
        bool probe = assetPath.EndsWith(".exr");
        bool directional = assetPath.EndsWith("Direction.png");
        bool baked = directional || assetPath.EndsWith("Transport.png");
        bool packed = assetPath.EndsWith("_Surface.png");
        t.textureType = TextureImporterType.Default;
        t.sRGBTexture = !probe && !baked && !packed;
        t.alphaSource = packed || directional ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
        t.alphaIsTransparency = false;
        t.isReadable = false;
        t.mipmapEnabled = true;
        t.wrapMode = baked || probe ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
        t.filterMode = FilterMode.Trilinear;
        t.anisoLevel = probe ? 1 : baked ? 4 : 8;
        t.maxTextureSize = baked || assetPath.EndsWith("Boards_Base.jpg") ? 4096 : 2048;
        if (probe)
        {
            t.textureShape = TextureImporterShape.TextureCube;
            t.generateCubemap = TextureImporterGenerateCubemap.Cylindrical;
            var settings = new SerializedObject(t);
            var convolution = settings.FindProperty("m_CubemapConvolution");
            if (convolution != null) { convolution.intValue = 1; settings.ApplyModifiedPropertiesWithoutUndo(); }
            t.maxTextureSize = 256;
        }
        var a = t.GetPlatformTextureSettings("Android");
        a.name = "Android";
        a.overridden = true;
        a.maxTextureSize = t.maxTextureSize;
        a.format = probe ? TextureImporterFormat.RGBAHalf :
            baked || packed || assetPath.Contains("Dial_") ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.ASTC_6x6;
        t.SetPlatformTextureSettings(a);
    }
}
