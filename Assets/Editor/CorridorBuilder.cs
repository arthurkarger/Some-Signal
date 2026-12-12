using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering;
using System.IO;
using System.Collections.Generic;

[InitializeOnLoad]
public static class CorridorBuilder
{
    const string Root="Assets/Generated";
    const string ScenePath=Root+"/Corridor.unity";
    static Material plaster,wood,trim,metal,shade,dark,glass,paper;
    static Transform set;
    static CorridorBuilder() { EditorApplication.delayCall+=FirstImport; }
    static void FirstImport() {
        if(EditorApplication.isPlayingOrWillChangePlaymode || Application.isBatchMode || File.Exists(ScenePath)) return;
        if(!UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty) Generate();
    }
    [MenuItem("Some Signal/Generate corridor")]
    public static void Generate() {
        if(!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Directory.CreateDirectory(Root); AssetDatabase.Refresh();
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        PlayerSettings.productName="Some Signal"; PlayerSettings.companyName="Some Signal";
        PlayerSettings.colorSpace=ColorSpace.Linear;
        QualitySettings.pixelLightCount=3; QualitySettings.shadowDistance=18; QualitySettings.antiAliasing=2;
        RenderSettings.ambientMode=AmbientMode.Flat; RenderSettings.ambientLight=new Color(.22f,.21f,.19f);
        RenderSettings.fog=false;
        plaster=Surface("Plaster",new Color(.64f,.60f,.49f),0,.22f,0);
        wood=Surface("Walnut",new Color(.30f,.19f,.115f),1,.37f,0);
        trim=Surface("PaintedTrim",new Color(.55f,.50f,.42f),0,.32f,0);
        metal=Surface("AgedBrass",new Color(.44f,.33f,.16f),2,.48f,.65f);
        shade=Flat("LampShade",new Color(.95f,.80f,.57f),.28f);
        shade.EnableKeyword("_EMISSION"); shade.SetColor("_EmissionColor",new Color(.65f,.42f,.19f)*1.3f);
        dark=Flat("Dark",new Color(.075f,.065f,.05f),.25f);
        glass=Flat("NightGlass",new Color(.045f,.065f,.075f),.72f);
        paper=Surface("Paper",new Color(.62f,.57f,.43f),2,.12f,0);
        set=new GameObject("Static Corridor").transform;
        // L footprint: x [-1.1,1.1], z [0,7.4]; then x [-1.1,6.6], z [7.4,9.6].
        RoomBox("Floor A",0,-.10f,3.7f,2.2f,.2f,7.4f,wood);
        RoomBox("Floor B",2.75f,-.10f,8.5f,7.7f,.2f,2.2f,wood);
        RoomBox("Ceiling A",0,2.8f,3.7f,2.2f,.18f,7.4f,trim);
        RoomBox("Ceiling B",2.75f,2.8f,8.5f,7.7f,.18f,2.2f,trim);
        Wall(-1.19f,4.8f,.18f,9.6f);
        Wall(1.19f,3.7f,.18f,7.4f);
        Wall(3.85f,7.31f,5.5f,.18f);
        Wall(2.75f,9.69f,7.7f,.18f);
        Wall(0,-.09f,2.2f,.18f);
        Wall(6.69f,8.5f,.18f,2.2f);
        // Closed doors, on solid walls; no interactive doors in this version.
        Door(0,0,.035f,0); Door(1.06f,0,4.7f,-90); Door(6.57f,0,8.5f,-90);
        Frame(-1.065f,1.55f,2.7f,90); Frame(1.065f,1.58f,1.7f,-90);
        Frame(3.3f,1.58f,9.56f,180); Frame(4.8f,1.52f,9.56f,180);
        Cabinet(-.79f,0,5.85f,90);
        RoomBox("Radio body",-.81f,.91f,5.83f,.32f,.20f,.48f,dark,false);
        RoomBox("Radio face",-.64f,.91f,5.83f,.035f,.16f,.41f,metal,false);
        RoomBox("Radio dial",-.616f,.93f,5.76f,.01f,.035f,.22f,paper,false);
        // Dark window with mullions at the bend.
        RoomBox("Window frame",-.02f,1.65f,9.55f,.85f,1.38f,.09f,trim,false);
        RoomBox("Window glass",-.02f,1.65f,9.48f,.70f,1.23f,.025f,glass,false);
        RoomBox("Mullion",-.02f,1.65f,9.45f,.035f,1.23f,.035f,trim,false);
        for(int j=0;j<2;j++) RoomBox("Crossbar",-.02f,1.43f+j*.43f,9.45f,.7f,.035f,.035f,trim,false);
        Lamp(-.95f,2.03f,2.15f,90,true);
        Lamp(3.75f,2.03f,9.44f,180,false);
        Lamp(-.95f,2.03f,7.2f,90,false);
        var player=new GameObject("Player"); player.transform.position=new Vector3(0,.04f,1.0f);
        var cc=player.AddComponent<CharacterController>(); cc.height=1.76f;cc.radius=.28f;cc.center=new Vector3(0,.88f,0);cc.stepOffset=.18f;
        var cam=new GameObject("Main Camera"); cam.tag="MainCamera";cam.transform.SetParent(player.transform,false);cam.transform.localPosition=new Vector3(0,1.64f,0);
        var camera=cam.AddComponent<Camera>();camera.fieldOfView=68;camera.nearClipPlane=.05f;camera.farClipPlane=35;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;
        cam.AddComponent<AudioListener>();player.AddComponent<CorridorWalk>().view=cam.transform;
        EditorSceneManager.SaveScene(scene,ScenePath);
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)};
        AssetDatabase.SaveAssets();
    }
    static void Wall(float x,float z,float w,float d) {
        RoomBox("Wall",x,1.35f,z,w,2.7f,d,plaster);
        bool horizontal=w>d; float t=.06f;
        float sign=horizontal?(z<0||Mathf.Abs(z-7.31f)<.01f?1:-1):(x<0?1:-1);
        float bx=x+(horizontal?0:sign*(w/2+t/2)), bz=z+(horizontal?sign*(d/2+t/2):0);
        RoomBox("Skirting",bx,.09f,bz,horizontal?w:t,.18f,horizontal?t:d,trim,false);
        RoomBox("Crown",bx,2.60f,bz,horizontal?w:t,.13f,horizontal?t:d,trim,false);
    }
    static GameObject RoomBox(string name,float x,float y,float z,float w,float h,float d,Material m,bool collision=true){
        var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=name;g.transform.SetParent(set);g.transform.position=new Vector3(x,y,z);g.transform.localScale=new Vector3(w,h,d);g.GetComponent<Renderer>().sharedMaterial=m;
        if(!collision) Object.DestroyImmediate(g.GetComponent<Collider>());
        GameObjectUtility.SetStaticEditorFlags(g,StaticEditorFlags.BatchingStatic|StaticEditorFlags.ContributeGI|StaticEditorFlags.OccluderStatic|StaticEditorFlags.OccludeeStatic);return g;
    }
    static Transform Pivot(string name,float x,float y,float z,float yaw) {
        var g=new GameObject(name);g.transform.SetParent(set);g.transform.position=new Vector3(x,y,z);g.transform.rotation=Quaternion.Euler(0,yaw,0);return g.transform;
    }
    static void Piece(Transform parent,string name,Vector3 p,Vector3 s,Material m,bool collision=false){
        var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=name;g.transform.SetParent(parent,false);g.transform.localPosition=p;g.transform.localScale=s;g.GetComponent<Renderer>().sharedMaterial=m;
        if(!collision) Object.DestroyImmediate(g.GetComponent<Collider>());
        GameObjectUtility.SetStaticEditorFlags(g,StaticEditorFlags.BatchingStatic|StaticEditorFlags.ContributeGI);
    }
    static bool Model(Transform p,string name) {
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Models/"+name+".fbx");
        if(!prefab)return false;
        var g=(GameObject)PrefabUtility.InstantiatePrefab(prefab);g.transform.SetParent(p,false);
        foreach(var r in g.GetComponentsInChildren<MeshRenderer>()) {
            string n=r.gameObject.name.ToLowerInvariant();
            Material m=n.Contains("brass")?metal:n.Contains("shade")?shade:n.Contains("paper")?paper:n.Contains("dark")?dark:wood;
            var a=r.sharedMaterials;for(int i=0;i<a.Length;i++)a[i]=m;r.sharedMaterials=a;
            GameObjectUtility.SetStaticEditorFlags(r.gameObject,StaticEditorFlags.BatchingStatic|StaticEditorFlags.ContributeGI);
        }
        return true;
    }
    static void Door(float x,float y,float z,float a){
        var p=Pivot("Closed door",x,y,z,a);
        if(Model(p,"Door"))return;
        Piece(p,"Door",new Vector3(0,1.05f,.035f),new Vector3(.89f,2.10f,.07f),wood);
        for(int i=0;i<2;i++)Piece(p,"Panel",new Vector3(0,.55f+i*.96f,.082f),new Vector3(.65f,.79f,.035f),wood);
        for(int i=-1;i<=1;i+=2)Piece(p,"Jamb",new Vector3(i*.49f,1.1f,.05f),new Vector3(.09f,2.2f,.10f),trim);
        Piece(p,"Header",new Vector3(0,2.18f,.05f),new Vector3(1.06f,.09f,.10f),trim);
        Piece(p,"Handle",new Vector3(.32f,1.05f,.13f),new Vector3(.13f,.045f,.08f),metal);
    }
    static void Frame(float x,float y,float z,float a){
        var p=Pivot("Framed print",x,y,z,a);if(Model(p,"Frame"))return;
        Piece(p,"Wood frame",new Vector3(0,0,.02f),new Vector3(.48f,.60f,.045f),wood);
        Piece(p,"Print",new Vector3(0,0,.05f),new Vector3(.39f,.51f,.01f),paper);
        Piece(p,"Ink",new Vector3(0,-.05f,.058f),new Vector3(.21f,.19f,.005f),dark);
    }
    static void Cabinet(float x,float y,float z,float a){
        var p=Pivot("Console",x,y,z,a);
        if(!Model(p,"Cabinet")){
            Piece(p,"Case",new Vector3(0,.55f,0),new Vector3(.79f,.60f,.36f),wood);
            Piece(p,"Top",new Vector3(0,.86f,0),new Vector3(.86f,.065f,.40f),wood);
            for(int i=-1;i<=1;i+=2)for(int j=-1;j<=1;j+=2)Piece(p,"Leg",new Vector3(i*.32f,.15f,j*.13f),new Vector3(.06f,.30f,.06f),wood);
            Piece(p,"Pull",new Vector3(0,.68f,.21f),new Vector3(.14f,.045f,.06f),metal);
        }
        var b=p.gameObject.AddComponent<BoxCollider>();b.center=new Vector3(0,.45f,0);b.size=new Vector3(.86f,.9f,.40f);
    }
    static void Lamp(float x,float y,float z,float a,bool shadows){
        var p=Pivot("Wall light",x,y,z,a);
        if(!Model(p,"Sconce")){
            Piece(p,"Mount",new Vector3(0,0,.01f),new Vector3(.20f,.30f,.04f),metal);
            Piece(p,"Shade",new Vector3(0,.08f,.14f),new Vector3(.23f,.23f,.23f),shade);
        }
        var g=new GameObject("Warm light");g.transform.SetParent(p,false);g.transform.localPosition=new Vector3(0,.05f,.33f);
        var l=g.AddComponent<Light>();l.type=LightType.Point;l.color=new Color(1,.78f,.51f);l.intensity=2.5f;l.range=5.5f;l.shadows=shadows?LightShadows.Soft:LightShadows.None;l.shadowStrength=.78f;
    }
    static Material Flat(string name,Color c,float gloss){
        string path=Root+"/"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        var shader=Shader.Find("Standard");if(m==null){m=new Material(shader);AssetDatabase.CreateAsset(m,path);}
        m.color=c;m.SetFloat("_Glossiness",gloss);m.enableInstancing=true;EditorUtility.SetDirty(m);return m;
    }
    static Material Surface(string name,Color c,int mode,float gloss,float metallic){
        var m=Flat(name,Color.white,gloss);m.SetFloat("_Metallic",metallic);
        string colorPath=Root+"/"+name+"_Color.png", normalPath=Root+"/"+name+"_Normal.png";
        if(!File.Exists(colorPath)||!File.Exists(normalPath)){
            const int n=1024;var tex=new Texture2D(n,n,TextureFormat.RGB24,false);
            var heights=new float[n*n];var colors=new Color32[n*n];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++){
                float u=x/(float)n,v=y/(float)n;
                float broad=Mathf.PerlinNoise(u*5+13,v*5+41),mid=Mathf.PerlinNoise(u*32+7,v*32+3),fine=Mathf.PerlinNoise(u*180+22,v*180+4);
                float h=.50f*broad+.30f*mid+.20f*fine;
                if(mode==1){
                    int board=Mathf.FloorToInt(u*8);float local=u*8-board;
                    float grain=Mathf.PerlinNoise(u*155+board*2,v*7+9);
                    float line=Mathf.SmoothStep(0,1,Mathf.Clamp01(Mathf.Min(local,1-local)*80));
                    float seam=Mathf.Min(Mathf.Repeat(v*2+board*.37f,1),1-Mathf.Repeat(v*2+board*.37f,1));
                    h=(.43f+.43f*grain+.14f*mid)*Mathf.Lerp(.32f,1,line)*Mathf.Lerp(.45f,1,Mathf.Clamp01(seam*100));
                }
                heights[y*n+x]=h;
                float tone=Mathf.Clamp(.65f+.65f*h,.28f,1.12f);
                colors[y*n+x]=(Color32)new Color(c.r*tone,c.g*tone,c.b*tone,1);
            }
            tex.SetPixels32(colors);tex.Apply();File.WriteAllBytes(colorPath,tex.EncodeToPNG());
            for(int y=0;y<n;y++)for(int x=0;x<n;x++){
                float dx=heights[y*n+(x+1)%n]-heights[y*n+(x+n-1)%n];
                float dy=heights[((y+1)%n)*n+x]-heights[((y+n-1)%n)*n+x];
                Vector3 normal=new Vector3(-dx*2,-dy*2,1).normalized;
                colors[y*n+x]=(Color32)new Color(normal.x*.5f+.5f,normal.y*.5f+.5f,normal.z*.5f+.5f,1);
            }
            tex.SetPixels32(colors);tex.Apply();File.WriteAllBytes(normalPath,tex.EncodeToPNG());Object.DestroyImmediate(tex);
        }
        AssetDatabase.ImportAsset(colorPath,ImportAssetOptions.ForceSynchronousImport);
        AssetDatabase.ImportAsset(normalPath,ImportAssetOptions.ForceSynchronousImport);
        Configure(colorPath,false);Configure(normalPath,true);
        m.mainTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(colorPath);m.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath));m.EnableKeyword("_NORMALMAP");m.SetFloat("_BumpScale",.65f);EditorUtility.SetDirty(m);return m;
    }
    static void Configure(string path,bool normal){
        var imp=(TextureImporter)AssetImporter.GetAtPath(path);imp.textureType=normal?TextureImporterType.NormalMap:TextureImporterType.Default;imp.sRGBTexture=!normal;imp.mipmapEnabled=true;imp.maxTextureSize=1024;imp.wrapMode=TextureWrapMode.Repeat;imp.textureCompression=TextureImporterCompression.Compressed;imp.anisoLevel=4;imp.SaveAndReimport();
    }
}
