using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static partial class CorridorBuilder
{
    static void SetProbeMaterial(MeshRenderer r,NurseryDoor door,string part,Vector3 sample)
    {
        var source=r.sharedMaterial;
        var mat=GetOrCreate(part+"_"+r.name.Split('_').Last()+".mat",()=>new Material(source));
        mat.CopyPropertiesFromMaterial(source);
        mat.SetFloat("_ProbeDiffuse",2);
        var light=door.walk.puzzle.circuit.NurseryLight(sample);
        mat.SetVector("_LocalLight",new Vector4(light.x,light.y,light.z,0));
        mat.enableInstancing=true;
        r.sharedMaterial=mat;
    }

    static void BuildNursery(CorridorWalk player)
    {
        var story=player.puzzle.entry;
        var door=story.nursery=story.gameObject.AddComponent<NurseryDoor>();
        door.walk=player;
        door.handle=story.handle;
        door.optics=player.view.GetComponent<RelayOptics>();
        var pivot=door.leaf=new GameObject("Entry hinge").transform;
        pivot.SetParent(door.transform,false);
        pivot.position=new Vector3(.443f,0,-.047f);
        door.spindle=new GameObject("Brass spindle").transform;
        door.spindle.SetParent(pivot,false);
        door.spindle.position=door.handle.transform.position;
        SplitLeaf(pivot,"In",0,0,door);
        if(!door.seal || door.spindle.childCount==0)
            throw new InvalidDataException("Entry card or handle missing");
        var slab=door.slab=pivot.gameObject.AddComponent<BoxCollider>();
        slab.center=new Vector3(-.443f,1.055f,.047f);
        slab.size=new Vector3(.882f,2.09f,.084f);
        var aperture=new GameObject("Nursery threshold");
        aperture.transform.position=new Vector3(0,1.046f,-.08f);
        aperture.transform.localScale=new Vector3(.88f,2.092f,.16f);
        door.portal=aperture.AddComponent<OcclusionPortal>();
        door.portal.open=false;

        door.latch=Source("Handle spring",door.spindle,Vector3.zero);
        door.latch.clip=Sound("Latch");
        door.latch.volume=.27f;
        door.latch.pitch=.83f;
        door.pin=Source("Lower hinge",pivot,Vector3.up*.68f);
        door.pin.clip=Sound("Pivot");
        door.pin.volume=.125f;
        door.wood=Source("Walnut under tension",pivot,new Vector3(-.44f,1.43f,0));
        door.wood.clip=Sound("DoorOpening");
        door.wood.pitch=.642f;
        door.wood.volume=.79f;

        var pieces=BuildRoom("Nursery",null,new Vector3(-.15f,1.48f,-2.43f),
            new Vector3(0,1.445f,-3.18f),new Vector3(6.4f,2.89f,6.04f),door);

        // Bake the cot shadows once. Reuse a single mesh and material for all
        // uprights, with probe lighting instead of 34 distinct lightmap charts.
        var uprights=pieces.Where(r=>r.name.StartsWith("Nursery_Spindle",StringComparison.Ordinal)).ToArray();
        if(uprights.Length!=34)throw new InvalidDataException("Missing cot uprights");
        var first=uprights[0];
        SetProbeMaterial(first,door,"Spindle",new Vector3(0,.67f,-3.33f));
        var mesh=first.GetComponent<MeshFilter>().sharedMesh;
        foreach(var r in uprights)
        {
            var center=r.bounds.center;
            r.GetComponent<MeshFilter>().sharedMesh=mesh;
            r.transform.position+=center-first.bounds.center;
            r.sharedMaterial=first.sharedMaterial;
        }
    }
}
