using System;
using UnityEngine;
using UnityEditor;
using Object=UnityEngine.Object;

// Exercise the same camera, imported parts, hit colliders and pointer capture
// used at runtime. Neither touch events nor keyboard focus are sent to the OS.
static class RadioReview
{
    static void Check(bool ok, string what)
    {
        if (!ok) throw new InvalidOperationException("Radio test: "+what);
    }

    [MenuItem("Some Signal/Check analogue receiver",true)]
    static bool Available()=>!EditorApplication.isPlayingOrWillChangePlaymode;

    [MenuItem("Some Signal/Check analogue receiver")]
    public static void Run()
    {
        var rx=Object.FindFirstObjectByType<AnalogRadio>();
        Check(rx && rx.sound && rx.sound.bus,"missing receiver or output group");
        Check(rx.sound.bus.audioMixer.GetFloat(ReceiverSound.GainParameter,out _),"mixer fader");
        var plan=rx.sound.band.stations;
        Check(plan.Length>0 && rx.sound.hiss && rx.sound.flutter && rx.sound.switchClick.clip,"audio assets");
        int ballerina=Array.FindIndex(plan,s=>s.id==RadioCampaign.BallerinaStation);
        Check(ballerina>=0 && plan[ballerina].program && plan[ballerina].program.samples>0,
            "missing ballerina station or audio");
        Check(plan[ballerina].condition==RadioCampaign.BathroomCondition,"ballerina progression gate");
        // Resources are loaded dynamically by ReceiverSound, so verify both imports explicitly.
        foreach (string name in new[]{"BallerinaLaugh1","BallerinaLaugh2"})
        {
            var laugh=Resources.Load<AudioClip>("Audio/"+name);
            Check(laugh && laugh.samples>0 && laugh.channels==1 && laugh.length>0,
                "missing or invalid mono laughter: "+name);
        }
        var panic=Resources.Load<AudioClip>("Audio/PlayerPanicBreath");
        Check(panic && panic.samples>0 && panic.length>0,"missing or invalid player panic breathing");
        CampaignReview.Run(plan);
        foreach (var station in plan)
        {
            if (station.id==RadioCampaign.PictureStation && !station.program) continue;
            Check(station.program && station.program.samples>0,"empty programme");
        }
        FmBand.Noise(1,out float noise,out float beat);
        Check(noise==0 && beat==0,"noise at lock");
        FmBand.Noise(.5f,out noise,out beat);
        Check(noise>0 && beat>0,"interference missing");
        Physics.SyncTransforms();
        Replay(rx,1920,1080,-1);
        Replay(rx,1560,720,41);
    }

    static void Replay(AnalogRadio rx,int w,int h,int pointer)
    {
        var cam=new GameObject("Receiver input replay").AddComponent<Camera>();
        cam.enabled=false;
        var target=new RenderTexture(w,h,0);
        cam.targetTexture=target;
        cam.aspect=w/(float)h;
        cam.fieldOfView=59;
        cam.nearClipPlane=.05f;
        var eye=new Vector3(8.82f,1.64f,9.08f);
        var aim=Quaternion.LookRotation(rx.receiver.transform.position-eye);
        Vector2 Pixel(BoxCollider part)=>cam.WorldToScreenPoint(part.transform.position);
        void Drag(BoxCollider part,float length)
        {
            var pos=Pixel(part);
            rx.Feed(pointer,TouchPhase.Began,pos);
            rx.Feed(pointer,TouchPhase.Moved,pos+Vector2.right*(length*h));
            rx.Feed(pointer,TouchPhase.Ended,pos+Vector2.right*(length*h));
        }
        try
        {
            cam.transform.SetPositionAndRotation(eye-Vector3.forward*2,aim);
            Check(!rx.Begin(cam),"out of range");
            cam.transform.SetPositionAndRotation(eye,aim);
            Check(rx.Begin(cam),"context ray");
            rx.AdvanceFocus(.27f);
            Check(!rx.Ready && cam.transform.position!=eye,"arrival");
            rx.AdvanceFocus(.4f);
            Check(rx.Ready && Vector3.Distance(cam.transform.position,rx.Seat(cam))<.001f,"camera framing");
            Drag(rx.power,0);
            Check(rx.Powered,"switch on");
            var level=rx.Volume;
            Drag(rx.volume,-.14f);
            Check(Mathf.Abs(rx.Volume-(level-.308f))<.001f,"volume travel");
            var pos=Pixel(rx.tuning);
            float selected=rx.Frequency;
            rx.Feed(pointer,TouchPhase.Began,pos);
            rx.Feed(53,TouchPhase.Began,Pixel(rx.volume));
            rx.Feed(53,TouchPhase.Moved,pos+Vector2.left*200);
            rx.Feed(53,TouchPhase.Ended,pos);
            Check(rx.Frequency==selected && Mathf.Abs(rx.Volume-(level-.308f))<.001f,"stolen pointer");
            rx.Feed(pointer,TouchPhase.Moved,pos+Vector2.up*(h*.1f));
            rx.Feed(pointer,TouchPhase.Canceled,pos);
            rx.Feed(pointer,TouchPhase.Moved,pos);
            Check(Mathf.Abs(rx.Frequency-(selected+1.4f))<.001f,"vertical tuning and cancellation");
            Drag(rx.tuning,-2);
            Check(rx.Frequency==FmBand.Low && rx.needle.localPosition.x<-.19f,"87.5 stop");
            Drag(rx.tuning,2);
            Check(rx.Frequency==FmBand.High && rx.needle.localPosition.x>.19f,"108 stop");
            if(pointer<0)
            {
                rx.Scroll(pos,-1);
                Check(Mathf.Abs(rx.Frequency-107.9f)<.001f,"mouse fine tuning");
            }
            Drag(rx.power,0);
            Check(!rx.Powered,"switch off");
            if (pointer<0) rx.Leave();
            else
            {
                rx.Feed(pointer,TouchPhase.Began,rx.BackRect.center);
                rx.Feed(pointer,TouchPhase.Ended,rx.BackRect.center);
            }
            for(int i=0;i<80;i++) rx.AdvanceFocus(1f/90);
            Check(!rx.Inspecting && Vector3.Distance(cam.transform.position,eye)<.0001f &&
                  Quaternion.Angle(cam.transform.rotation,aim)<.1f,"restore");
            Debug.Log($"Radio test OK {w}x{h}, pointer {pointer}, {rx.sound.band.stations.Length} stations, mixer, reach, focus, switch, drag, FM limits, return");
        }
        finally
        {
            rx.Cancel();
            rx.Preview(false,AnalogRadio.StartMHz,AnalogRadio.StartVolume);
            cam.targetTexture=null;
            Object.DestroyImmediate(cam.gameObject);
            Object.DestroyImmediate(target);
            Physics.SyncTransforms();
        }
    }
}
