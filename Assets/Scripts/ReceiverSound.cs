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
    bool running,wasActive;
    AudioSource progressSound;
    public event System.Action<RadioCampaign> CampaignChanged;
    public const string GainParameter="ReceiverGain";

    public RadioCampaign Campaign { get; private set; }

    // Only a real, tuned programme qualifies; a missing clip or silent dial does not.
    public bool NarrativePlaying
    {
        get
        {
            if (paused || !Application.isFocused || AudioListener.pause || !radio ||
                !radio.Powered || radio.Volume<=.05f || Campaign==null || programs==null) return false;
            int i=Campaign.Receiving;
            return i>=0 && i<programs.Length && programs[i]!=null && programs[i].Audible &&
                Campaign.Station(i).id==RadioCampaign.PictureStation && Campaign.Strength>=.78f;
        }
    }
    RadioCampaignStore store;
    float pendingSeconds;
    bool paused;
    const float CheckpointSeconds=20;

    void Start()
    {
        store=new RadioCampaignStore(Application.persistentDataPath);
        try
        {
            Campaign=store.Open(band.stations);
            if (store.Recovered || Campaign.Dirty) Checkpoint();
        }
        catch (System.Exception e)
        {
            // Preserve both originals on incompatible saves or storage errors.
            // Playback remains available, but this session cannot overwrite them.
            Debug.LogError("Cannot open FM campaign. Using a temporary band. "+e.Message,this);
            store=null;
            Campaign=RadioCampaign.Create(band.stations,System.Guid.NewGuid());
        }
        programs=new Voice[band.stations.Length];
        var cue=Resources.Load<AudioClip>("Audio/CanvasProgress");
        if (cue)
        {
            progressSound=gameObject.AddComponent<AudioSource>();
            progressSound.clip=cue;
            progressSound.playOnAwake=false;
            progressSound.volume=.32f;
            progressSound.spatialBlend=1;
            progressSound.dopplerLevel=0;
            progressSound.minDistance=.85f;
            progressSound.maxDistance=12;
        }
        for (int i=0;i<programs.Length;i++)
        {
            var station=band.stations[i];
            var clip=station.program;
            if (station.id==RadioCampaign.PictureStation && !clip)
                clip=Resources.Load<AudioClip>("Audio/CanvasSong");
            if (clip) programs[i]=new Voice(this,clip);
        }
        staticVoice=new Voice(this,hiss);
        beat=new Voice(this,flutter);
    }

    // Only the explicit start of a new campaign may replace a saved seed.
    // A scene reload, respawn or receiver power cycle uses the current plan.
    public void BeginNewCampaign()
    {
        if (store==null) throw new System.InvalidOperationException("FM campaign storage unavailable");
        var next=store.NewCampaign(band.stations);
        Campaign.Sample(radio.Frequency,false,0);
        Campaign=next;
        CampaignChanged?.Invoke(next);
        pendingSeconds=0;
    }

    public void Checkpoint()
    {
        pendingSeconds=0;
        if (store==null || Campaign==null || (!Campaign.Dirty && !store.Recovered)) return;
        try { store.Save(Campaign); }
        catch (System.Exception e) { Debug.LogWarning("FM checkpoint deferred. "+e.Message,this); }
    }

    void OnApplicationPause(bool value)
    {
        paused=value;
        if(value) Interrupt();
    }
    void OnApplicationFocus(bool focused) { if (!focused) Interrupt(); }
    void OnApplicationQuit() => Checkpoint();

    void Interrupt()
    {
        Campaign?.Sample(0,false,0);
        Checkpoint();
    }

    void OnDisable()
    {
        if (Campaign!=null) Campaign.Sample(0,false,0);
        Checkpoint();
        if (programs==null) return;
        foreach (var program in programs) program?.Stop();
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
        if (!active && !running && !wasActive) return;
        bool turnedOff=wasActive && !active;
        wasActive=active;
        float dt=paused || !Application.isFocused || AudioListener.pause ? 0 : Time.deltaTime;
        if (Campaign.Sample(radio.Frequency,active,dt))
        {
            Checkpoint();
            if (progressSound) progressSound.Play();
        }
        if (turnedOff) Checkpoint();
        if (active && Campaign.Dirty)
        {
            pendingSeconds+=dt;
            if (pendingSeconds>=CheckpointSeconds) Checkpoint();
        }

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
        float best=Campaign.Strength;
        running=false;
        for (int i=0;i<programs.Length;i++)
        {
            if (programs[i]==null) continue;
            var station=band.stations[i];
            float signal=Campaign.Receiving==i ? best : 0;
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
