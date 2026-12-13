using System;
using System.Linq;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using Object=UnityEngine.Object;

public static partial class CorridorBuilder
{
    // A thin wood back closes the original one-sided print. The plaster
    // underneath uses the wall's world UV scale and the local irradiance field.
    static Renderer Panel(HangingPicture frame,bool plaster)
    {
        var obj=new GameObject((plaster?"Plaster":"Backing")+frame.id);
        var tr=obj.transform;
        tr.SetPositionAndRotation(frame.mount,frame.orientation);
        tr.position-=tr.forward*(plaster?.033f:.017f);
        if (!plaster) tr.SetParent(frame.transform,true);
        float x=frame.box.size.x*.5f-(plaster?.003f:.028f);
        float y=frame.box.size.y*.5f-(plaster?.003f:.028f);
        var vertices=new[]{new Vector3(-x,-y,0),new Vector3(x,-y,0),new Vector3(x,y,0),new Vector3(-x,y,0)};
        var mesh=new Mesh{name=obj.name};
        mesh.vertices=vertices;
        mesh.triangles=plaster?new[]{0,1,2,0,2,3}:new[]{2,1,0,3,2,0};
        mesh.uv=vertices.Select(v=>{
            var w=tr.TransformPoint(v);
            return plaster?new Vector2(Mathf.Abs(tr.forward.x)>.5f?w.z:w.x,w.y)/2.23f:new Vector2(v.x,v.y*2);
        }).ToArray();
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        AssetDatabase.CreateAsset(mesh,Root+"/"+obj.name+".asset");
        obj.AddComponent<MeshFilter>().sharedMesh=mesh;
        var r=obj.AddComponent<MeshRenderer>();
        r.sharedMaterial=Load<Material>(Root+(plaster?"/Relay_Lime.mat":"/Relay_Oak.mat"));
        r.shadowCastingMode=ShadowCastingMode.Off;
        r.enabled=false;
        return r;
    }

    static void Pictures(CorridorWalk player,StudyDoor bath)
    {
        var puzzle=player.puzzle=player.gameObject.AddComponent<HousePuzzle>();
        puzzle.office=player.study;
        puzzle.bath=bath;
        puzzle.sound=player.receiver.sound;
        puzzle.circuit=Object.FindFirstObjectByType<RelayCircuit>();
        puzzle.spiritModel=PeripheralSpiritAsset.Find();
        var meshes=Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
        puzzle.pictures=RadioCampaign.Pictures.Select(id=>
        {
            var parts=meshes.Where(m=>m.name.StartsWith("Frame_"+id+"_",StringComparison.Ordinal)).ToArray();
            var oak=parts.Single(m=>m.name.EndsWith("_Oak")).bounds;
            var print=parts.Single(m=>m.name.EndsWith("_Prints")).bounds;
            var delta=print.center-oak.center;
            var normal=Mathf.Abs(delta.x)>Mathf.Abs(delta.z)?Vector3.right*Mathf.Sign(delta.x):Vector3.forward*Mathf.Sign(delta.z);
            var frame=new GameObject(id).AddComponent<HangingPicture>();
            frame.mount=oak.center;
            frame.orientation=Quaternion.LookRotation(normal);
            frame.transform.SetPositionAndRotation(frame.mount,frame.orientation);
            frame.id=id;
            frame.finishes=parts;
            foreach (var part in parts)
            {
                GameObjectUtility.SetStaticEditorFlags(part.gameObject,0);
                part.transform.SetParent(frame.transform,true);
            }
            frame.box=frame.gameObject.AddComponent<BoxCollider>();
            frame.box.size=new Vector3(Mathf.Max(oak.size.x,oak.size.z),oak.size.y,.064f);
            frame.body=frame.gameObject.AddComponent<Rigidbody>();
            frame.body.mass=1.8f;
            frame.body.isKinematic=true;
            frame.body.useGravity=false;
            frame.impact=Source("Wood contact",frame.transform,Vector3.zero);
            frame.impact.clip=Sound("FrameImpact");
            frame.backing=Panel(frame,false);
            frame.wall=Panel(frame,true);
            return frame;
        }).ToArray();
        var hook=new GameObject("Warded key");
        var model=Object.Instantiate(Load<GameObject>(Art+"Models/Bath/Key.fbx"),hook.transform);
        var r=puzzle.brass=model.GetComponentInChildren<MeshRenderer>();
        r.sharedMaterial=Load<Material>(Root+"/Relay_Brass.mat");
        r.shadowCastingMode=ShadowCastingMode.Off;
        if (r.bounds.size.y<.12f || r.bounds.size.y>.14f) throw new InvalidDataException("Key units "+r.bounds);
        puzzle.key=hook.AddComponent<BoxCollider>();
        puzzle.key.isTrigger=true;
        puzzle.key.size=new Vector3(.074f,.148f,.017f);
        hook.SetActive(false);
    }
}
