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

    [MenuItem("Some Signal/Check picture sequence",true)]
    static bool Available()=>!EditorApplication.isPlayingOrWillChangePlaymode;

    [MenuItem("Some Signal/Check picture sequence")]
    public static void Run()
    {
        var house=Object.FindFirstObjectByType<HousePuzzle>();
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
                        for (int n=0;n<180;n++) campaign.Sample(mhz,true,1f/60);
                        Check(house.Available==frame.box && frame.body.isKinematic,"release");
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
