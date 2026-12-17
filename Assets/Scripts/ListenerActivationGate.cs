using UnityEngine;

[DefaultExecutionOrder(130)]
public sealed partial class ListenerActivationGate : MonoBehaviour
{
    public HousePuzzle house;
    public ListenerSettings settings;
    RadioCampaign game;
    ListenerTuning tuning;
    bool bound;
    public ListenerPhase Phase => game?.Listener?.phase ?? ListenerPhase.Dormant;
    void Start()
    {
        if(!house || !house.steam || !house.sound || !settings || settings.tuning==null)
        { Debug.LogError("Incomplete Listener bindings",this); enabled=false; return; }
        tuning=settings.tuning;
        house.steam.OnBathroomPuzzleCompleted+=Completed;
        house.sound.CampaignChanged+=Bind;
        bound=true;
        Bind(house.sound.Campaign);
    }
    void Completed() => Bind(house.sound.Campaign);
    void Bind(RadioCampaign next)
    {
        if(next!=null && next==game && next.OwnsListener(house.sound.Campaign)) return;
        Shutdown();
        game=next!=null && next.OwnsListener(house.sound.Campaign)?next:null;
        enabled=game!=null;
        if(game!=null) house.Spirit?.Reset();
    }
    partial void Observe(float dt);
    partial void Anomaly();
    partial void Interrupt();
    partial void Shutdown();
    void LateUpdate()
    {
        if(game==null || !game.OwnsListener(house.sound.Campaign)) { Bind(null); return; }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if(house.steam.Sandbox) { Interrupt();return; }
#endif
        float dt=Time.deltaTime;
        if(!Application.isFocused || AudioListener.pause || dt<=0){Interrupt();return;}
        if(anomalyTime>0){anomalyTime-=dt;world.Tick(dt);}
        if(Phase==ListenerPhase.Observing) {Observe(dt);return;}
        game.ChangedListener();
        if(!game.Listener.Advance(dt,tuning)) return;
        house.sound.Checkpoint();
        if(Phase==ListenerPhase.Anomaly) Anomaly();
    }
    void OnDisable()=>Interrupt();
    void OnDestroy()
    {
        if(bound && house)
        {
            if(house.steam) house.steam.OnBathroomPuzzleCompleted-=Completed;
            if(house.sound) house.sound.CampaignChanged-=Bind;
        }
        Shutdown();
    }
}
