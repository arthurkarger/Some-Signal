using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
using Object=UnityEngine.Object;

// Drive the production hit projection, collider checks and hinges against the
// generated scene. This is an isolated editor campaign with no live save store.
static class PuzzleReview
{
    static void Check(bool ok,string detail)
    {
        if (!ok) throw new InvalidOperationException("Puzzle check: "+detail);
    }

    static void CheckSteam(HousePuzzle house)
    {
        var gate=house.GetComponent<ListenerActivationGate>();
        Check(gate && gate.house==house && gate.settings && gate.settings.tuning!=null &&
            gate.settings.tuning.Valid() && gate.Phase==ListenerPhase.Dormant,"Listener scene binding");
        foreach(string sound in new[]{"ParanormalSteps2","SpiritBreath","Steam/Knock"})
            Check(Resources.Load<AudioClip>("Audio/"+sound),"Listener audio "+sound);
        Check(house.bath.release,"Listener latch");
        var entry=house.entry;
        Check(entry && entry.listener==gate && entry.house==house && entry.settings &&
            entry.settings.Valid && entry.handle && entry.handle.isTrigger,"entry binding");
        Check(entry.Stage==CryStage.Locked,"entry inactive before completion");
        var nursery=entry.nursery;
        Check(nursery && nursery.leaf && nursery.room && nursery.portal && !nursery.portal.open &&
            nursery.seal && nursery.spindle.childCount>0 && nursery.handle==entry.handle &&
            nursery.latch.clip && nursery.pin.clip && nursery.wood.clip,"nursery links");
        Check(nursery.room.GetComponentsInChildren<MeshRenderer>(true).Any(r=>r.name=="Nursery_Cot_Cotton"),
            "nursery mattress");
        // Sweep a controller-sized capsule out and back without touching the active campaign.
        var previous=nursery.leaf.localRotation;
        try
        {
            Physics.SyncTransforms();
            Vector3 basePoint=new Vector3(0,.32f,.36f);
            Vector3 topPoint=new Vector3(0,1.5f,.36f);
            Check(Physics.CapsuleCast(basePoint,topPoint,.28f,Vector3.back,out var closed,1.6f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) && closed.collider==nursery.slab,
                "closed entry blocks walking");
            nursery.leaf.localRotation=Quaternion.Euler(0,-EntryMotion.Angle(EntryMotion.Duration),0);
            Physics.SyncTransforms();
            Check(!Physics.CapsuleCast(basePoint,topPoint,.28f,Vector3.back,3.25f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore),"route to cot");
            Check(!Physics.CapsuleCast(basePoint+Vector3.back*3.25f,topPoint+Vector3.back*3.25f,.28f,
                Vector3.forward,3.25f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore),"route back");
        }
        finally {nursery.leaf.localRotation=previous;Physics.SyncTransforms();}
        var steam=house.steam;
        Check(steam && steam.view && steam.valve && steam.avatar && steam.glass && steam.ceramic &&
            steam.spray && steam.tap && steam.tiles.Length==4,"bathroom setup");
        var portrait=steam.avatar.GetComponentsInChildren<MeshRenderer>(true);
        Check(portrait.Length==8 && portrait.All(r=>r.gameObject.layer==24) &&
            portrait.Single(r=>r.name=="Hair").sharedMaterial.IsKeywordEnabled("_GROOM_CLIP") &&
            portrait.Single(r=>r.name=="Face").sharedMaterial.GetTexture("_Surface") &&
            steam.avatar.Find("Gaze"),"protagonist mirror rig");
        Check(steam.ceramic.sharedMaterial.GetTexture("_Faults") &&
            steam.glass.sharedMaterial.GetTexture("_Writing") && steam.glass.sharedMaterial.GetTexture("_Mist") &&
            steam.spray.GetTexture("_Noise"),"steam textures");
        Check(!steam.avatar.gameObject.activeSelf && steam.glass.gameObject.layer==25 &&
            (steam.view.cullingMask & (1<<24))==0,"mirror isolation");
        foreach(string id in new[]{"Spray","Basin","Drops","Pipes","Drain","Glass","Tile","Valve","Knock"})
            Check(Resources.Load<AudioClip>("Audio/Steam/"+id),"steam audio "+id);
        Physics.SyncTransforms();
        void Reach(BoxCollider target,Vector3 eye)
        {
            Check(target && target.isTrigger && Physics.Raycast(eye,target.bounds.center-eye,out var hit,
                HousePuzzle.Reach,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Collide) &&
                hit.collider==target,"bathroom line of sight from "+eye);
        }
        Reach(steam.tap,new Vector3(2.10f,1.64f,4.71f));
        foreach(var tile in steam.tiles) Reach(tile,new Vector3(1.79f,1.64f,4.98f));
    }

