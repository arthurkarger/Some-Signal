using UnityEngine;

// Every emitter is parented to the stationary story root. Only the two RF layers
// use the receiver bus. A powered-down set cannot mute the physical source.
internal sealed class BehindDoorSound
{
    sealed class Point
    {
        internal readonly AudioSource source;
        readonly AudioLowPassFilter filter;
        internal Point(Transform parent,string name,Vector3 at,AudioClip clip,float near,float far,ReceiverSound radio=null)
        {
            var obj=new GameObject(name);
            obj.transform.SetParent(parent,false);
            obj.transform.position=at;
            source=obj.AddComponent<AudioSource>();
            source.playOnAwake=false;
            source.volume=0;
            source.spatialBlend=1;
            source.minDistance=near;
            source.maxDistance=far;
            source.rolloffMode=AudioRolloffMode.Linear;
            source.dopplerLevel=0;
            source.reverbZoneMix=radio?.19f:.74f;
            source.clip=clip;
            if(clip && clip.loadState==AudioDataLoadState.Unloaded)clip.LoadAudioData();
            if(radio)source.outputAudioMixerGroup=radio.bus;
            filter=obj.AddComponent<AudioLowPassFilter>();
            filter.lowpassResonanceQ=1;
        }
        internal void Mix(float gain,float hz,float dt,float cursor=0,bool loop=true)
        {
            var clip=source.clip;
            if(!clip || clip.samples<2 || clip.loadState!=AudioDataLoadState.Loaded)return;
            if(!loop && (cursor<0 || cursor>=clip.length))gain=0;
            if(gain<=0 && source.volume<=0)return;
            if(gain>0 && !source.isPlaying)
            {
                source.loop=loop;
                source.timeSamples=Mathf.Clamp((int)(Mathf.Repeat(cursor,clip.length)*clip.frequency),0,clip.samples-1);
                source.Play();
            }
            filter.cutoffFrequency=hz;
            source.volume=Mathf.Lerp(source.volume,gain,1-Mathf.Exp(-dt*14));
            if(gain<=0 && source.volume<.0002f)Stop();
        }
        internal void Stop(){if(source){source.Stop();source.volume=0;}}
    }
    readonly Point sob,scratch,wallVoice,doorVoice,radioCry,doorCry,carrier,latch;
    readonly Point[] all;
    readonly HousePuzzle house;
    readonly BehindDoorSettings cfg;
    readonly Vector3 wall,entry;
    readonly AudioDistortionFilter distortion;
    float age;
    internal BehindDoorSound(Transform root,HousePuzzle h,BehindDoorSettings config,Vector3 handle)
    {
        house=h;cfg=config;
        foreach(var tile in h.steam.tiles)wall+=tile.bounds.center/h.steam.tiles.Length;
        wall+=Vector3.forward*.19f;
        entry=new Vector3(.06f,.58f,-.48f);
        sob=new Point(root,"Behind ceramic",wall+Vector3.up*.31f,cfg.sob,1,cfg.wallRange);
        scratch=new Point(root,"Grout",wall,cfg.grout,.75f,cfg.wallRange);
        wallVoice=new Point(root,"Wall line",wall+Vector3.up*.43f,cfg.wallLine,1.3f,cfg.wallRange);
        doorVoice=new Point(root,"Entry line",entry+Vector3.up*.93f,cfg.doorLine,1.45f,cfg.wallRange);
        latch=new Point(root,"Locked spindle",handle,h.bath.release,.73f,4);
        doorCry=new Point(root,"Beyond threshold",entry,cfg.infant,1.5f,cfg.doorRange);
        // Keep short corridor reflections local to the voices, not the entire mix.
        doorCry.source.gameObject.AddComponent<AudioReverbFilter>().reverbPreset=AudioReverbPreset.Hallway;
        doorVoice.source.gameObject.AddComponent<AudioReverbFilter>().reverbPreset=AudioReverbPreset.Hallway;
        var cabinet=h.sound.transform.position;
        radioCry=new Point(root,"RX-47 return",cabinet,cfg.infant,.85f,12,h.sound);
        carrier=new Point(root,"RX-47 subcarrier",cabinet,cfg.carrier,.85f,12,h.sound);
        distortion=carrier.source.gameObject.AddComponent<AudioDistortionFilter>();
        all=new[]{sob,scratch,wallVoice,doorVoice,latch,doorCry,radioCry,carrier};
    }
    public void SilenceInfant()
    {
        doorCry.Stop();
        radioCry.Stop();
        // Flush the short delay line as well as the dry signal.
        doorCry.source.GetComponent<AudioReverbFilter>().enabled=false;
    }
    public void RestoreInfant()
    {
        doorCry.source.GetComponent<AudioReverbFilter>().enabled=true;
    }
    public void Rattle()
    {
        var a=latch.source;
        if(!a.clip || a.isPlaying)return;
        a.volume=.21f;
        a.pitch=.91f;
        a.Play();
    }
    public void Pause(bool value)
    {
        foreach(var p in all)if(p.source){if(value)p.source.Pause();else p.source.UnPause();}
    }
    public void Stop(){foreach(var point in all)point.Stop();age=0;}
    public void Tick(CrySequence story,Vector3 ear,float dt)
    {
        age+=dt;
        var timing=cfg.timing;
        float time=(float)story.data.elapsed;
        bool bath=ParanormalAudio.InsideBathroom(ear);
        float access=bath?1:house.bath.Transmission;
        float direct=access*Mathf.Clamp01(1-Vector3.Distance(ear,wall)/cfg.wallRange);
        float behind=story.Stage==CryStage.Wall?(.21f+.79f*access):0;
        float tail=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(timing.Speech-.57f,timing.Speech+.27f,time));
        sob.Mix(behind*tail*cfg.sobGain,690+940*direct,dt,time-timing.wallDelay,false);
        scratch.Mix(behind*tail*cfg.scratchGain,950+1680*direct,dt,time-timing.Scratch,false);
        wallVoice.Mix(behind*cfg.wallGain,1150+3400*direct,dt,time-timing.Speech,false);

        float distance=Vector3.Distance(ear,entry);
        float through=bath?house.bath.Transmission:ear.x>6.73f?house.office.Transmission:1;
        float clarity=through*Mathf.Exp(-distance*.21f);
        float near=1+Mathf.Sin(age*.91f)*.036f+Mathf.Sin(age*1.34f)*.027f;
        doorVoice.Mix(story.Stage==CryStage.Reply?cfg.replyGain:0,1200+3650*clarity,dt,time-timing.replyDelay,false);
        float first=Mathf.Max(0,story.Exposure-timing.tuneSeconds*.5f);
        float physical=story.Wail*near*cfg.infantGain*(.42f+.58f*through);
        // Start the second source in the same take, a few tens of ms behind the speaker.
        float cursor=radioCry.source.isPlaying?Mathf.Max(0,radioCry.source.time-.036f):first;
        doorCry.Mix(physical,510+2590*clarity,dt,cursor);
        float rf=Mathf.Lerp(house.office.Transmission,1,house.office.Interior);
        radioCry.Mix(story.RadioCry*cfg.speakerGain*rf,670+3500*story.RadioCry,dt,first);
        distortion.distortionLevel=.025f+.098f*story.StaticSurge;
        carrier.Mix(story.StaticSurge*cfg.carrierGain*rf,390+240*story.StaticSurge,dt);
    }
}
