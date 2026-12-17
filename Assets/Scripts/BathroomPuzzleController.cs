using UnityEngine;
using Campaign=RadioCampaign;

[DefaultExecutionOrder(110)]
public sealed class BathroomPuzzleController : MonoBehaviour
{
    public enum Stage { Locked, Available, HeatingWater, CondensationBuilding, RevealingMessage,
        FrequencyRevealed, AwaitingTileSequence, FailureEvent, Completed }
    public HousePuzzle house;
    public Camera view;
    public Renderer glass,ceramic;
    public Transform valve,avatar;
    public BoxCollider tap;
    public BoxCollider[] tiles;
    public Material spray;
    public BathroomFailureController penalty=new BathroomFailureController();
    [Range(128,1250)] public int androidQuads=476, desktopQuads=896;
    [Range(.18f,.8f)] public float cooldown=.33f;
    public bool showTallies=true;
    public event System.Action OnBathroomPuzzleCompleted;
    readonly BathroomHumidityController climate=new BathroomHumidityController();
    Campaign game;
    BathroomSound sound;
    BathroomReflectionController reflection;
    ShowerWaterController water;
    Material wall;
    int pressed;
    float wait,flow;
    bool entered;
    readonly float[] pushes=new float[4];
    static readonly int Loss=Shader.PropertyToID("_BathLoss"), Wet=Shader.PropertyToID("_BathWet"),
        Push=Shader.PropertyToID("_BathPush");

    public Stage State
    {
        get
        {
            if(game==null || game.Progress!=Campaign.Step.Unlocked) return Stage.Locked;
            if(game.Complete) return Stage.Completed;
            if(penalty.Active) return Stage.FailureEvent;
            if(game.Heard && game.HasWhisper) return Stage.AwaitingTileSequence;
            if(game.Revealed) return Stage.FrequencyRevealed;
            if(!climate.Running) return Stage.Available;
            if(climate.Seconds<10) return Stage.HeatingWater;
            return climate.Writing>0 && game.HasWhisper?Stage.RevealingMessage:Stage.CondensationBuilding;
        }
    }

    void Start()
    {
        wall=ceramic.material;
        wall.SetFloat("_Tallies",showTallies?1:0);
        sound=new BathroomSound(transform,house.bath);
        reflection=new BathroomReflectionController(view,glass,avatar);
        water=new ShowerWaterController(transform,view,spray,Application.isMobilePlatform?androidQuads:desktopQuads);
        house.sound.CampaignChanged+=Restore;
        Restore(house.sound.Campaign);
    }
    void Restore(Campaign next)
    {
        Clear();
        game=next;
        entered=false;
        if(game!=null)
        {
            game.ForgetAttempt();
            reflection.SetChannel(game.WhisperMHz);
        }
    }
    void Clear()
    {
        climate.Clear();
        penalty.Clear();
        sound?.Stop();
        reflection?.Suspend();
        water?.Tick(0,0,false);
        flow=wait=0; pressed=-1; System.Array.Clear(pushes,0,pushes.Length);
        if(valve) valve.localRotation=Quaternion.identity;
        Shader.SetGlobalFloat(Loss,0);
        Shader.SetGlobalFloat(Wet,0);
        Shader.SetGlobalVector(Push,Vector4.zero);
    }
    void OnDisable() { Clear(); game?.ForgetAttempt(); }
    void OnDestroy()
    {
        if(house && house.sound) house.sound.CampaignChanged-=Restore;
        water?.Dispose(); reflection?.Dispose();
        if(wall) Destroy(wall);
    }

