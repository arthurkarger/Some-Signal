using UnityEngine;
using Step=RadioCampaign.Step;

// Connects the FM campaign to the scene. No search, polling or input loop.
[DefaultExecutionOrder(20)]
public sealed class HousePuzzle : MonoBehaviour
{
    public HangingPicture[] pictures;
    public StudyDoor office,bath;
    public ReceiverSound sound;
    public RelayCircuit circuit;
    public BoxCollider key;
    public Renderer brass;
    HangingPicture chosen;
    RadioCampaign game;
    RelayOptics optics;
    float lastOffice,lastBath;
    bool dropping;
    ParanormalAudio paranormal;
    public BathroomPuzzleController steam;
    public BehindDoorDirector entry;
    public GameObject spiritModel;
    PeripheralSpirit spirit;
    internal PeripheralSpirit Spirit => spirit;
    internal ListenerPerception Ear {get;set;}
    internal ListenerNarrative Narrative {get;set;}

    void LateUpdate()
    {
        if (paranormal!=null && !(game?.Cry?.Reserved??false)) paranormal.Tick(game);
        if(game==null || !game.Complete) spirit?.Tick(game);
        if (!dropping && lastOffice==office.Aperture && lastBath==bath.Aperture) return;
        lastOffice=office.Aperture;
        lastBath=bath.Aperture;
        if (dropping && chosen.body.IsSleeping()) dropping=false;
        optics.InvalidateReflection();
    }
    public const float Reach=1.8f;

    void Start()
    {
        optics=circuit.GetComponent<RelayOptics>();
        sound.CampaignChanged+=Restore;
        Restore(sound.Campaign);
        paranormal=new ParanormalAudio(this);
        var walk=GetComponent<CorridorWalk>();
        if (walk && walk.view) spirit=new PeripheralSpirit(this,walk,spiritModel);
    }

    void OnDestroy()
    {
        if (sound) sound.CampaignChanged-=Restore;
        paranormal?.Dispose();
        spirit?.Dispose();
    }

    public void Restore(RadioCampaign campaign)
    {
        game=campaign;
        paranormal?.Reset();
        spirit?.Reset();
        dropping=false;
        if (optics) optics.InvalidateReflection();
        foreach (var picture in pictures)
        {
            picture.Hang(office.player);
            if (picture.id==game.Picture) chosen=picture;
        }
        var normal=chosen.orientation*Vector3.forward;
        key.transform.SetPositionAndRotation(chosen.mount-normal*.019f,chosen.orientation);
        key.gameObject.SetActive(game.Progress==Step.Fallen);
        if (game.Progress>=Step.Fallen) chosen.Drop(true,circuit,brass);
        office.Restore(game.OfficeOpen);
        bath.locked=game.Progress<Step.Collected;
        bath.Restore(game.BathOpen);
        Physics.SyncTransforms();
    }

    public BoxCollider Available
    {
        get
        {
            if (game==null) return null;
            switch (game.Progress)
            {
                case Step.Released: return chosen.box;
                case Step.Fallen: return key;
                case Step.Collected:
                case Step.Unlocked: return bath.knob;
                default: return null;
            }
        }
    }

    public bool Use(BoxCollider target,Ray ray)
    {
        if (!target || game==null) return false;
        if (entry && target==entry.handle)return entry.TryHandle(ray);
        if (steam && target!=office.knob && target!=bath.knob && game.Progress==Step.Unlocked) return steam.Use(target);
        if (target==office.knob || target==bath.knob)
        {
            var door=target==office.knob?office:bath;
            if (!door.Interact(ray)) return false;
            game.RecordDoors(office.OpenTarget,bath.OpenTarget);
            Ear?.Emit(ListenerCue.Door,target.bounds.center,.84f,.75f,80,2800);
            Narrative?.Protect(1.45f);
        }
        else
        {
            if (target!=Available || !Physics.Raycast(ray,out var hit,Reach,
                Physics.DefaultRaycastLayers,target==key ? QueryTriggerInteraction.Collide : QueryTriggerInteraction.Ignore) || hit.collider!=target) return false;
            if (target==chosen.box && game.Detach(chosen.id))
            {
                chosen.Drop(false,circuit,brass);
                dropping=true;
                key.gameObject.SetActive(true);
            }
            else if (target==key && game.Collect())
            {
                key.gameObject.SetActive(false);
                bath.locked=false;
            }
            else return false;
        }
        sound.Checkpoint();
        return true;
    }
}
