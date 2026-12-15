using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

public static partial class CorridorBuilder
{
    const string FM="Assets/FM/";

#pragma warning disable 0649
    [Serializable] sealed class Channel
    {
        public string id, clip, kind, condition;
        public float tolerance, halfWidth, gain;
    }
    [Serializable] sealed class Schedule { public Channel[] stations; }
#pragma warning restore 0649

    static void ProgramRadio(AnalogRadio radio,StudyDoor door)
    {
        var schedule=JsonUtility.FromJson<Schedule>(Load<TextAsset>(FM+"Stations.json").text);
        var band=GetOrCreate("CampaignBand.asset",ScriptableObject.CreateInstance<FmBand>);
        band.stations=schedule.stations.Select(c=>
        {
            if (!Enum.TryParse<FmBand.Kind>(c.kind,out var kind) || !Enum.IsDefined(typeof(FmBand.Kind),kind) ||
                !(c.gain>0 && c.gain<=1))
                throw new InvalidDataException("Invalid FM programme "+c.id);
            var program=(c.id==RadioCampaign.PictureStation || c.id==RadioCampaign.BallerinaStation)
                ? Resources.Load<AudioClip>("Audio/"+c.clip)
                : Load<AudioClip>(FM+c.clip+".ogg");
            // Never silently remove a channel from the saved catalog if its asset fails to import.
            if (c.id==RadioCampaign.BallerinaStation && (!program || program.samples<=0))
                throw new InvalidDataException("Missing or invalid Resources/Audio/"+c.clip);
            return new FmBand.Station {id=c.id,kind=kind,condition=c.condition,
                tolerance=c.tolerance,halfWidth=c.halfWidth,gain=c.gain,program=program};
        }).ToArray();

        RadioCampaign.Validate(band.stations);
        var speaker=new GameObject("RX-47 loudspeaker");
        speaker.transform.SetParent(radio.transform,false);
        speaker.transform.localPosition=new Vector3(.116f,.01f,0);
        var audio=radio.sound=speaker.AddComponent<ReceiverSound>();
        audio.radio=radio;
        audio.band=band;
        audio.door=door;
        var mixer=Load<AudioMixer>(FM+"Receiver.mixer");
        audio.bus=mixer.FindMatchingGroups("Master").Single();
        audio.hiss=Load<AudioClip>(FM+"Static.ogg");
        audio.flutter=Load<AudioClip>(FM+"Flutter.ogg");
        var click=audio.switchClick=radio.power.gameObject.AddComponent<AudioSource>();
        click.playOnAwake=false;
        click.clip=Load<AudioClip>(FM+"Detent.ogg");
        click.spatialBlend=1;
        click.dopplerLevel=0;
        click.volume=.36f;
        click.minDistance=.6f;
    }

    static BoxCollider HitBox(Transform parent,string name,Vector3 pos,Vector3 size,int layer)
    {
        var obj=new GameObject(name){layer=layer};
        obj.transform.SetParent(parent,false);
        obj.transform.position=pos;
        var box=obj.AddComponent<BoxCollider>();
        box.isTrigger=true;
        box.size=size;
        return box;
    }

    // The receiver, both auxiliary sets and the cabinet share FBX meshes by
    // finish. Partition by the actual part envelopes in metres, not triangle order.
    static void ExtractControls(AnalogRadio radio,MeshRenderer[] meshes)
    {
        var pivots=new[]{radio.power.transform,radio.volume.transform,radio.tuning.transform};
        var counts=new int[4];
        foreach(var finish in new[]{"Ink","Brass","Flap","Dial"})
        {
            var r=meshes.Single(m=>m.name=="Study_Transmitter_"+finish);
            var mf=r.GetComponent<MeshFilter>();
            var source=mf.sharedMesh;
            var points=source.vertices.Select(v=>r.transform.TransformPoint(v)).ToArray();
            var tri=source.triangles;
            var groups=new[]{new List<int>(),new List<int>(),new List<int>(),new List<int>(),new List<int>()};
            int Part(Vector3 p)
            {
                if (finish=="Dial") return p.x<9.01f?3:4;
                for (int i=0;i<3;i++)
                {
                    if (i==2 && finish=="Flap" || i<2 && finish=="Brass") continue;
                    Vector3 d=p-pivots[i].position;
                    float radius=i==2 ? .085f : .029f;
                    if (p.z<9.819f && p.z>9.767f && d.x*d.x+d.y*d.y<radius*radius) return i;
                }
                return 4;
            }
            for(int i=0;i<tri.Length;i+=3)
            {
                int a=tri[i], b=tri[i+1], c=tri[i+2];
                int n=Part(points[a]);
                if (Part(points[b])!=n || Part(points[c])!=n) n=4;
                groups[n].Add(a); groups[n].Add(b); groups[n].Add(c);
            }

            for (int k=0;k<groups.Length;k++)
            {
                if (groups[k].Count==0) continue;
                if (k<4) counts[k]+=groups[k].Count/3;
                if (k==3) continue; // Only the original face with the fixed painted needle.
                var indices=groups[k].Distinct().ToArray();
                var remap=new Dictionary<int,int>();
                for (int i=0;i<indices.Length;i++) remap.Add(indices[i],i);
                var piece=new Mesh {name="RX47_"+finish+"_"+k};
                Vector3[] vertices=source.vertices, normals=source.normals;
                Vector4[] tangents=source.tangents;
                Vector2[] uv=source.uv, lightmap=source.uv2;
                piece.vertices=indices.Select(i=>vertices[i]).ToArray();
                piece.normals=indices.Select(i=>normals[i]).ToArray();
                piece.tangents=indices.Select(i=>tangents[i]).ToArray();
                piece.uv=indices.Select(i=>uv[i]).ToArray();
                piece.uv2=indices.Select(i=>lightmap[i]).ToArray();
                piece.triangles=groups[k].Select(i=>remap[i]).ToArray();
                AssetDatabase.CreateAsset(piece,Root+"/"+piece.name+".asset");
                if(k==4) { mf.sharedMesh=piece; continue; }
                var part=new GameObject(piece.name);
                part.transform.SetParent(r.transform,false);
                part.transform.SetParent(pivots[k],true);
                part.AddComponent<MeshFilter>().sharedMesh=piece;
                var render=part.AddComponent<MeshRenderer>();
                render.sharedMaterial=r.sharedMaterial;
                render.shadowCastingMode=ShadowCastingMode.Off;
                render.receiveShadows=false;
            }
        }
        if (counts.Take(3).Any(c=>c<80) || counts[3]!=2)
            throw new InvalidDataException("Unexpected RX-47 topology "+string.Join(",",counts));
        Debug.Log("Radio verified moving triangles / dial "+string.Join(",",counts));
    }