    internal bool ListenerAbsence {get;set;}
    internal float Deposit=>climate.Fog;
    internal bool Flowing => climate.Running;
    bool Inside => ParanormalAudio.InsideBathroom(view.transform.position);
    internal BoxCollider Target(out Ray ray)
    {
        ray=default;
        if(!isActiveAndEnabled || State==Stage.Locked || penalty.Active || !Inside || wait>0) return null;
        ray=new Ray(view.transform.position,view.transform.forward);
        if(!Physics.Raycast(ray,out var hit,HousePuzzle.Reach,Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Collide)) return null;
        if(hit.collider==tap) return tap;
        if(State==Stage.AwaitingTileSequence)
            for(int i=0;i<4;i++) if(hit.collider==tiles[i]) return tiles[i];
        return null;
    }
    internal bool Use(BoxCollider box)
    {
        if(!box || Target(out _)!=box) return false;
        wait=Mathf.Max(.18f,cooldown);
        if(box==tap)
        {
            pressed=-1;
            climate.Toggle();
            sound.Turn(climate.Running);
            if(game==house.sound.Campaign) house.Ear?.Emit(ListenerCue.Shower,tap.bounds.center,.88f,.75f,80,4900);
            if(game==house.sound.Campaign) house.Narrative?.Protect(1.4f);
        }
        else
        {
            pressed=System.Array.IndexOf(tiles,box);
            sound.Click(box.transform.position,pressed);
            Apply(pressed+1);
        }
        return true;
    }
    void SaveProgress()
    {
        if(game==house.sound.Campaign) house.sound.Checkpoint();
    }
    void Apply(int number)
    {
        if(State!=Stage.AwaitingTileSequence) return;
        switch(game.Press(number))
        {
            case Campaign.TileResult.Error:
                penalty.Begin(game.Errors);
                SaveProgress();
                break;
            case Campaign.TileResult.Solved:
                SaveProgress();
                sound.Confirm();
                if(game==house.sound.Campaign) OnBathroomPuzzleCompleted?.Invoke();
                break;
        }
    }

