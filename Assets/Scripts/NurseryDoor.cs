using UnityEngine;

// The handle trigger is fixed at the initial reach point. Its visual mesh,
// the back of the door, the audio sources and the solid slab all travel together.
public sealed class NurseryDoor : MonoBehaviour
{
    public Transform leaf, spindle;
    public GameObject room, seal;
    public BoxCollider slab, handle;
    public OcclusionPortal portal;
    public AudioSource latch, pin, wood;
    public CorridorWalk walk;
    public RelayOptics optics;
    static readonly int Swing=Shader.PropertyToID("_EntrySwing");
    bool paused;

    internal void Restore(CrySave state)
    {
        Cancel();
        Pose(state.nurserySeconds);
        if(state.Opening)
        {
            walk.BeginEntry();
            walk.FrameEntry(state.nurserySeconds);
            if(state.Hushed)PlayWood(state.nurserySeconds);
        }
    }
    void Pose(double t)
    {
        float angle=EntryMotion.Angle(t);
        bool visible=t>=EntryMotion.FirstGap;
        if(room.activeSelf!=visible)room.SetActive(visible);
        if(seal.activeSelf==visible)seal.SetActive(!visible);
        portal.open=visible;
        handle.enabled=t==0;
        spindle.localRotation=Quaternion.Euler(0,0,-29*(EntryMotion.Ease(t,3.32,3.9)-EntryMotion.Ease(t,4.68,5.45)));
        leaf.localRotation=Quaternion.Euler(0,-angle,0);
        float radians=angle*Mathf.Deg2Rad;
        Shader.SetGlobalVector(Swing,new Vector4(leaf.position.x,leaf.position.z,Mathf.Cos(radians),Mathf.Sin(radians)));
        optics.InvalidateReflection();
    }
    void PlayWood(double t)
    {
        float cursor=(float)(t-EntryMotion.FirstGap)*wood.pitch;
        if(cursor<0 || cursor>=wood.clip.length)return;
        wood.time=cursor;
        wood.Play();
    }
    internal void Animate(double previous,CrySave state)
    {
        double t=state.nurserySeconds;
        if(previous<3.78 && t>=3.78)latch.Play();
        if(previous<EntryMotion.FirstGap && state.Hushed)PlayWood(t);
        if(previous<5.79 && t>=5.79){pin.pitch=.76f;pin.Play();}
        if(previous<7.88 && t>=7.88){pin.pitch=.59f;pin.Play();}
        Pose(t);
        walk.FrameEntry(t);
        if(state.Open)walk.EndEntry();
    }
    void Update()
    {
        if(!walk || !walk.InEntry)return;
        bool hold=!Application.isFocused || AudioListener.pause || Time.deltaTime<=0;
        if(hold==paused)return;
        paused=hold;
        if(hold){latch.Pause();pin.Pause();wood.Pause();}
        else {latch.UnPause();pin.UnPause();wood.UnPause();}
    }
    internal void Cancel()
    {
        if(walk && walk.InEntry)walk.EndEntry();
        if(latch)latch.Stop();
        if(pin)pin.Stop();
        if(wood)wood.Stop();
        paused=false;
        if(leaf && room && seal && handle && optics && portal && spindle)Pose(0);
    }
}
