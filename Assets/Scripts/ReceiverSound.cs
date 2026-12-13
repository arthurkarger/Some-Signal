using UnityEngine;
using UnityEngine.Audio;

// One point source per layer. Only audible layers run the decoder.
// The cabinet and all its programmes share the dedicated receiver mixer.
public sealed class ReceiverSound : MonoBehaviour
{
    public FmBand band;
    public AudioMixerGroup bus;
    public AudioClip hiss, flutter;
    public AudioSource switchClick;
    public StudyDoor door;
    public AnalogRadio radio;

    sealed class Voice
    {
        readonly AudioSource source;
        readonly AudioLowPassFilter filter;
        float level;
        public bool Audible => level > 0;

        public Voice(ReceiverSound cabinet, AudioClip clip)
        {
            var emitter=new GameObject(clip.name);
            emitter.transform.SetParent(cabinet.transform,false);
            source=emitter.AddComponent<AudioSource>();
            source.outputAudioMixerGroup=cabinet.bus;
            source.playOnAwake=false;
            source.clip=clip;
            source.loop=true;
            source.volume=0;
            source.spatialBlend=1;
            source.dopplerLevel=0;
            source.minDistance=.68f;
            source.maxDistance=14;
            source.spread=28;
            filter=emitter.AddComponent<AudioLowPassFilter>();
            filter.lowpassResonanceQ=1;
        }

        public void Mix(float gain,float cutoff,float fade)
        {
            if (gain<=0 && !Audible) return;
            if (!Audible)
            {
                // Reacquire a broadcast at its current time instead of restarting it.
                var clip=source.clip;
                source.timeSamples=(int)((AudioSettings.dspTime*clip.frequency)%clip.samples);
                filter.cutoffFrequency=cutoff;
                source.Play();
            }
            level=Mathf.Lerp(level,gain,fade);
            if (gain<=0 && level<.0002f) { Stop(); return; }
            source.volume=level;
            filter.cutoffFrequency=Mathf.Lerp(filter.cutoffFrequency,cutoff,fade);
        }

        public void Stop()
        {
            level=source.volume=0;
            source.Stop();
        }
    }

    Voice[] programs;
    Voice staticVoice, beat;
    float lastDb=float.NaN;
    bool running;
    public const string GainParameter="ReceiverGain";

    void Start()
    {
        programs=new Voice[band.stations.Length];
        for (int i=0;i<programs.Length;i++) programs[i]=new Voice(this,band.stations[i].program);
        staticVoice=new Voice(this,hiss);
        beat=new Voice(this,flutter);
    }

    void OnDisable()
    {
        if (programs==null) return;
        foreach (var program in programs) program.Stop();
        staticVoice.Stop();
        beat.Stop();
        running=false;
    }

    public void Click(bool on)
    {
        switchClick.pitch=on?1f:.82f;
        switchClick.Play();
    }

    void LateUpdate()
    {
        bool active=radio.Powered && radio.Volume>0;
        if (!active && !running) return;

        // The volume pot affects the electronics only. The mechanical click
        // remains audible even with the amplifier turned all the way down.
        float db=20f*Mathf.Log10(Mathf.Max(.0001f,radio.Volume*radio.Volume));
        if (db!=lastDb)
        {
            if (!bus.audioMixer.SetFloat(GainParameter,db))
                Debug.LogError("Receiver mixer gain is not exposed",this);
            lastDb=db;
        }

        float fade=1-Mathf.Exp(-Time.unscaledDeltaTime*(active?20:41));
        float pass=door ? Mathf.Lerp(door.Transmission,1,door.Interior) : 1;
        float amplitude=active ? pass : 0;
        float best=0;
        running=false;
        for (int i=0;i<programs.Length;i++)
        {
            var station=band.stations[i];
            float signal=station.Reception(radio.Frequency);
            best=Mathf.Max(best,signal);
            programs[i].Mix(amplitude*station.gain*Mathf.Sqrt(signal),
                Mathf.Lerp(490,Mathf.Lerp(1100,5700,signal),pass),fade);
            running|=programs[i].Audible;
        }
        FmBand.Noise(best,out float white,out float interference);
        staticVoice.Mix(amplitude*white,Mathf.Lerp(520,6100,pass),fade);
        beat.Mix(amplitude*interference,Mathf.Lerp(450,3100,pass),fade);
        running|=staticVoice.Audible || beat.Audible;
    }
}
