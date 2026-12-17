using UnityEngine;

// Reuses the cabinet mixer, room transmission and RF envelope. No free-running
// broadcast clock here: the first number must be recoverable by retuning.
internal sealed class BathroomWhisperTransmission
{
    readonly ReceiverSound receiver;
    readonly AudioSource voice,hum,water,knock;
    readonly AudioLowPassFilter filter;
    readonly AudioDistortionFilter saturation;
    BathroomTransmissionVariant variant;
    float elapsed;
    int taps;
    bool playing;

    internal BathroomWhisperTransmission(ReceiverSound receiver)
    {
        this.receiver=receiver;
        var point=new GameObject("Whisper • RX-47");
        point.transform.SetParent(receiver.transform,false);
        voice=Layer(point);
        hum=Layer(point);
        water=Layer(point);
        knock=Layer(point);
        water.clip=Resources.Load<AudioClip>("Audio/Steam/Drain");
        knock.clip=Resources.Load<AudioClip>("Audio/Steam/Knock");
        filter=point.AddComponent<AudioLowPassFilter>();
        filter.lowpassResonanceQ=1;
        saturation=point.AddComponent<AudioDistortionFilter>();
    }

    AudioSource Layer(GameObject point)
    {
        var a=point.AddComponent<AudioSource>();
        a.outputAudioMixerGroup=receiver.bus;
        a.playOnAwake=false;
        a.spatialBlend=1;
        a.minDistance=.68f;
        a.maxDistance=14;
        a.dopplerLevel=0;
        return a;
    }

    internal void Bind(RadioCampaign game)
    {
        Stop();
        variant=game.Recording;
        voice.clip=variant ? variant.voice : null;
        hum.clip=variant ? variant.humming : null;
        if(!variant) return;
        voice.clip.LoadAudioData();
        saturation.distortionLevel=variant.distortion;
    }

    internal void Stop()
    {
        if(!playing) return;
        voice.Stop(); hum.Stop(); water.Stop(); knock.Stop();
        playing=false;
    }

    internal void Mix(float dt,float pass,float strength,float fade)
    {
        if(!variant || dt<=0 || strength<=0) { Stop(); return; }
        float level=pass*Mathf.Sqrt(strength);
        filter.cutoffFrequency=Mathf.Lerp(490,Mathf.Lerp(1100,variant.bandwidth,strength),pass);
        if(!playing)
        {
            playing=true;
            elapsed=0;
            taps=0;
            voice.volume=hum.volume=water.volume=knock.volume=0;
            hum.loop=water.loop=true;
            if(hum.clip) hum.Play();
            water.Play();
            voice.PlayDelayed(variant.leadIn);
        }
        float end=variant.leadIn+voice.clip.length;
        bool speaking=elapsed>=variant.leadIn-.15f && elapsed<end;
        voice.volume=Mathf.Lerp(voice.volume,level*variant.gain,fade);
        hum.volume=Mathf.Lerp(hum.volume,level*(speaking?.085f:.2f)*(1+.12f*Mathf.Sin(elapsed*1.6f)),fade);
        water.volume=Mathf.Lerp(water.volume,level*.10f,fade);
        knock.volume=level*(speaking?.04f:.11f);
        elapsed+=dt;
        if(taps<3 && elapsed>=(taps==0?.54f:taps==1?end+.21f:end+1.59f))
        {
            knock.pitch=taps==1?.79f:.94f;
            knock.Play();
            taps++;
        }
        if(elapsed>=end+variant.repeatPause)
        {
            elapsed=0;
            taps=0;
            voice.PlayDelayed(variant.leadIn);
        }
    }
}
