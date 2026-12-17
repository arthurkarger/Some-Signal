using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

public static partial class CorridorBuilder
{
    const string SteamArt="Assets/Art/Steam/";
    static void BuildSteam(CorridorWalk player,MeshRenderer[] bathroom)
    {
        var puzzle=player.puzzle;
        var steam=puzzle.steam=new GameObject("The Whisper in the Steam").AddComponent<BathroomPuzzleController>();
        steam.house=puzzle;
        var gate=puzzle.gameObject.AddComponent<ListenerActivationGate>();
        gate.house=puzzle;
        gate.settings=Load<ListenerSettings>("Assets/Listener.asset");
        // Use the original spindle until the player commits to opening the door.
        var story=puzzle.entry=new GameObject("The Cry Behind the Door").AddComponent<BehindDoorDirector>();
        story.house=puzzle;
        story.listener=gate;
        story.settings=Load<BehindDoorSettings>("Assets/BehindDoor.asset");
        if(!story.settings.Valid)throw new System.IO.InvalidDataException("Invalid BehindDoor.asset");
        story.handle=SteamTarget(story.transform,"Door_In spindle",new Vector3(-.389f,1.047f,.108f),
            new Vector3(.096f,.103f,.087f));
        steam.view=player.view.GetComponent<Camera>();
        steam.view.cullingMask &= ~(1<<24);
        var probe=Load<Cubemap>(Art+"Lighting/Bath.exr");
        var mist=Load<Texture2D>(SteamArt+"Mist_Surface.png");
        var shader=Load<Shader>("Assets/Shaders/BathroomMirrorCondensation.shader");
        if(ShaderUtil.ShaderHasError(shader)) throw new System.IO.InvalidDataException(shader.name);
        var silver=GetOrCreate("SilverSteam.mat",()=>new Material(shader));
        silver.shader=shader;
        silver.SetTexture("_Mist",mist);
        silver.SetTexture("_Writing",Load<Texture2D>(SteamArt+"Writing_Surface.png"));
        silver.SetTexture("_Probe",probe);
        steam.glass=bathroom.Single(m=>m.name=="Bath_Vanity_Silver");
        GameObjectUtility.SetStaticEditorFlags(steam.glass.gameObject,0);
        steam.glass.gameObject.layer=25;
        steam.glass.sharedMaterial=silver;
        var sprayShader=Load<Shader>("Assets/Shaders/Shower.shader");
        if(ShaderUtil.ShaderHasError(sprayShader)) throw new System.IO.InvalidDataException(sprayShader.name);
        steam.spray=GetOrCreate("BathWater.mat",()=>new Material(sprayShader));
        steam.spray.shader=sprayShader;
        steam.spray.SetTexture("_Noise",mist);
        steam.spray.SetTexture("_Probe",probe);
        steam.ceramic=bathroom.Single(m=>m.name=="Bath_North_Celadon");
        GameObjectUtility.SetStaticEditorFlags(steam.ceramic.gameObject,0);
        var ceramic=GetOrCreate("CrackedGlaze.mat",()=>new Material(steam.ceramic.sharedMaterial));
        ceramic.CopyPropertiesFromMaterial(Load<Material>(Root+"/Bath_Celadon.mat"));
        ceramic.SetFloat("_Tiles",1);
        ceramic.SetTexture("_Faults",Load<Texture2D>(SteamArt+"Cracks_Surface.png"));
        steam.ceramic.sharedMaterial=ceramic;

        steam.tiles=new BoxCollider[4];
        for(int i=0;i<4;i++)
        {
            Vector3 center=new Vector3(1.485f+.5f*(i%2)+.125f*(i/2),1.084f-.12f*(i/2),5.985f);
            steam.tiles[i]=SteamTarget(steam.transform,"Glaze "+(i+1),center,new Vector3(.243f,.114f,.014f));
        }
        var spindle=new Vector3(2.246f,1.135f,5.54f);
        steam.tap=SteamTarget(steam.transform,"Hot water",spindle+Vector3.back*.068f,new Vector3(.172f,.172f,.095f));
        steam.valve=SteamValve(steam.transform);
        steam.valve.position=spindle;
        steam.avatar=BuildProtagonist(steam.transform);
        steam.avatar.gameObject.SetActive(false);
    }

