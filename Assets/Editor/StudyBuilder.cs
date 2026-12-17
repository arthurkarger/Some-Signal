using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using Object = UnityEngine.Object;

public static partial class CorridorBuilder
{
    // The stationary door used to hide the room behind a full-height black card.
    // After removing it, the 2.115 m casing exposed the lit reverse jamb above
    // the 2.095 m leaf. Extend the existing bevel into a fixed door stop on the
    // corridor side, 1 mm clear of the closed leaf. Preserve both baked UV sets.
    static void FitHeadStop(MeshRenderer trim,string tag,float x,float z)
    {
        var filter=trim.GetComponent<MeshFilter>();
        var mesh=Object.Instantiate(filter.sharedMesh);
        var vertices=mesh.vertices;
        int adjusted=0;
        for (int i=0;i<vertices.Length;i++)
        {
            var p=trim.transform.TransformPoint(vertices[i]);
            // The lower bevel of the head projects past the two vertical casings.
            if (p.y<2.11f || p.y>2.13f || Mathf.Abs(p.z-z)<.54f) continue;
            p.y-=.034f;
            p.x=Mathf.Min(p.x,x-.031f);
            vertices[i]=trim.transform.InverseTransformPoint(p);
            adjusted++;
        }
        if (adjusted==0) throw new InvalidDataException("Missing head casing on "+trim.name);
        mesh.vertices=vertices;
        mesh.RecalculateBounds();
        mesh.name=tag+"HeadStop";
        AssetDatabase.CreateAsset(mesh,Root+"/"+mesh.name+".asset");
        filter.sharedMesh=mesh;
    }

    // The rear casing overhangs the plaster by 5 mm at its upper corners.
    // Recess only its front bevel, retaining the room-side profile and UVs.
    static void RecessReveal(MeshRenderer trim,float wallX)
    {
        var filter=trim.GetComponent<MeshFilter>();
        var mesh=Object.Instantiate(filter.sharedMesh);
        var vertices=mesh.vertices;
        for (int i=0;i<vertices.Length;i++)
        {
            var p=trim.transform.TransformPoint(vertices[i]);
            if (p.x>=wallX+.008f) continue;
            p.x+=.009f;
            vertices[i]=trim.transform.InverseTransformPoint(p);
        }
        mesh.vertices=vertices;
        mesh.RecalculateBounds();
        mesh.name=trim.name+"Recessed";
        AssetDatabase.CreateAsset(mesh,Root+"/"+mesh.name+".asset");
        filter.sharedMesh=mesh;
    }

