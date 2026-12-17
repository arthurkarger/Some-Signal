using UnityEngine;

// Only these reversible adapters have write access to the house. Never move a door or tune the set.
internal sealed class ListenerWorld
{
    readonly HousePuzzle house;
    readonly ListenerTuning tuning;
    readonly AudioSource emitter;
    readonly AudioLowPassFilter filter;
    readonly AudioClip knock,steps,breath,latch;
    readonly Transform eye;
    float originalDim,elapsed,duration,amount,gaze;
    ListenerAct active;
    internal Vector3 Target {get;private set;}
    internal bool Body=>active==ListenerAct.Silhouette;
    internal bool Playing=>active!=ListenerAct.Silence;
    internal ListenerWorld(HousePuzzle h,ListenerTuning config)
    {
        house=h;tuning=config;eye=h.steam.view.transform;
        emitter=new GameObject("Listener • spatial").AddComponent<AudioSource>();
        emitter.transform.SetParent(h.steam.transform,false);
        emitter.playOnAwake=false;emitter.spatialBlend=1;emitter.dopplerLevel=0;
        emitter.minDistance=1.1f;emitter.maxDistance=10;emitter.reverbZoneMix=.64f;
        filter=emitter.gameObject.AddComponent<AudioLowPassFilter>();
        filter.lowpassResonanceQ=1;
        knock=Resources.Load<AudioClip>("Audio/Steam/Knock");
        steps=Resources.Load<AudioClip>("Audio/ParanormalSteps2");
        breath=Resources.Load<AudioClip>("Audio/SpiritBreath");
        latch=h.bath.release;
    }
    AudioClip Clip(ListenerAct a)
    {
        switch(a)
        {
            case ListenerAct.Knock:return knock;
            case ListenerAct.Lure:return latch;
            case ListenerAct.Steps:return steps;
            case ListenerAct.Breath:return breath;
            default:return null;
        }
    }
    internal bool Available(ListenerAct a)
    {
        switch(a)
        {
            case ListenerAct.Power:return house.circuit && house.circuit.roomPower>.45f;
            case ListenerAct.Glass:return house.steam.glass && !house.steam.penalty.Active;
            case ListenerAct.Receiver:return house.sound.radio.Powered && house.sound.Campaign.Receiving<0;
            case ListenerAct.Silhouette:return house.Spirit!=null;
            default:return Clip(a) && AudioListener.volume>0;
        }
    }
    internal bool Begin(ListenerAct kind,Vector3 point,float time,float intensity)
    {
        if(Playing || !Available(kind))return false;
        if(kind==ListenerAct.Silhouette && !house.Spirit.Present(point,eye.position-point))return false;
        elapsed=gaze=0;active=kind;duration=time;
        amount=Mathf.Clamp01(intensity);
        Target=Body?point+Vector3.up*1.47f:point;
        if(kind==ListenerAct.Power)originalDim=house.circuit.SpiritDim;
        var clip=Clip(kind);
        if(clip)
        {
            emitter.transform.position=point;
            emitter.clip=clip;
            emitter.pitch=.88f+.12f*amount;
            emitter.volume=tuning.soundLevel*(.53f+.47f*amount);
            Filter();
            emitter.Play();
        }
        return true;
    }
    internal void Filter()
    {
        if(!emitter || !emitter.clip)return;
        bool wall=Physics.Linecast(eye.position,Target,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
        float opening=ListenerPerception.Room(Target)==ListenerRoom.Office?house.office.Aperture:house.bath.Aperture;
        filter.cutoffFrequency=wall?Mathf.Lerp(520,1550,opening):6800;
    }
    internal void Sight(ListenerSight sight,float dt)
    {
        if(!Body)return;
        if(!ListenerSpace.Clear(Target-Vector3.up*1.47f)){End();return;}
        gaze=sight==ListenerSight.Glance || sight==ListenerSight.Direct?gaze+dt:0;
    }
    internal void Tick(float dt)
    {
        if(!Playing)return;
        elapsed+=dt;
        float fraction=elapsed/duration;
        if(fraction>=1){End();return;}
        float fade=Mathf.SmoothStep(0,1,Mathf.Min(fraction,1-fraction)*3);
        if(Body)
        {
            if(gaze>=tuning.withdrawAfter || !house.Spirit.Pose(elapsed,amount)) End();
        }
        else if(active==ListenerAct.Power)
            house.circuit.SetSpiritDim(originalDim+(1-originalDim)*tuning.dim*amount*fade);
        else if(active==ListenerAct.Glass)
            house.steam.ListenerAbsence=fraction>.22f && fraction<.78f;
        else if(active==ListenerAct.Receiver)
            house.sound.Interference(tuning.interference*fade*amount*(.8f+.2f*Mathf.Sin(elapsed*13)));
        else if(duration-elapsed<.22f)
            emitter.volume=tuning.soundLevel*(.53f+.47f*amount)*(duration-elapsed)/.22f;
    }
    internal void End()
    {
        if(emitter){emitter.Stop();emitter.clip=null;}
        if(house)
        {
            if(active==ListenerAct.Power && house.circuit)house.circuit.SetSpiritDim(originalDim);
            if(active==ListenerAct.Glass && house.steam)house.steam.ListenerAbsence=false;
            if(active==ListenerAct.Receiver && house.sound)house.sound.Interference(0);
            if(Body)house.Spirit?.Retire();
        }
        active=ListenerAct.Silence;
    }
    internal void Dispose(){End();if(emitter)Object.Destroy(emitter.gameObject);}
}