    static BoxCollider SteamTarget(Transform parent,string name,Vector3 position,Vector3 size)
    {
        var b=new GameObject(name).AddComponent<BoxCollider>();
        b.transform.SetParent(parent,false);
        b.transform.position=position;
        b.size=size;
        b.isTrigger=true;
        return b;
    }

    static Transform SteamValve(Transform parent)
    {
        const string id="Valve";
        var pivot=new GameObject(id).transform;
        pivot.SetParent(parent,false);
        var model=Object.Instantiate(Load<GameObject>(Art+"Models/Steam/"+id+".fbx"),pivot,false);
        var parts=model.GetComponentsInChildren<MeshRenderer>();
        var front=parts.First(r=>r.name.StartsWith("Enamel"));
        if(front.bounds.center.z>0) model.transform.Rotate(0,180,0,Space.World);
        foreach(var r in parts)
        {
            var source=Load<Material>(Root+"/Bath_"+(r.name=="Cross"?"Brass":"Ivory")+".mat");
            var mat=GetOrCreate("Steam_"+r.name+".mat",()=>new Material(source));
            mat.CopyPropertiesFromMaterial(source);
            mat.SetFloat("_ProbeDiffuse",1);
            r.sharedMaterial=mat;
            r.shadowCastingMode=ShadowCastingMode.Off;
            r.lightProbeUsage=LightProbeUsage.Off;
        }
        return pivot;
    }

    static Transform BuildProtagonist(Transform parent)
    {
        const string maps=Art+"Protagonist/";
        var root=new GameObject("Reflection").transform;
        root.SetParent(parent,false);
        var head=new GameObject("Gaze").transform;
        head.SetParent(root,false);
        head.localPosition=new Vector3(0,1.617f,.060f);
        var model=Object.Instantiate(Load<GameObject>(Art+"Models/Steam/Reflection.fbx"),root,false);
        var parts=model.GetComponentsInChildren<MeshRenderer>();
        var eyes=parts.Single(r=>r.name=="Eye");
        if(eyes.bounds.center.z<0)model.transform.Rotate(0,180,0,Space.World);
        if(parts.Length!=8 || Mathf.Abs(eyes.bounds.center.y-1.675f)>.015f)
            throw new System.IO.InvalidDataException("Check protagonist mesh scale and eye line");
        var source=Load<Material>(Root+"/Bath_Ivory.mat");
        foreach(var r in parts)
        {
            string key=r.name;
            if(key=="Face" || key=="Hair" || key=="Eye")r.transform.SetParent(head,true);
            string finish=key=="Hands" || key=="Face"?"Skin":key=="Coat"?"Canvas":key=="Boots"?"Boot":key;
            var mat=GetOrCreate("Player_"+finish+".mat",()=>new Material(source));
            mat.CopyPropertiesFromMaterial(source);
            bool cutout=key=="Hair",packed=finish=="Skin" || finish=="Canvas";
            bool solid=key=="Brass" || key=="Binding";
            mat.SetTexture("_BaseMap",solid?null:Load<Texture2D>(maps+(cutout?"Groom.png":finish+"_Base.jpg")));
            mat.SetTexture("_Surface",packed?Load<Texture2D>(maps+finish+"_Surface.png"):null);
            mat.SetFloat("_Strength",packed?1:0);
            mat.SetFloat("_ProbeDiffuse",1);
            mat.SetFloat("_Metal",key=="Brass"?.78f:0);
            mat.SetFloat("_Rough",packed?1:key=="Eye"?.21f:cutout?.67f:key=="Brass"?.39f:key=="Boots"?.51f:.76f);
            mat.SetColor("_Tint",key=="Brass"?new Color(.285f,.159f,.064f):
                key=="Binding"?new Color(.03f,.023f,.016f):Color.white);
            mat.SetFloat("_Cull",(float)(cutout?CullMode.Off:CullMode.Back));
            if(cutout)mat.EnableKeyword("_GROOM_CLIP");
            else mat.DisableKeyword("_GROOM_CLIP");
            mat.SetFloat("_Glow",0);
            r.gameObject.layer=24;
            r.sharedMaterial=mat;
            r.shadowCastingMode=ShadowCastingMode.Off;
            r.lightProbeUsage=LightProbeUsage.Off;
            r.receiveShadows=false;
        }
        return root;
    }
}