    static void Markings(AnalogRadio radio)
    {
        var shader=Load<Shader>("Assets/Shaders/Receiver.shader");
        if (ShaderUtil.ShaderHasError(shader))
            throw new InvalidDataException(string.Join("\n",ShaderUtil.GetShaderMessages(shader).Select(m=>m.message)));
        var mat=GetOrCreate("Receiver.mat",()=>new Material(shader));
        mat.shader=shader;
        mat.SetTexture("_BaseMap",Load<Texture2D>(FM+"RX47.png"));
        mat.SetTexture("_Probe",Load<Cubemap>(Art+"Lighting/Study.exr"));

        MeshRenderer Print(Transform parent,string name,Vector3 local,float w,float h,Rect region)
        {
            var obj=new GameObject(name);
            obj.transform.SetParent(parent,false);
            obj.transform.localPosition=local;
            var mesh=new Mesh{name=name};
            mesh.vertices=new[]{new Vector3(-w,-h,0)*.5f,new Vector3(-w,h,0)*.5f,
                                new Vector3(w,h,0)*.5f,new Vector3(w,-h,0)*.5f};
            float l=region.xMin/2048,r=region.xMax/2048,t=1-region.yMin/512,b=1-region.yMax/512;
            mesh.uv=new[]{new Vector2(l,b),new Vector2(l,t),new Vector2(r,t),new Vector2(r,b)};
            mesh.triangles=new[]{0,1,2,0,2,3};
            mesh.RecalculateNormals();
            AssetDatabase.CreateAsset(mesh,Root+"/RX47_"+name+".asset");
            obj.AddComponent<MeshFilter>().sharedMesh=mesh;
            var render=obj.AddComponent<MeshRenderer>();
            render.sharedMaterial=mat;
            render.shadowCastingMode=ShadowCastingMode.Off;
            render.receiveShadows=false;
            return render;
        }
        radio.glass=Print(radio.transform,"Scale",new Vector3(-.088f,.101f,0),AnalogRadio.FaceWidth,.083f,new Rect(0,0,2048,400));
        var needle=radio.needle=new GameObject("Dial carriage").transform;
        needle.SetParent(radio.glass.transform,false);
        Print(needle,"Pointer",new Vector3(0,.002f,-.002f),.0028f,.069f,new Rect(1290,440,22,24));
        Print(needle,"Guide",new Vector3(0,.034f,-.0025f),.009f,.007f,new Rect(1820,440,22,24));
        Print(radio.transform,"PowerPlate",new Vector3(-.327f,-.146f,-.006f),.063f,.018f,new Rect(0,401,400,110));
        Print(radio.transform,"VolumePlate",new Vector3(-.248f,-.146f,-.006f),.063f,.018f,new Rect(400,401,400,110));
        Print(radio.transform,"TuningPlate",new Vector3(.254f,-.007f,-.002f),.082f,.021f,new Rect(800,401,400,110));
        var ivory=new Rect(1488,442,18,18);
        Print(radio.power.transform,"SwitchMark",new Vector3(0,.011f,-.024f),.003f,.014f,ivory);
        Print(radio.volume.transform,"LevelMark",new Vector3(0,.011f,-.024f),.003f,.014f,ivory);
        Print(radio.tuning.transform,"WheelMark",new Vector3(0,.061f,-.023f),.004f,.018f,ivory);
    }

    static void EquipRadio(CorridorWalk player, MeshRenderer[] meshes)
    {
        var radio=player.receiver=new GameObject("Sinal RX-47").AddComponent<AnalogRadio>();
        var frame=radio.transform;
        frame.position=new Vector3(8.854f,1.05f,9.816f);
        // The cabinet's existing solid collision box starts at Z=9.74.
        // Put just the interaction trigger in front of that box.
        radio.receiver=HitBox(frame,"Receiver face",new Vector3(8.854f,1.068f,9.722f),
                              new Vector3(.796f,.40f,.012f),0);
        var small=new Vector3(.071f,.084f,.048f);
        radio.power=HitBox(frame,"Power",new Vector3(8.527f,.971f,9.796f),small,AnalogRadio.ControlLayer);
        radio.volume=HitBox(frame,"Volume",new Vector3(8.606f,.971f,9.796f),small,AnalogRadio.ControlLayer);
        radio.tuning=HitBox(frame,"Tuning",new Vector3(9.108f,1.147f,9.796f),
                             new Vector3(.165f,.165f,.054f),AnalogRadio.ControlLayer);
        ExtractControls(radio,meshes);
        Markings(radio);
        ProgramRadio(radio,player.study);
        radio.Preview(false,AnalogRadio.StartMHz,AnalogRadio.StartVolume);
    }
}
