using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static partial class CorridorBuilder
{
    const string Root = "Assets/Generated";
    const string ScenePath = Root + "/Corridor.unity";
    const string Art = "Assets/Art/";
    const string SprayPath = Art + "Steam/Spray_Surface.png";
    const string URP = "Packages/com.unity.render-pipelines.universal/";
    const int FloorLayer = 27;
    static bool Mobile => EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android;

#pragma warning disable 0649 // Fields populated by JsonUtility.
    [Serializable] sealed class Finish
    {
        public string name, baseMap, color;
        public float metal, rough, strength, emission;
    }

    [Serializable] sealed class Piece
    {
        public string name;
        public float[] center, size;
        public int triangles;
        public Vector3 Center => new Vector3(center[0], center[1], center[2]);
        public Vector3 Size => new Vector3(size[0], size[1], size[2]);
    }

    [Serializable] sealed class Interior
    {
        public Finish[] materials;
        public Piece[] meshes;
    }
#pragma warning restore 0649

    static CorridorBuilder() => EditorApplication.delayCall += FirstImport;

    static void FirstImport()
    {
        if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty) return;
        // Existing generated scenes may predate the projection texture.
        var door = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Relay_Walnut.mat");
        if (!File.Exists(ScenePath) || !File.Exists(MainMenuBuilder.ScenePath) ||
            !File.Exists(Root + "/RelaySpecular.asset") || !File.Exists(Root + "/CampaignBand.asset") ||
            !File.Exists(Root + "/Bath_Ivory.mat") || !File.Exists(Root + "/SilverSteam.mat") ||
            !File.Exists(Root + "/Nursery_Wallpaper.mat") || !File.Exists(Root + "/Player_Skin.mat") ||
            !door || !door.HasProperty("_SprayMap") || !door.GetTexture("_SprayMap") ||
            File.GetLastWriteTimeUtc(ScenePath) < File.GetLastWriteTimeUtc("Assets/Scripts/BehindDoorDirector.cs"))
            Generate();
    }

    static T Load<T>(string path) where T : Object
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (!asset) throw new InvalidDataException("Missing or invalid " + typeof(T).Name + " at " + path);
        return asset;
    }

    static T GetOrCreate<T>(string file, Func<T> factory) where T : Object
    {
        string path = Root + "/" + file;
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (!asset)
        {
            asset = factory();
            AssetDatabase.CreateAsset(asset, path);
        }
        EditorUtility.SetDirty(asset);
        return asset;
    }

    static void ConfigurePipeline()
    {
        // On a clean -batchmode checkout the first render loop hasn't run yet.
        var globals = typeof(UniversalRenderPipelineAsset).Assembly.GetType(
            "UnityEngine.Rendering.Universal.UniversalRenderPipelineGlobalSettings");
        globals?.GetMethod("Ensure", System.Reflection.BindingFlags.NonPublic |
            System.Reflection.BindingFlags.Static)?.Invoke(null, new object[] { true });

        var renderer = GetOrCreate("RelayRenderer.asset", () => ScriptableObject.CreateInstance<UniversalRendererData>());
        renderer.postProcessData = Load<PostProcessData>(URP + "Runtime/Data/PostProcessData.asset");
        var pipeline = GetOrCreate("RelayPipeline.asset", () => UniversalRenderPipelineAsset.Create(renderer));
        pipeline.supportsHDR = true;
        pipeline.msaaSampleCount = 1;
        pipeline.renderScale = 1f;
        pipeline.useSRPBatcher = true;
        pipeline.supportsCameraOpaqueTexture = false;
        pipeline.supportsCameraDepthTexture = false;
        var settings = new SerializedObject(pipeline);
        var precision = settings.FindProperty("m_HDRColorBufferPrecision");
        if (precision != null) precision.intValue = 1; // HDRColorBufferPrecision._64Bits

        settings.FindProperty("m_ReflectionProbeBlending").boolValue = true;
        settings.FindProperty("m_ReflectionProbeBoxProjection").boolValue = true;
        settings.FindProperty("m_MainLightShadowsSupported").boolValue = false;
        settings.FindProperty("m_AdditionalLightShadowsSupported").boolValue = false;
        settings.ApplyModifiedPropertiesWithoutUndo();
        GraphicsSettings.defaultRenderPipeline = pipeline;
        QualitySettings.renderPipeline = pipeline;
        PlayerSettings.SetStaticBatchingForPlatform(EditorUserBuildSettings.activeBuildTarget, true);
        PlayerSettings.colorSpace = ColorSpace.Linear;
    }

    static T Effect<T>(VolumeProfile profile) where T : VolumeComponent
    {
        if (!profile.TryGet<T>(out var effect))
        {
            effect = profile.Add<T>();
            AssetDatabase.AddObjectToAsset(effect, profile);
        }
        EditorUtility.SetDirty(effect);
        return effect;
    }

    static Volume Grade()
    {
        var volume = new GameObject("Evening grade").AddComponent<Volume>();
        volume.isGlobal = true;
        var profile = GetOrCreate("Evening.asset", () => ScriptableObject.CreateInstance<VolumeProfile>());
        volume.sharedProfile = profile;
        Effect<Tonemapping>(profile).mode.Override(TonemappingMode.ACES);
        var color = Effect<ColorAdjustments>(profile);
        color.postExposure.Override(.31f);
        color.saturation.Override(-4f);
        color.contrast.Override(-4f);
        var grain = Effect<FilmGrain>(profile);
        grain.type.Override(FilmGrainLookup.Thin1);
        grain.intensity.Override(0f);
        grain.response.Override(.8f);
        var bloom = Effect<Bloom>(profile);
        bloom.intensity.Override(.041f);
        bloom.threshold.Override(1.03f);
        bloom.scatter.Override(.43f);
        bloom.clamp.Override(6f);
        return volume;
    }

    static Dictionary<string, Material> Finishes(Interior spec)
    {
        var shader = Load<Shader>("Assets/Shaders/RelayInterior.shader");
        if (ShaderUtil.ShaderHasError(shader))
            throw new InvalidDataException(string.Join("\n", ShaderUtil.GetShaderMessages(shader).Select(e => e.message)));
        var map = Load<Texture2D>(Art + "Lighting/Transport.png");
        var field = Load<Texture2D>(Art + "Lighting/Direction.png");
        var entry = Load<Texture2D>(Art + "Steam/Entry_Surface.png");
        var spray = Load<Texture2D>(SprayPath);
        if (spray.width != 2048 || spray.height != 2048)
            throw new InvalidDataException("Incorrect entry projection atlas resolution");
        if (map.width != 4096 || map.height != 4096 || field.width != 2048 || field.height != 2048)
            throw new InvalidDataException("Incorrect lightmap resolution");
        var result = new Dictionary<string, Material>();
        foreach (var f in spec.materials)
        {
            if (!ColorUtility.TryParseHtmlString("#" + f.color, out var color))
                throw new InvalidDataException(f.name);
            var mat = GetOrCreate("Relay_" + f.name + ".mat", () => new Material(shader));
            mat.shader = shader;
            var source = Art + "Surfaces/" + f.baseMap;
            mat.SetTexture("_BaseMap", Load<Texture2D>(source + "_Base.jpg"));
            mat.SetTexture("_Surface", f.strength > 0 ? Load<Texture2D>(source + "_Surface.png") : null);
            mat.SetTexture("_Transport", map);
            mat.SetTexture("_EntryMap",entry);
            mat.SetTexture("_SprayMap",spray);
            mat.SetTexture("_Direction", field);
            foreach (var key in new[] { "Secondary", "Combined", "Bounce0", "Bounce1", "Bounce2", "SplitSum" })
                mat.SetTexture("_"+key,Load<Texture2D>(Art + "Lighting/"+key+".png"));
            mat.SetColor("_Tint", color);
            mat.SetTexture("_Residue", Load<Texture2D>(Art + "Surfaces/Damask_Base.jpg"));
            mat.SetFloat("_Floor", f.name == "Boards" ? 1 : 0);
            mat.enableInstancing = true;
            mat.SetFloat("_Metal", f.metal);
            mat.SetFloat("_Rough", f.rough);
            mat.SetFloat("_Strength", f.strength);
            mat.SetFloat("_Glow", f.emission);
            mat.SetFloat("_Cloth", f.name == "Linen" ? 1 : 0);
            mat.SetFloat("_Glass", f.name == "Night" ? 1 : 0);
            mat.SetFloat("_Wear", f.name == "Lime" || f.name == "Damask" ? 1f : 0f);
            mat.SetFloat("_Cull", (float)(f.name == "Leaf" || f.name == "Linen" ? CullMode.Off : CullMode.Back));
            result.Add(f.name, mat);
        }
        return result;
    }

    static void Assemble(Interior spec, Dictionary<string, Material> finishes)
    {
        var pieces = spec.meshes.ToDictionary(p => p.name);
        var house = new GameObject("Relay house").transform;
        int triangles = 0;
        foreach (string file in new[] { "House", "Door", "Window", "Frame", "Cabinet", "Sconce" })
        {
            var prefab = Load<GameObject>(Art + "Models/" + file + ".fbx");
            var root = Object.Instantiate(prefab, house);
            root.name = file;
            var renderers = root.GetComponentsInChildren<MeshRenderer>();
            // Unity mirrors the FBX forward axis. Select the orientation against Blender's metre bounds.
            var first = renderers.OrderByDescending(r => pieces[r.name].Center.sqrMagnitude).First();
            var expected = pieces[first.name].Center;
            if ((first.bounds.center - expected).magnitude > .01f)
                root.transform.Rotate(0, 180, 0, Space.World);

            foreach (var r in renderers)
            {
                var p = pieces[r.name];
                var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                if ((r.bounds.center - p.Center).magnitude > .01f || (r.bounds.size - p.Size).magnitude > .01f)
                    throw new InvalidDataException($"FBX placement {r.name}: {r.bounds} expected {p.Center} / {p.Size}");
                if (!mesh.HasVertexAttribute(VertexAttribute.TexCoord1) ||
                    !mesh.HasVertexAttribute(VertexAttribute.Tangent) || mesh.subMeshCount != 1)
                    throw new InvalidDataException("UV2, tangent or material slot missing on " + r.name);
                triangles += (int)mesh.GetIndexCount(0) / 3;
                r.sharedMaterial = finishes[r.name.Split('_').Last()];
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
                if (r.name.EndsWith("_Boards")) r.gameObject.layer = FloorLayer;
                // Only the minute inlays and switch screws disappear at a distance.
                if (r.name.StartsWith("Sconce_Plate_Brass") || r.name.StartsWith("Sconce_Power_Brass") ||
                    r.name == "Cabinet_Mail_Flap" || r.name == "Cabinet_Mail_Brass")
                {
                    var lod = r.gameObject.AddComponent<LODGroup>();
                    lod.SetLODs(new[] { new LOD(.012f,new Renderer[]{ r }) });
                    lod.RecalculateBounds();
                }
                var flags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic;
                if (file == "House" || file == "Door") flags |= StaticEditorFlags.OccluderStatic;
                GameObjectUtility.SetStaticEditorFlags(r.gameObject, flags);
                pieces.Remove(r.name);
            }
        }
        if (pieces.Count != 0 || triangles != spec.meshes.Sum(p => p.triangles))
            throw new InvalidDataException($"Incomplete model import, missing {pieces.Count}, received {triangles} triangles");
        Debug.Log($"Relay verified {spec.meshes.Length} meshes, {triangles} triangles, {finishes.Count} shared materials.");
    }

    static void Probe(string name, Vector3 location, Vector3 center, Vector3 size)
    {
        var probe = new GameObject(name + " reflection").AddComponent<ReflectionProbe>();
        probe.transform.position = location;
        probe.center = center - location;
        probe.size = size;
        probe.boxProjection = true;
        probe.mode = ReflectionProbeMode.Custom;
        probe.customBakedTexture = Load<Cubemap>(Art + "Lighting/" + name + ".exr");
        probe.intensity = 1f;
    }

    static void Collision()
    {
        var collision = new GameObject("Walkable boundaries");
        void Box(float x, float y, float z, float w, float h, float d)
        {
            var box = collision.AddComponent<BoxCollider>();
            box.center = new Vector3(x,y,z);
            box.size = new Vector3(w,h,d);
        }
        Box(0,-.1f,3.7f,1.92f,.2f,7.4f);
        Box(2.82f,-.1f,8.36f,7.56f,.2f,1.92f);
        Box(-1.05f,1.3f,4.66f,.18f,2.6f,9.32f);
        // Side jamb, open threshold and floor through to the east window.
        Box(1.035f,1.3f,2.13f,.15f,2.6f,4.26f);
        Box(1.035f,1.3f,6.27f,.15f,2.6f,2.26f);
        Box(1.035f,2.34f,4.7f,.15f,.48f,.88f);
        Box(2.535f,-.1f,4.7f,3.15f,.2f,2.6f);
        Box(2.61f,1.29f,3.32f,3,2.58f,.16f);
        Box(2.61f,1.29f,6.08f,3,2.58f,.16f);
        Box(4.19f,1.29f,4.7f,.16f,2.58f,2.6f);
        Box(4.03f,1.61f,4.7f,.16f,1.55f,1.17f);
        Box(3.06f,.32f,5.54f,1.72f,.64f,.8f);
        Box(3.63f,1.34f,5.11f,.72f,1.57f,.11f);
        Box(2.28f,.48f,3.69f,1.06f,.96f,.57f);
        Box(3.52f,.44f,3.75f,.45f,.88f,.66f);
        Box(3.78f,1.3f,7.31f,5.64f,2.6f,.18f);
        Box(2.82f,1.3f,9.41f,7.56f,2.6f,.18f);
        // The hinged slab now seals the centre of the 88 cm opening.
        Box(-1.82f,1.445f,-.08f,2.76f,2.89f,.16f);
        Box(1.82f,1.445f,-.08f,2.76f,2.89f,.16f);
        Box(0,2.49f,-.08f,.88f,.80f,.16f);
        Box(0,-.10f,-3.10f,6.4f,.20f,6.20f);
        Box(0,1.445f,-6.28f,6.56f,2.89f,.16f);
        Box(-3.28f,1.445f,-3.1f,.16f,2.89f,6.2f);
        Box(3.28f,1.445f,-3.1f,.16f,2.89f,6.2f);
        Box(0,.51f,-3.85f,1.476f,1.02f,.82f);
        Box(.0f,1.394f,-3.93f,1.45f,.775f,.55f);
        Box(-2.835f,.55f,-4.62f,.70f,1.10f,1.41f);
        Box(-2.83f,.57f,-2.13f,.70f,1.14f,1.41f);
        Box(1.94f,.75f,-6.025f,1.75f,1.50f,.35f);
        Box(2.5f,.23f,-1.65f,.55f,.46f,.55f);
        Box(-2.11f,.30f,-4.98f,.45f,.60f,.42f);
        Box(3.045f,1.35f,-3.44f,.31f,2.70f,3.24f);
        var rocker=new GameObject("Rocking chair clearance");
        rocker.transform.SetParent(collision.transform,false);
        rocker.transform.SetPositionAndRotation(new Vector3(1.72f,.60f,-4.52f),Quaternion.Euler(0,35,0));
        rocker.AddComponent<BoxCollider>().size=new Vector3(.70f,1.20f,1.06f);
        // The final wall wraps the original 88 cm door opening.
        Box(6.675f,1.3f,7.14f,.15f,2.6f,1.56f);
        Box(6.675f,1.3f,9.58f,.15f,2.6f,1.56f);
        Box(6.675f,2.34f,8.36f,.15f,.48f,.88f);
        Box(8.625f,-.10f,8.36f,4.05f,.20f,4.04f);
        Box(8.70f,1.29f,6.26f,4,2.58f,.16f);
        Box(8.70f,1.29f,10.46f,4,2.58f,.16f);
        Box(10.73f,1.29f,8.36f,.16f,2.58f,4.04f);
        Box(10.54f,1.585f,8.8f,.22f,1.6f,1.34f);
        Box(8.49f,1.11f,6.56f,2.94f,2.22f,.40f);
        Box(9.167f,.71f,10.025f,1.66f,1.42f,.57f);
        Box(9.76f,.57f,8.72f,.75f,1.14f,1.84f);
        Box(8.74f,.49f,8.55f,.54f,.98f,.55f);
        Box(-.68f,.59f,5.93f,.56f,1.18f,1.22f);
        Box(4.26f,.35f,7.517f,1.32f,.7f,.234f);
        // The casements and sill project up to 22 cm into the walkable bay.
        Box(0,1.585f,9.21f,1.34f,1.6f,.22f);
    }

    static Texture2DArray EnvironmentBasis()
    {
        // All roughness levels are preintegrated. Never generate box-filter mips here.
        var atlas=GetOrCreate("RelaySpecular.asset",() =>
            new Texture2DArray(512,256,21,TextureFormat.RGBA32,true,true));
        atlas.filterMode=FilterMode.Trilinear;
        atlas.wrapModeU=TextureWrapMode.Repeat;
        atlas.wrapModeV=TextureWrapMode.Clamp;
        int probe=0;
        foreach (var name in new[] { "Entry", "Bend", "Gallery" })
        {
            byte[] data=File.ReadAllBytes(Art+"Lighting/"+name+".bytes");
            int offset=0;
            for (int mip=0;mip<10;mip++)
            {
                int length=4*Math.Max(1,512>>mip)*Math.Max(1,256>>mip);
                for (int layer=0;layer<7;layer++)
                {
                    atlas.SetPixelData<byte>(data,mip,probe*7+layer,offset);
                    offset+=length;
                }
            }
            if (offset!=data.Length) throw new InvalidDataException("Specular basis "+name);
            probe++;
        }
        atlas.Apply(false,false);
        EditorUtility.SetDirty(atlas);
        return atlas;
    }

    static void Player(Volume grade)
    {
        var player = new GameObject("Player");
        player.transform.position = new Vector3(0,.04f,1);
        var body = player.AddComponent<CharacterController>();
        body.height = 1.78f;
        body.radius = .28f;
        body.center = new Vector3(0,.89f,0);
        body.skinWidth = .025f;
        body.minMoveDistance = 0;
        body.stepOffset = .18f;
        var cam = new GameObject("Main Camera");
        cam.tag = "MainCamera";
        cam.transform.SetParent(player.transform, false);
        cam.transform.localPosition = new Vector3(0,1.64f,0);
        var camera = cam.AddComponent<Camera>();
        camera.fieldOfView = 59;
        camera.nearClipPlane = .05f;
        camera.farClipPlane = 35;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        camera.useOcclusionCulling = true;
        camera.allowHDR = true;
        camera.allowMSAA = false;
        var data = camera.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = true;
        data.dithering = true;
        data.antialiasing = AntialiasingMode.TemporalAntiAliasing;
        data.taaSettings.quality = Mobile ? TemporalAAQuality.High : TemporalAAQuality.VeryHigh;
        data.taaSettings.baseBlendFactor = .84f;
        data.taaSettings.jitterScale = .87f;
        data.taaSettings.contrastAdaptiveSharpening = .15f;
        var optics = cam.AddComponent<RelayOptics>();
        optics.floor = 1 << FloorLayer;
        optics.boards = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)
            .Where(r => r.gameObject.layer == FloorLayer).Cast<Renderer>().ToArray();
        optics.grade = grade;
        var circuit = cam.AddComponent<RelayCircuit>();
        circuit.transport = Load<TextAsset>(Art+"Lighting/Irradiance.json");
        circuit.reflections = EnvironmentBasis();
        circuit.Bind();
        optics.circuit=circuit;
        if (optics.boards.Length != 5) throw new InvalidDataException("Incorrect floor layer");
        var group = new GameObject("Spatial irradiance").AddComponent<LightProbeGroup>();
        var nursery=JsonUtility.FromJson<RelayCircuit.Field>(Load<TextAsset>(Art+"Lighting/NurseryProbes.json").text);
        if(nursery.samples.Length<30)throw new InvalidDataException("Incomplete nursery probes");
        circuit.nurserySamples=nursery.samples;
        group.probePositions = circuit.Data.samples.Concat(nursery.samples).Select(p => p.position).ToArray();
        Debug.Log($"Relay field {circuit.Data.samples.Length} probes, valid fraction {circuit.Data.samples.Min(p=>p.validity):F4}, {circuit.reflections.depth} GGX layers");
        cam.AddComponent<AudioListener>();
        player.AddComponent<CorridorWalk>().view = cam.transform;
    }

    [MenuItem("Some Signal/Generate corridor")]
    public static void Generate()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!AssetDatabase.IsValidFolder(Root)) AssetDatabase.CreateFolder("Assets","Generated");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        PlayerSettings.productName = PlayerSettings.companyName = "Some Signal";
        ConfigurePipeline();
        var spec = JsonUtility.FromJson<Interior>(Load<TextAsset>(Art + "Interior.json").text);
        Assemble(spec, Finishes(spec));
        Probe("Entry",new Vector3(0,1.38f,3.16f),new Vector3(0,1.29f,2.65f),new Vector3(2,2.65f,5.4f));
        Probe("Bend",new Vector3(0,1.38f,7.92f),new Vector3(0,1.29f,7.25f),new Vector3(2.05f,2.65f,4.25f));
        Probe("Gallery",new Vector3(4.21f,1.38f,8.36f),new Vector3(3.81f,1.29f,8.36f),new Vector3(5.7f,2.65f,2));
        Collision();
        Player(Grade());
        Study();
        if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new IOException(ScenePath);
        StaticOcclusionCulling.smallestOccluder = .62f;
        StaticOcclusionCulling.smallestHole = .14f;
        if (!StaticOcclusionCulling.Compute()) throw new InvalidOperationException("Occlusion bake failed");
        EditorSceneManager.SaveScene(scene, ScenePath);
        MainMenuBuilder.Generate(scene);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(MainMenuBuilder.ScenePath,true), new EditorBuildSettingsScene(ScenePath,true) };
        AssetDatabase.SaveAssets();
    }
}
