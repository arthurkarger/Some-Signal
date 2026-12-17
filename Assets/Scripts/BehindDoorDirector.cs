using System;
using UnityEngine;

// Subscribe after the Listener has bound the active save. The completion callback
// acquires priority synchronously, before any later director tick can manifest.
[DefaultExecutionOrder(140)]
public sealed partial class BehindDoorDirector : MonoBehaviour
{
    public HousePuzzle house;
    public ListenerActivationGate listener;
    public BoxCollider handle;
    public NurseryDoor nursery;
    public BehindDoorSettings settings;
    public event Action OnEntryAnswered;
    public CryStage Stage=>live?.Stage??CryStage.Locked;
    CrySequence live;
    RadioCampaign campaign;
    BehindDoorSound sound;
    IDisposable lease;
    float checkpoint,cooldown;
    bool subscribed,voltageActive,paused;
    static readonly int Film=Shader.PropertyToID("_EntryFilm"),Finish=Shader.PropertyToID("_EntryFinish");
    internal CrySequence Current
    {
        get
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if(preview!=null)return preview;
            if(house.steam.Sandbox)return null;
#endif
            return live;
        }
    }
    internal bool Accessible
    {
        get
        {
            var seq=Current;
            return isActiveAndEnabled && seq!=null && seq.data.Physical &&
                seq.Stage!=CryStage.Reply && (!seq.data.Unlocked || (seq==live && seq.data.nurserySeconds==0));
        }
    }
    internal bool Reserved=>lease!=null;
    static float Duration(AudioClip clip)=>clip && clip.samples>0?clip.length:0;
    void Start()
    {
        if(!house || !house.sound || !house.steam || !handle || !nursery || !house.circuit)
        {Debug.LogError("BehindDoor scene binding missing",this);enabled=false;return;}
        if(!settings || !settings.Valid)
        {
            Debug.LogWarning("BehindDoor configuration unavailable, using safe timings",this);
            settings=ScriptableObject.CreateInstance<BehindDoorSettings>();
        }
        house.sound.story=this;
        house.steam.OnBathroomPuzzleCompleted+=Completed;
        house.sound.CampaignChanged+=Bind;
        subscribed=true;
        Bind(house.sound.Campaign);
    }
    void Completed()=>Bind(house.sound.Campaign);
    void Bind(RadioCampaign game)
    {
        if(game!=null && game==campaign && live!=null && live.data==game.Cry)return;
        Release();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        preview=null;
#endif
        campaign=game;
        live=game!=null && game.OwnsCry(house.sound.Campaign)?
            new CrySequence(game.Cry,settings.timing):null;
        checkpoint=cooldown=0;
        if(live!=null && isActiveAndEnabled)Enter(live);
    }
    void Enter(CrySequence sequence)
    {
        if(listener && (sequence.data.Reserved || sequence.data.Opening) && lease==null)lease=listener.ReserveStory();
        if(sound==null)sound=new BehindDoorSound(transform,house,settings,handle.bounds.center);
        sound.RestoreInfant();
        nursery.Restore(sequence.data);
        if(sequence.data.Hushed)sound.SilenceInfant();
        Render(sequence,true);
    }
    internal void Noise(ref float white,ref float beat)
    {
        if(!isActiveAndEnabled || live==null || !campaign.InCry)return;
        float strength=campaign.Strength;
        float surge=live.StaticSurge;
        float noise=settings.staticGain*(1-.65f*live.RadioCry-.19f*surge);
        float pulse=1+.034f*Mathf.Sin(live.Exposure*6.1f)+.022f*Mathf.Sin(live.Exposure*11.83f);
        white=Mathf.Lerp(white,noise*pulse,strength);
        beat=Mathf.Lerp(beat,.026f+.13f*surge,strength);
    }
    internal bool TryHandle(Ray ray)
    {
        if(!Accessible || cooldown>0 || !CorridorWalk.InteractionRaycast(ray,HousePuzzle.Reach,QueryTriggerInteraction.Collide,out var hit) || hit.collider!=handle)return false;
        var sequence=Current;
        if(sequence.data.Unlocked)
        {
            if(sequence!=live || !sequence.data.BeginOpening())return false;
            if(listener && lease==null)lease=listener.ReserveStory();
            nursery.Restore(sequence.data);
            Save();
            return true;
        }
        cooldown=.72f;
        sound.Rattle();
        if(sequence.Touch() && sequence==live)Save();
        return true;
    }
    internal bool Opening => live!=null && Current==live && live.data.Opening && isActiveAndEnabled;
    // Driven before ordinary movement and before the planar reflection refresh.
    internal void AdvanceOpening(float dt)
    {
        if(!Opening || AudioListener.pause)return;
        var state=live.data;
        double previous=state.nurserySeconds;
        state.AdvanceOpening(Mathf.Min(.1f,dt));
        bool cracked=previous<EntryMotion.FirstGap && state.Hushed;
        if(cracked)sound.SilenceInfant();
        nursery.Animate(previous,state);
        campaign.MarkCry();
        if(cracked)Save();
        if(state.Open)
        {
            house.Narrative?.Protect(2);
            lease?.Dispose();lease=null;
            Save();
        }
    }
    void Save()
    {
        if(campaign!=house.sound.Campaign || live==null)return;
        campaign.MarkCry();
        house.sound.Checkpoint();
        checkpoint=0;
    }
    void LateUpdate()
    {
        var seq=Current;
        if(campaign!=house.sound.Campaign)return;
        if(seq==null)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if(live!=null && !paused){sound.Pause(true);paused=true;}
#endif
            return;
        }
        if(!Application.isFocused || AudioListener.pause || Time.deltaTime<=0)
        {
            if(!paused){sound.Pause(true);paused=true;}
            return;
        }
        if(paused){sound.Pause(false);paused=false;}
        float dt=Time.deltaTime;
        if(seq.data.Open && seq.data.pool>=1 && !voltageActive &&
            cooldown==0 && house.steam.Deposit<.08f && seq.Ink==0 && seq==live)return;
        cooldown=Mathf.Max(0,cooldown-dt);
        var view=house.steam.view.transform;
        var eye=view.position;
        var radio=house.sound.radio;
        bool tuned=campaign.CryTuned(radio.Powered && radio.Volume>.05f &&
            (radio.Inspecting || house.office.Interior>.5f));
        var toDoor=handle.transform.position-eye;
        bool found=eye.z<2.3f && Mathf.Abs(eye.x)<.93f && Vector3.Dot(view.forward,toDoor.normalized)>.38f;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if(seq==preview)tuned=testTuned;
