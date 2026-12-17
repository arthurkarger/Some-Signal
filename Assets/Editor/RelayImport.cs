using System;
using UnityEditor;
using UnityEngine;

// Synchronous import rules also apply to clean GameCI checkouts with no Library cache.
sealed class RelayImport : AssetPostprocessor
{
    public override uint GetVersion() => 6;

    void OnPreprocessAudio()
    {
        if (!assetPath.StartsWith("Assets/Resources/Audio/StepWood", StringComparison.Ordinal)) return;
        // Sample-accurate seeks to the heel strike for the two short clips only.
        var importer = (AudioImporter)assetImporter;
        var settings = importer.defaultSampleSettings;
        settings.loadType = AudioClipLoadType.DecompressOnLoad;
        settings.compressionFormat = AudioCompressionFormat.PCM;
        importer.defaultSampleSettings = settings;
    }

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
        bool direct = assetPath.EndsWith("Transport.png");
        bool lut = assetPath.EndsWith("SplitSum.png");
        bool baked = !probe && assetPath.StartsWith("Assets/Art/Lighting/", StringComparison.Ordinal);
        bool packed = assetPath.EndsWith("_Surface.png");
        bool groom = assetPath.EndsWith("/Protagonist/Groom.png", StringComparison.Ordinal);
        if (groom)
        {
            t.mipMapsPreserveCoverage = true;
            t.alphaTestReferenceValue = .34f;
        }
        t.textureType = TextureImporterType.Default;
        t.sRGBTexture = !probe && !baked && !packed;
        t.alphaSource = groom || packed || directional || direct ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
        t.alphaIsTransparency = groom;
        t.isReadable = false;
        t.mipmapEnabled = !lut;
        t.wrapMode = baked || probe ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
        t.filterMode = FilterMode.Trilinear;
        t.anisoLevel = probe ? 1 : baked ? 4 : 8;
        t.maxTextureSize = baked || assetPath.EndsWith("Boards_Base.jpg") ? 4096 : 2048;
        if (baked || assetPath.Contains("/Protagonist/") || assetPath.EndsWith("/Entry_Surface.png") || assetPath.EndsWith("/Spray_Surface.png"))
        {
            // Preserve linear data and the independent fourth source on desktop.
            var pc = t.GetPlatformTextureSettings("Standalone");
            pc.name = "Standalone";
            pc.overridden = true;
            pc.maxTextureSize = t.maxTextureSize;
            pc.format = lut ? TextureImporterFormat.RGBA32 : TextureImporterFormat.BC7;
            t.SetPlatformTextureSettings(pc);
        }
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
        a.format = lut ? TextureImporterFormat.RGBA32 : probe ? TextureImporterFormat.RGBAHalf :
            baked || packed || groom || assetPath.Contains("Dial_") ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.ASTC_6x6;
        t.SetPlatformTextureSettings(a);
    }
}
