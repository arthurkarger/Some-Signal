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
    // The original FBX combines the moving parts with the jamb by finish.
    // Keep every face's imported tangents and both UV sets, including the
    // original lightmap charts. Discard just the flat black occluder.
    static void SplitLeaf(Transform pivot)
    {
        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            if (!r.name.StartsWith("Door_End_",StringComparison.Ordinal)) continue;
            string finish = r.name.Split('_').Last();
            if (finish=="Trim" || finish=="Stucco") continue;
            var mesh = r.GetComponent<MeshFilter>().sharedMesh;
            var points = mesh.vertices.Select(p=>r.transform.TransformPoint(p)).ToArray();
            var triangles = mesh.triangles;
            var fixedFaces = new List<int>();
            var moving = new List<int>();
            for (int j=0; j<triangles.Length; j+=3)
            {
                Vector3 a=points[triangles[j]], b=points[triangles[j+1]], c=points[triangles[j+2]];
                Vector3 p=(a+b+c)/3f;
                if (finish=="Ink" && p.x>6.60f) continue;
                bool leaf = finish=="Walnut" || finish=="Ink" ||
                    (finish=="Brass" && p.z<8.70f) ||
                    (finish=="Bronze" && Mathf.Abs(p.z-8.36f)<.42f) ||
                    (finish=="Oak" && p.y>.03f && p.y<2.09f && Mathf.Abs(p.z-8.36f)<.40f);
                var list=leaf?moving:fixedFaces;
                for (int k=0;k<3;k++) list.Add(triangles[j+k]);
            }
            void Keep(List<int> indices, string label, bool dynamicPart)
            {
                if (indices.Count==0) return;
                var piece=Object.Instantiate(mesh);
                piece.triangles=indices.ToArray();
                piece.name=label+finish;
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
                if (dynamicPart) obj.transform.SetParent(pivot,true);
                else GameObjectUtility.SetStaticEditorFlags(obj,StaticEditorFlags.BatchingStatic|StaticEditorFlags.OccludeeStatic);
            }
            Keep(fixedFaces,"Jamb",false);
            Keep(moving,"Leaf",true);
            Object.DestroyImmediate(r.gameObject);
        }
    }

    static void Study()
    {
        var door = new GameObject("Office hinge").AddComponent<StudyDoor>();
        var pivot=door.transform;
        pivot.position=new Vector3(6.608f,0,8.803f);
        SplitLeaf(pivot);
        door.slab=door.gameObject.AddComponent<BoxCollider>();
        door.slab.center=new Vector3(-.002f,1.055f,-.443f);
        door.slab.size=new Vector3(.084f,2.088f,.882f);
        var knob=door.knob=door.gameObject.AddComponent<BoxCollider>();
        knob.center=new Vector3(-.008f,1.045f,-.832f);
        knob.size=new Vector3(.283f,.076f,.075f);
        var portal=new GameObject("Study threshold");
        portal.transform.position=new Vector3(6.683f,1.05f,8.36f);
        portal.transform.localScale=new Vector3(.08f,2.11f,.89f);
        door.portal=portal.AddComponent<OcclusionPortal>();
        door.portal.open=false;
        var player=Object.FindFirstObjectByType<CorridorWalk>();
        player.study=door;
        door.player=player.GetComponent<CharacterController>();
        var data=JsonUtility.FromJson<Interior>(Load<TextAsset>(Art+"Study.json").text);
        var shader=Load<Shader>("Assets/Shaders/Study.shader");
        if(ShaderUtil.ShaderHasError(shader))
            throw new InvalidDataException(string.Join("\n",ShaderUtil.GetShaderMessages(shader).Select(m=>m.message)));
        var finishes=new Dictionary<string,Material>();
        Probe("Study",new Vector3(8.31f,1.49f,8.36f),new Vector3(8.70f,1.29f,8.36f),new Vector3(3.9f,2.58f,4.04f));
        foreach(var f in data.materials)
        {
            var mat=GetOrCreate("Study_"+f.name+".mat",()=>new Material(shader));
            mat.shader=shader;
            mat.enableInstancing=true;
            var stem=Art+"Surfaces/"+f.baseMap;
            mat.SetTexture("_BaseMap",Load<Texture2D>(stem+"_Base.jpg"));
            mat.SetTexture("_Surface",f.strength>0?Load<Texture2D>(stem+"_Surface.png"):null);
            mat.SetTexture("_LightField",Load<Texture2D>(Art+"Lighting/Study.png"));
            mat.SetTexture("_Probe",Load<Cubemap>(Art+"Lighting/Study.exr"));
            mat.SetTexture("_SplitSum",Load<Texture2D>(Art+"Lighting/SplitSum.png"));
            if(!ColorUtility.TryParseHtmlString("#"+f.color,out var color)) throw new InvalidDataException(f.name);
            mat.SetColor("_Tint",color);
            mat.SetFloat("_Strength",f.strength);
            mat.SetFloat("_Metal",f.metal);
            mat.SetFloat("_Rough",f.rough);
            mat.SetFloat("_Glow",f.emission);
            mat.SetFloat("_Glass",f.name=="Night"?1:0);
            mat.SetFloat("_Cull",(float)(f.name=="Linen"?CullMode.Off:CullMode.Back));
            finishes.Add(f.name,mat);
        }
        var root=Object.Instantiate(Load<GameObject>(Art+"Models/Study.fbx"));
        root.name="Receiving station";
        var meshes=root.GetComponentsInChildren<MeshRenderer>();
        if(meshes[0].bounds.center.x<0) root.transform.Rotate(0,180,0,Space.World);
        int count=0;
        foreach(var r in meshes)
        {
            var mesh=r.GetComponent<MeshFilter>().sharedMesh;
            if(!mesh.HasVertexAttribute(VertexAttribute.TexCoord1) || !mesh.HasVertexAttribute(VertexAttribute.Tangent)
               || mesh.subMeshCount!=1 || r.bounds.center.x<6.5f || r.bounds.center.z<6.29f)
                throw new InvalidDataException("Study placement or UVs "+r.name+" "+r.bounds);
            count+=(int)mesh.GetIndexCount(0)/3;
            r.sharedMaterial=finishes[r.name.Split('_').Last()];
            r.shadowCastingMode=ShadowCastingMode.Off;
            r.receiveShadows=false;
            r.lightProbeUsage=LightProbeUsage.Off;
            if (r.name.StartsWith("Study_Leaf_"))
            {
                r.transform.SetParent(pivot,true);
                continue;
            }
            var flags=StaticEditorFlags.BatchingStatic|StaticEditorFlags.OccludeeStatic;
            if (r.name.EndsWith("_Lime")||r.name.EndsWith("_Damask")) flags|=StaticEditorFlags.OccluderStatic;
            GameObjectUtility.SetStaticEditorFlags(r.gameObject,flags);
            if (r.name.StartsWith("Study_Pens_") || r.name=="Study_Chair_Brass")
            {
                var lod=r.gameObject.AddComponent<LODGroup>();
                lod.SetLODs(new[]{new LOD(.024f,new Renderer[]{r})});
                lod.RecalculateBounds();
            }
        }
        EquipRadio(player,meshes);
        Debug.Log($"Study verified {meshes.Length} meshes, {count} triangles, {finishes.Count} finishes");
        AudioSource Source(string name, Transform parent, Vector3 pos)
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
        AudioClip Sound(string name)=>Load<AudioClip>("Assets/Resources/Audio/"+name+".ogg");
        door.latch=Source("Mortise lock",pivot,new Vector3(0,1.04f,-.832f));
        door.release=Sound("Latch");
        door.catchSound=Sound("Catch");
        door.hinge=Source("Pin",pivot,Vector3.up);
        door.hinge.clip=Sound("Pivot");
        door.hinge.volume=.22f;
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
}
