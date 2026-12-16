using UnityEngine;

internal sealed class BathroomSound
{
    readonly StudyDoor door;
    readonly AudioSource[] beds=new AudioSource[6];
    readonly AudioLowPassFilter[] filters=new AudioLowPassFilter[6];
    readonly AudioSource valve,tile,breath,progress;
    readonly AudioLowPassFilter muffler;
    readonly Transform root;
    float tail;

    AudioSource Source(string clip,Vector3 position,bool loop=false)
    {
        var obj=new GameObject(clip);
        obj.transform.SetParent(root,false);
        obj.transform.position=position;
        var a=obj.AddComponent<AudioSource>();
        a.clip=Resources.Load<AudioClip>("Audio/"+clip);
        a.playOnAwake=false;
        a.spatialBlend=1;
        a.minDistance=.85f;
        a.maxDistance=10;
        a.dopplerLevel=0;
        a.loop=loop;
        a.volume=loop?0:.26f;
        a.reverbZoneMix=.68f;
        return a;
    }

    internal BathroomSound(Transform parent,StudyDoor door)
    {
        this.door=door;
        root=parent;
        string[] clips={"Spray","Basin","Drops","Pipes","Drain","Glass"};
        var jet=new Vector3(2.581f,1.817f,5.54f);
        var basin=new Vector3(2.674f,.21f,5.54f);
        var tap=new Vector3(2.246f,1.14f,5.46f);
        var glass=new Vector3(2.28f,1.58f,3.52f);
        Vector3[] points={jet,basin,jet+Vector3.back*.22f,tap,basin,glass};
        for(int i=0;i<beds.Length;i++)
        {
            beds[i]=Source("Steam/"+clips[i],points[i],true);
            filters[i]=beds[i].gameObject.AddComponent<AudioLowPassFilter>();
            filters[i].lowpassResonanceQ=1;
        }
        valve=Source("Steam/Valve",tap);
        tile=Source("Steam/Tile",glass);
        progress=Source("CanvasProgress",glass);
        breath=Source("SpiritBreath",glass,true);
        muffler=breath.gameObject.AddComponent<AudioLowPassFilter>();
        var zone=SourceZone();
        zone.reverbPreset=AudioReverbPreset.Bathroom;
        zone.minDistance=1.25f;
        zone.maxDistance=1.92f;
    }
    AudioReverbZone SourceZone()
    {
        var zone=new GameObject("Ceramic room").AddComponent<AudioReverbZone>();
        zone.transform.SetParent(root,false);
        zone.transform.position=new Vector3(2.61f,1.47f,4.7f);
        return zone;
    }
    internal void Turn(bool on) { valve.pitch=on?.97f:.82f; valve.Play(); }
    internal void Click(Vector3 p,int n)
    {
        tile.transform.position=p;
        tile.pitch=.93f+.035f*n;
        tile.Play();
    }
    internal void Confirm() { if(progress.clip) progress.Play(); }
    static void Mix(AudioSource a,float gain,float dt)
    {
        if(!a.clip || (gain==0 && a.volume==0)) return;
        if(gain>0 && !a.isPlaying) a.Play();
        a.volume=Mathf.MoveTowards(a.volume,gain,dt*.85f);
        if(a.volume==0) a.Stop();
    }
    internal void Tick(Transform eye,bool inside,float flow,float stroke,float amount,float approach,float dt)
    {
        float pass=inside?1:door.Transmission;
        tail=Mathf.MoveTowards(tail,flow,dt*(flow>tail?.8f:.37f));
        for(int i=0;i<beds.Length;i++)
        {
            float gain=i==0?.31f*flow:i==1?.40f*flow:i==2?.18f*flow:i==3?.105f*flow:i==4?.25f*tail:.067f*stroke;
            if(gain==0 && beds[i].volume==0) continue;
            filters[i].cutoffFrequency=Mathf.Lerp(460,14800,pass*pass);
            Mix(beds[i],gain*pass,dt);
        }
        if(amount>0)
        {
            Vector3 back=-eye.forward; back.y=0;
            back.Normalize();
            Vector3 start=eye.position-Vector3.up*.09f;
            float distance=Mathf.Lerp(2.45f,.23f,approach);
            if(Physics.Raycast(start,back,out var hit,distance,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                distance=Mathf.Max(.09f,hit.distance-.1f);
            breath.transform.position=start+back*distance;
            muffler.cutoffFrequency=Mathf.Lerp(900,8400,approach);
        }
        Mix(breath,amount*pass,dt);
    }
    internal void Stop()
    {
        foreach(var a in beds) if(a){a.Stop(); a.volume=0;}
        tail=0;
        if(breath){breath.Stop();breath.volume=0;}
        if(valve) valve.Stop();
        if(tile) tile.Stop();
        if(progress) progress.Stop();
    }
}