    [MenuItem("Some Signal/Check picture sequence",true)]
    static bool Available()=>!EditorApplication.isPlayingOrWillChangePlaymode;

    [MenuItem("Some Signal/Check picture sequence")]
    public static void Run()
    {
        var house=Object.FindFirstObjectByType<HousePuzzle>();
        Check(house && house.spiritModel,"missing Ouvinte in generated scene");
        Check(AssetDatabase.GetAssetPath(house.spiritModel).EndsWith("/Ouvinte.prefab",StringComparison.Ordinal),
            "Ouvinte must use the original generated prefab");
        var spiritParts=house.spiritModel.GetComponentsInChildren<MeshRenderer>(true);
        Check(spiritParts.Length==5,"Ouvinte mesh layout");
        foreach (var name in new[]{"Skin","Fabric","Hair","Brass","Glass"})
        {
            var part=Array.Find(spiritParts,p=>p.name==name);
            Check(part && part.GetComponent<MeshFilter>() && part.GetComponent<MeshFilter>().sharedMesh,
                "missing Ouvinte mesh "+name);
            var mat=part.sharedMaterial;
            Check(mat && mat.shader && mat.shader.name=="Some Signal/Study" &&
                mat.GetTexture("_BaseMap") && mat.GetTexture("_Probe") && mat.GetTexture("_SplitSum") &&
                mat.GetFloat("_ProbeDiffuse")>.5f,"Ouvinte material "+name);
            if (name=="Skin" || name=="Fabric")
                Check(mat.GetTexture("_Surface") && mat.GetFloat("_Strength")>0,"Ouvinte surface "+name);
        }
        Debug.Log("Ouvinte check OK: original prefab, five meshes, textures and HDR probe");
        CheckSteam(house);
        var catalog=house.sound.band.stations;
        int station=Array.FindIndex(catalog,x=>x.id==RadioCampaign.PictureStation);
        Check(station>=0 && house.pictures.Length==RadioCampaign.Pictures.Count,"incomplete scene");
        var mode=Physics.simulationMode;
        var cam=new GameObject("Clue replay").AddComponent<Camera>();
        cam.enabled=false;
        cam.fieldOfView=59;
        cam.nearClipPlane=.05f;
        var fresh=RadioCampaign.Create(catalog,Guid.NewGuid());
        try
        {
            Physics.simulationMode=SimulationMode.Script;
            foreach (bool mobile in new[]{false,true})
            {
                int w=mobile?1560:1920,h=mobile?720:1080;
                var surface=new RenderTexture(w,h,0);
                cam.targetTexture=surface;
                cam.aspect=w/(float)h;
                try
                {
                    var safe=new Rect(0,0,w,h);
                    // Each resolution starts from the same clean campaign, not the
                    // dropped frames and open/closed doors left by the previous replay.
                    house.Restore(fresh);
                    Physics.SyncTransforms();
                    var handle=house.entry.handle;
                    var player=Object.FindFirstObjectByType<CorridorWalk>();
                    Check(player && player.view,"entry player view");
                    // Use the actual spawn eye, inside the player capsule, rather than
                    // casting from behind the capsule into the player's own collider.
                    var entryView=player.view.position;
                    cam.transform.SetPositionAndRotation(entryView,Quaternion.LookRotation(handle.bounds.center-entryView));
                    var entryOk=CorridorWalk.Project(cam,handle,false,false,safe,h,mobile,out var entryRect,out _,true);
                    if(!entryOk)
                    {
                        var delta=handle.bounds.center-entryView;
                        var screen=cam.WorldToScreenPoint(handle.bounds.center);
                        bool found=Physics.Raycast(entryView,delta,out var obstruction,HousePuzzle.Reach,
                            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Collide);
                        Debug.LogError($"Entry projection {w}x{h}: eye={entryView}, target={handle.bounds.center}, distance={delta.magnitude}, screen={screen}, hit={(found?obstruction.collider.name:"none")}");
                    }
                    Check(entryOk,"entry bolt reachability");
                    if(mobile)Check(CorridorWalk.TouchHit(entryRect,new Vector2(entryRect.center.x,h-entryRect.center.y),h,h),
                        "entry touch target");
                    void Use(BoxCollider box,Vector3 eye,bool door=false)
                    {
                        cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(box.bounds.center-eye));
                        Check(CorridorWalk.Project(cam,box,door,box==house.key,safe,h,mobile,out var rect,out var ray),
                            "blocked projection "+box.name+" from "+eye);
                        if (mobile)
                        {
                            var tap=new Vector2(rect.center.x,h-rect.center.y);
                            Check(CorridorWalk.TouchHit(rect,tap,h,h) && !CorridorWalk.TouchHit(rect,Vector2.zero,h,h),"touch area");
                        }
                        Check(house.Use(box,ray),"use "+box.name);
                    }
                    foreach (var frame in house.pictures)
                    {
                        RadioCampaign campaign=null;
                        for (int n=1;n<=256;n++)
                        {
                            campaign=RadioCampaign.Create(catalog,new Guid(n,1,2,0,0,0,0,0,0,0,1));
                            if (campaign.Picture==frame.id) break;
                        }
                        Check(campaign.Picture==frame.id,"unreachable mount");
                        house.Restore(campaign);
                        Vector3 outer=new Vector3(.02f,1.64f,4.42f);
                        var knob=house.bath.knob;
                        Check(!house.Available && !house.key.gameObject.activeSelf && house.bath.locked &&
                            !house.Use(knob,new Ray(outer,knob.bounds.center-outer)),"early entry");
                        float mhz=campaign.Center(station);
                        // A clear but imperfect mobile tuning must release the frame.
                        float offCenter=mhz+.15f;
                        float weak=mhz+catalog[station].halfWidth*.9f;
                        for (int n=0;n<240;n++) campaign.Sample(weak,true,1f/60);
                        Check(campaign.Progress==RadioCampaign.Step.Listening,"weak reception must not release");
                        for (int n=0;n<120;n++) campaign.Sample(offCenter,true,1f/60);
                        Check(!house.Available,"must listen for three consecutive seconds");
                        campaign.Sample(weak,true,1f/60);
                        for (int n=0;n<180;n++) campaign.Sample(offCenter,true,1f/60);
                        Check(house.Available==frame.box && frame.body.isKinematic,"release at clear off-center reception");
                        var eye=frame.mount+frame.transform.forward*.85f+Vector3.up*.08f;
                        Check(!house.Use(frame.box,new Ray(eye,frame.transform.forward)),"wrong ray");
                        Use(frame.box,eye);
                        Check(!frame.body.isKinematic && frame.body.useGravity && frame.impact.clip &&
                            frame.impact.spatialBlend==1 && house.Available==house.key,"detach");
                        for(int i=0;i<132;i++) Physics.Simulate(1f/60);
                        Physics.SyncTransforms();
                        Check(frame.body.position.y<.41f && frame.body.position.y>.003f,"board collision "+frame.body.position);
                        Use(house.key,eye);
                        Check(!house.key.gameObject.activeSelf && house.Available==knob,"key");
                        Use(knob,outer,true);
                        for(int i=0;i<80;i++) house.bath.Advance(1f/60);
                        Check(campaign.Progress==RadioCampaign.Step.Unlocked && house.bath.Aperture==1 &&
                            house.bath.portal.open && campaign.BathOpen,"hinge");
                        house.Restore(campaign);
                        Check(house.bath.portal.open && !house.key.gameObject.activeSelf && frame.body.position.y<.1f,"resume");
                        Check(!Physics.CheckCapsule(new Vector3(1.036f,.32f,4.7f),new Vector3(1.036f,1.5f,4.7f),.28f,
                            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore),"bath threshold blocked");
                        Use(knob,new Vector3(2.26f,1.61f,4.6f),true);
                        for(int i=0;i<80;i++) house.bath.Advance(1f/60);
                        Check(!house.bath.portal.open && !campaign.BathOpen && !house.bath.locked,"close from inside");
                    }
                    Debug.Log($"Puzzle check OK {w}x{h} mobile={mobile} - all mounts, impact, key, unlock, passage and return");
                }
                finally
                {
                    cam.targetTexture=null;
                    Object.DestroyImmediate(surface);
                }
            }
        }
        finally
        {
            Physics.simulationMode=mode;
            house.Restore(fresh);
            Object.DestroyImmediate(cam.gameObject);
        }
    }
}