#endif
        UnityEngine.Profiling.Profiler.BeginSample("Cry.Story");
        try
        {
            var prior=seq.Stage;
            bool pooling=seq.data.Physical && seq.data.pool<1;
            bool advancing=!seq.data.Open || pooling;
            bool changed=seq.Tick(dt,tuned,found,house.steam.Deposit,Duration(settings.wallLine),Duration(settings.doorLine));
            if(seq==live)
            {
                bool durable=prior==CryStage.Wall || prior==CryStage.Reply || (seq.data.Physical && seq.data.pool<1);
                if(durable){campaign.MarkCry();checkpoint+=dt;}
                bool tuning=prior==CryStage.Exposure || prior==CryStage.AwaitingTuning;
                // FM sweeps can cross this channel repeatedly. Dwell is transient.
                if((changed && (!tuning || seq.data.Physical)) || checkpoint>=5 ||
                    (pooling && seq.data.pool>=1))Save();
            }
            if(changed && seq.Stage==CryStage.Completed)
            {
                lease?.Dispose();lease=null;
                if(seq==live)OnEntryAnswered?.Invoke();
            }
            if(advancing || seq.VoltageLoss>0 || voltageActive || changed)
            {
                sound.Tick(seq,eye,dt);
                Render(seq,changed);
            }
        }
        finally {UnityEngine.Profiling.Profiler.EndSample();}
    }
    void Render(CrySequence seq,bool force)
    {
        float amount=seq.VoltageLoss;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if(seq==preview && testVoltage>=0)amount=testVoltage;
#endif
        if(amount>0 || voltageActive)
        {
            voltageActive=amount>0;
            house.circuit.StorySupply(amount,settings,force);
        }
        if(seq.data.Physical)
        {
            Shader.SetGlobalVector(Film,new Vector4(settings.amount,seq.data.pool,settings.poolWidth,settings.poolDepth));
            Shader.SetGlobalVector(Finish,new Vector4(settings.roughness,settings.normalScale,settings.flowSpeed,0));
        }
        else if(force)Shader.SetGlobalVector(Film,Vector4.zero);
    }
    void Release()
    {
        lease?.Dispose();lease=null;
        if(nursery)nursery.Cancel();
        sound?.Stop();paused=false;
        if(voltageActive && house && house.circuit)house.circuit.StorySupply(0,settings,true);
        voltageActive=false;
        Shader.SetGlobalVector(Film,Vector4.zero);
    }
    void OnEnable(){if(subscribed && Current!=null)Enter(Current);}
    void OnDisable()
    {
        if(subscribed && house && house.sound)Save();
        Release();
    }
    void OnDestroy()
    {
        if(!subscribed || !house)return;
        if(house.steam)house.steam.OnBathroomPuzzleCompleted-=Completed;
        if(house.sound){house.sound.CampaignChanged-=Bind;house.sound.story=null;}
    }
}