    void LateUpdate()
    {
        if(game==null || State==Stage.Locked || !Application.isFocused || AudioListener.pause) return;
        float dt=Time.deltaTime;
        if(dt<=0) return;
        var eye=view.transform;
        bool inside=Inside;
        if(inside) entered=true;
        if(!entered) return;
        float aperture=house.bath.Aperture;
        float previous=climate.Writing;
        climate.Tick(dt,aperture);
        if(climate.Finished && game.RevealWhisper()) SaveProgress();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if(Sandbox && game.Revealed && !game.Heard)
        {
            var radio=house.sound.radio;
            game.Sample(radio.Frequency,radio.Powered && radio.Volume>.05f,dt);
            if(radio.Inspecting || house.office.Interior>.5f) game.DiscoverWhisper();
        }
#endif
        penalty.Tick(dt);
        flow=Mathf.MoveTowards(flow,climate.Running?1:0,dt*2.35f);
        valve.localRotation=Quaternion.AngleAxis(125*Mathf.SmoothStep(0,1,flow),Vector3.forward);
        wait=Mathf.Max(0,wait-dt);
        float t=1-wait/Mathf.Max(.18f,cooldown);
        if(pressed>=0)
        {
            pushes[pressed]=wait>0?.005f*Mathf.Sin(Mathf.PI*t):0;
            if(wait==0) pressed=-1;
            Shader.SetGlobalVector(Push,new Vector4(pushes[0],pushes[1],pushes[2],pushes[3]));
        }
        Shader.SetGlobalFloat(Loss,penalty.Dimming);
        Shader.SetGlobalFloat(Wet,climate.Wet);
        float written=game.HasWhisper || game.Revealed ? climate.Writing : 0;
        float stroke=written>previous && (written<BathroomHumidityController.TextTime ||
            written>BathroomHumidityController.NumberStart) ? .65f+.32f*Mathf.Sin(19*written):0;
        var chapter=house.entry && house.entry.isActiveAndEnabled?house.entry.Current:null;
        if(chapter!=null && chapter.data.Revealed)
        {
            bool next=chapter.Erase>=1;
            reflection.Inscription(next?chapter.data.MHz:game.WhisperMHz,next,next?1:1-chapter.Erase);
            if(next)written=BathroomHumidityController.NumberStart+chapter.Ink*3.25f;
            stroke=chapter.Writing?.64f+.29f*Mathf.Sin(18*written):0;
        }
        else reflection.Inscription(game.WhisperMHz,false,1);
        sound.Tick(eye,inside,flow,stroke,penalty.Breath,penalty.Near,dt);
        bool nearby=inside || (aperture>.015f && (eye.position-new Vector3(1,1.5f,4.7f)).sqrMagnitude<16);
        UnityEngine.Profiling.Profiler.BeginSample("Steam.WaterAndMirror");
        try
        {
            water.Tick(flow,climate.Steam,nearby);
            reflection.Tick(nearby,climate.Fog,written,penalty.Hidden || ListenerAbsence,Shader.GetGlobalFloat("_RelayRoomPower")*(1-penalty.Dimming),
                aperture,flow>0 || wait>0);
        }
        finally { UnityEngine.Profiling.Profiler.EndSample(); }
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    // A private copy prevents mock data or a forced success from contaminating a real save.
    // Only development players need an on-device control surface. In the Editor use the Inspector.
#if DEVELOPMENT_BUILD && !UNITY_EDITOR
    bool showTests;
    float previewDeposit=.84f;
    void Update()
    {
        if(Input.GetKeyDown(KeyCode.F8) || (Input.touchCount==4 && Input.GetTouch(3).phase==TouchPhase.Began))
            showTests=!showTests;
    }
    void OnGUI()
    {
        if(!showTests) return;
        var matrix=GUI.matrix;
        float scale=Mathf.Clamp(Screen.safeArea.height/450f,1,3);
        GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
        GUILayout.BeginArea(new Rect(Screen.safeArea.x/scale+8,6,410,435),GUI.skin.box);
        GUILayout.Label(Diagnostics);
        previewDeposit=GUILayout.HorizontalSlider(previewDeposit,0,1);
        if(GUILayout.Button("Simulação isolada • reiniciar")) Preview("Reset",previewDeposit);
        if(GUILayout.Button("Vapor e escrita")) Preview("Mist",previewDeposit);
        if(GUILayout.Button("Simular sintonia")) Preview("Test",previewDeposit);
        if(GUILayout.Button("Falha e reflexo")) Preview("Fail",previewDeposit);
        if(GUILayout.Button("Concluir após sintonia")) Preview("Solve",previewDeposit);
        if(GUILayout.Button("Voltar à campanha")) Preview("Live",previewDeposit);
        if(house.entry && GUILayout.Button("The Cry Behind the Door"))
        {showTests=false;house.entry.ToggleDebug();}
        if(GUILayout.Button("Fechar")) showTests=false;
        GUILayout.EndArea();
        GUI.matrix=matrix;
    }
#endif
    public bool Sandbox => game!=null && game!=house.sound.Campaign;
    public string Diagnostics => game==null?"—":$"{State} • {game.WhisperMHz:F1} MHz • {game.Variant} / {game.Combination} • {game.Errors} erros\n"+
        $"{climate.Seconds:F2}s • {climate.Celsius:F1}°C • {climate.RelativeHumidity:F1}% • vapor {climate.Steam:F2} • vidro {climate.Fog:F2}\n"+
        $"{water.Count} quads • RT {reflection.Resolution}px • {reflection.Captures} capturas\n"+JsonUtility.ToJson(game.Data.steam);
    public void Preview(string action,float fog)
    {
        if(house.entry && house.entry.Opening)return;
        if(action=="Live"){ Restore(house.sound.Campaign); return; }
        if(game==null || game.Progress!=Campaign.Step.Unlocked) return;
        if(!Sandbox)
        {
            var copy=Campaign.Restore(house.sound.band.stations,JsonUtility.FromJson<Campaign.Snapshot>(JsonUtility.ToJson(game.Data)));
            copy.IsolateRehearsal();
            copy.BindWhisper(copy.Combination==0?"__preview":copy.Variant,copy.Combination==0?3142:copy.Combination);
            Restore(copy);
        }
        entered=true;
        switch(action)
        {
            case "Mist":climate.Preview(fog);break;
            case "Test":game.RevealWhisper();game.Sample(game.WhisperMHz,true,.01f);game.DiscoverWhisper();break;
            case "Fail":
                if(!penalty.Active && !game.Complete)
                {
                    game.ForgetAttempt();
                    if(game.Heard) Apply(game.Combination/1000%4+1);
                    else penalty.Begin(game.Errors+1);
                }
                break;
            case "Reset":game.ResetWhisper();Clear();break;
            case "Solve":
                game.ForgetAttempt();
                for(int d=1000;d>0;d/=10) Apply(game.Combination/d%10);
                break;
        }
    }
#endif
}