    // The original FBX combines the moving parts with the jamb by finish.
    // Keep every face's imported tangents and both UV sets, including the
    // original lightmap charts. Discard just the flat black occluder.
    static void SplitLeaf(Transform pivot,string tag,float x,float z,NurseryDoor entry=null)
    {
        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            if (!r.name.StartsWith("Door_"+tag+"_",StringComparison.Ordinal)) continue;
            string finish = r.name.Split('_').Last();
            if (finish=="Trim")
            {
                if(!entry)FitHeadStop(r,tag,x,z);
                continue;
            }
            if (finish=="Stucco") continue;
            var mesh = r.GetComponent<MeshFilter>().sharedMesh;
            var points = mesh.vertices.Select(p=>r.transform.TransformPoint(p)).ToArray();
            var triangles = mesh.triangles;
            var fixedFaces = new List<int>();
            var moving = new List<int>();
            var spindle = new List<int>();
            var seal = new List<int>();
            for (int j=0; j<triangles.Length; j+=3)
            {
                Vector3 a=points[triangles[j]], b=points[triangles[j+1]], c=points[triangles[j+2]];
                Vector3 p=(a+b+c)/3f;
                // Work in the existing side-door convention. At the entry
                // the slab faces +Z and the hinge is on the positive X jamb.
                if(entry)p=new Vector3(-p.z,p.y,p.x);
                if (finish=="Ink" && p.x>x)
                {
                    if(entry)for(int k=0;k<3;k++)seal.Add(triangles[j+k]);
                    continue;
                }
                bool leaf = finish=="Walnut" || finish=="Ink" ||
                    (finish=="Brass" && p.z<z+.34f) ||
                    (finish=="Bronze" && Mathf.Abs(p.z-z)<.42f) ||
                    (finish=="Oak" && p.y>.03f && p.y<2.09f && Mathf.Abs(p.z-z)<.40f);
                bool grip=entry && finish=="Brass" && p.x<-.059f && p.z<-.34f;
                var list=grip?spindle:leaf?moving:fixedFaces;
                for (int k=0;k<3;k++) list.Add(triangles[j+k]);
            }
            void Keep(List<int> indices, string label, bool dynamicPart)
            {
                if (indices.Count==0) return;
                var piece=Object.Instantiate(mesh);
                piece.triangles=indices.ToArray();
                piece.name=tag+label+finish;
                AssetDatabase.CreateAsset(piece,Root+"/"+piece.name+".asset");
                var obj=new GameObject(piece.name);
                obj.transform.SetParent(r.transform.parent,false);
                obj.transform.localPosition=r.transform.localPosition;
                obj.transform.localRotation=r.transform.localRotation;
                obj.transform.localScale=r.transform.localScale;
                obj.AddComponent<MeshFilter>().sharedMesh=piece;
                var renderer=obj.AddComponent<MeshRenderer>();
                renderer.sharedMaterial=r.sharedMaterial;
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                if (indices==seal)entry.seal=obj;
                else if (dynamicPart)
                {
                    obj.transform.SetParent(indices==spindle?entry.spindle:pivot,true);
                    if(entry)
                    {
                        var film=GetOrCreate("EntryFront_"+finish+".mat",()=>new Material(r.sharedMaterial));
                        film.CopyPropertiesFromMaterial(r.sharedMaterial);
                        film.SetFloat("_MovingEntry",1);
                        renderer.sharedMaterial=film;
                    }
                }
                else GameObjectUtility.SetStaticEditorFlags(obj,StaticEditorFlags.BatchingStatic|StaticEditorFlags.OccludeeStatic);
            }
            Keep(fixedFaces,"Jamb",false);
            Keep(moving,"Leaf",true);
            Keep(spindle,"Knob",true);
            Keep(seal,"Closed",false);
            Object.DestroyImmediate(r.gameObject);
        }
    }

    static void Study()
    {
        var player=Object.FindFirstObjectByType<CorridorWalk>();
        var door=player.study=BuildDoor(player,"End",6.6f,8.36f);
        var meshes=BuildRoom("Study",door,new Vector3(8.31f,1.49f,8.36f),
            new Vector3(8.70f,1.29f,8.36f),new Vector3(3.9f,2.58f,4.04f));
        EquipRadio(player,meshes);
        var bath=BuildDoor(player,"Side",.96f,4.7f);
        bath.locked=true;
        var bathroomMeshes=BuildRoom("Bath",bath,new Vector3(2.55f,1.47f,4.67f),
            new Vector3(2.61f,1.29f,4.7f),new Vector3(3,2.58f,2.6f));
        Pictures(player,bath);
        BuildSteam(player,bathroomMeshes);
        BuildNursery(player);
        door.room=Source("Transformer",null,new Vector3(8.87f,1.13f,9.82f));
        door.room.loop=true;
        door.room.clip=Sound("StudyRoom");
        door.room.playOnAwake=true;
        door.room.volume=.008f;
        door.filter=door.room.gameObject.AddComponent<AudioLowPassFilter>();
        door.reverb=new GameObject("Furnished room").AddComponent<AudioReverbZone>();
        door.reverb.transform.position=new Vector3(8.7f,1.5f,8.36f);
        door.reverb.reverbPreset=AudioReverbPreset.Room;
        door.reverb.minDistance=1.8f;
        door.reverb.maxDistance=2.6f;
    }

    static StudyDoor BuildDoor(CorridorWalk player,string tag,float x,float z)
    {
        var door = new GameObject(tag+" hinge").AddComponent<StudyDoor>();
        var pivot=door.transform;
        pivot.position=new Vector3(x+.008f,0,z+.443f);
        SplitLeaf(pivot,tag,x,z);
        door.slab=door.gameObject.AddComponent<BoxCollider>();
        door.slab.center=new Vector3(-.002f,1.055f,-.443f);
        door.slab.size=new Vector3(.084f,2.088f,.882f);
        var knob=door.knob=door.gameObject.AddComponent<BoxCollider>();
        knob.center=new Vector3(-.008f,1.045f,-.832f);
        knob.size=new Vector3(.283f,.076f,.075f);
        var portal=new GameObject(tag+" threshold");
        portal.transform.position=new Vector3(x+.083f,1.05f,z);
        portal.transform.localScale=new Vector3(.08f,2.11f,.89f);
        door.portal=portal.AddComponent<OcclusionPortal>();
        door.portal.open=false;
        door.player=player.GetComponent<CharacterController>();
        door.latch=Source("Mortise lock",pivot,new Vector3(0,1.04f,-.832f));
        door.release=Sound("Latch");
        door.catchSound=Sound("Catch");
        door.hinge=Source("Pin",pivot,Vector3.up);
        door.hinge.clip=Sound("Pivot");
        door.hinge.volume=.22f;
        return door;
    }

    static AudioClip Sound(string name)=>Load<AudioClip>("Assets/Resources/Audio/"+name+".ogg");

    static AudioSource Source(string name,Transform parent,Vector3 pos)
    {
        var emitter=new GameObject(name).AddComponent<AudioSource>();
        emitter.transform.SetParent(parent,false);
        emitter.transform.localPosition=pos;
        emitter.playOnAwake=false;
        emitter.spatialBlend=1;
        emitter.dopplerLevel=0;
        emitter.minDistance=.9f;
        emitter.maxDistance=9;
        return emitter;
    }

    static MeshRenderer[] BuildRoom(string id,StudyDoor door,Vector3 capture,Vector3 center,Vector3 size,NurseryDoor nursery=null)
    {
        var bounds=new Bounds(center,size+Vector3.one*.6f);
        var data=JsonUtility.FromJson<Interior>(Load<TextAsset>(Art+id+".json").text);
        var shader=Load<Shader>("Assets/Shaders/Study.shader");
        if(ShaderUtil.ShaderHasError(shader))
            throw new InvalidDataException(string.Join("\n",ShaderUtil.GetShaderMessages(shader).Select(m=>m.message)));
        var finishes=new Dictionary<string,Material>();
        Probe(id,capture,center,size);
        foreach(var f in data.materials)
        {
            var mat=GetOrCreate(id+"_"+f.name+".mat",()=>new Material(shader));
            mat.shader=shader;
            mat.enableInstancing=true;
            mat.SetVector("_RoomMin",center-size*.5f);
            mat.SetVector("_RoomMax",center+size*.5f);
            mat.SetVector("_Capture",capture);
            var stem=Art+"Surfaces/"+f.baseMap;
            mat.SetTexture("_BaseMap",Load<Texture2D>(stem+"_Base.jpg"));
            mat.SetTexture("_Surface",f.strength>0?Load<Texture2D>(stem+"_Surface.png"):null);
            mat.SetTexture("_LightField",Load<Texture2D>(Art+"Lighting/"+id+".png"));
            mat.SetTexture("_Probe",Load<Cubemap>(Art+"Lighting/"+id+".exr"));
            mat.SetTexture("_SplitSum",Load<Texture2D>(Art+"Lighting/SplitSum.png"));
            if(!ColorUtility.TryParseHtmlString("#"+f.color,out var color)) throw new InvalidDataException(f.name);
            mat.SetColor("_Tint",color);
            mat.SetFloat("_Strength",f.strength);
            mat.SetFloat("_Metal",f.metal);
            mat.SetFloat("_Rough",f.rough);
            mat.SetFloat("_Glow",f.emission);
            mat.SetFloat("_Bath",id=="Bath"?1:0);
            mat.SetFloat("_Glass",f.name=="Night"?1:0);
            mat.SetFloat("_Cull",(float)(f.name=="Linen"?CullMode.Off:CullMode.Back));
            finishes.Add(f.name,mat);
        }
        string folder=id=="Study" ? "" : id+"/";
        var root=Object.Instantiate(Load<GameObject>(Art+"Models/"+folder+id+".fbx"));
        root.name=id;
        var meshes=root.GetComponentsInChildren<MeshRenderer>();
        bool rotate=nursery?meshes.Single(r=>r.name=="Nursery_Cot_Maple").bounds.center.z>0:meshes[0].bounds.center.x<0;
        if(rotate) root.transform.Rotate(0,180,0,Space.World);
        if(nursery)nursery.room=root;
        int count=0;
        foreach(var r in meshes)
        {
            if (r.name==id+"_Reveal_Trim") RecessReveal(r,door.transform.position.x-.008f);
            var mesh=r.GetComponent<MeshFilter>().sharedMesh;
            if(!mesh.HasVertexAttribute(VertexAttribute.TexCoord1) || !mesh.HasVertexAttribute(VertexAttribute.Tangent)
               || mesh.subMeshCount!=1 || !bounds.Contains(r.bounds.center))
                throw new InvalidDataException(id+" placement or UVs "+r.name+" "+r.bounds);
            count+=(int)mesh.GetIndexCount(0)/3;
            r.sharedMaterial=finishes[r.name.Split('_').Last()];
            r.shadowCastingMode=ShadowCastingMode.Off;
            r.receiveShadows=false;
            r.lightProbeUsage=LightProbeUsage.Off;
            if (r.name.StartsWith(id+"_Leaf_"))
            {
                r.transform.SetParent(nursery?nursery.leaf:door.transform,true);
                if(nursery)SetProbeMaterial(r,nursery,"Back",new Vector3(.22f,1.1f,-.62f));
                continue;
            }
            if(nursery && r.name.StartsWith("Nursery_Spindle",StringComparison.Ordinal))continue;
            var flags=StaticEditorFlags.BatchingStatic|StaticEditorFlags.OccludeeStatic;
            if(nursery && r.name.StartsWith("Nursery_Shell_",StringComparison.Ordinal))
                flags|=StaticEditorFlags.OccluderStatic;
            if (r.name.EndsWith("_Lime")||r.name.EndsWith("_Damask")) flags|=StaticEditorFlags.OccluderStatic;
            GameObjectUtility.SetStaticEditorFlags(r.gameObject,flags);
            if (r.name.StartsWith("Study_Pens_") || r.name=="Study_Chair_Brass" ||
                (nursery && (r.name.EndsWith("_Beads") || r.name=="Nursery_Cot_Brass" || r.name=="Nursery_Rug_Hem")))
            {
                var lod=r.gameObject.AddComponent<LODGroup>();
                lod.SetLODs(new[]{new LOD(.024f,new Renderer[]{r})});
                lod.RecalculateBounds();
            }
        }
        Debug.Log($"{id} verified {meshes.Length} meshes, {count} triangles, {finishes.Count} finishes");
        return meshes;
    }
}
