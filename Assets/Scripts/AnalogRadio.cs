using UnityEngine;

// The RX-47 owns the camera only during inspection. It never moves the player,
// changes the projection, or stops broadcasting when the listener walks away.
public sealed class AnalogRadio : MonoBehaviour
{
    public const int ControlLayer=28;
    public const float Reach=1.72f;
    public const float FaceWidth=.422f;
    public const float StartMHz=100.8f;
    public const float StartVolume=.64f;
    public BoxCollider receiver, power, volume, tuning;
    public Transform needle;
    public Renderer glass;
    public ReceiverSound sound;
    public bool Powered { get; private set; }
    public float Frequency { get; private set; }=StartMHz;
    public float Volume { get; private set; }=StartVolume;
    public bool Inspecting { get; private set; }
    public bool Ready => Inspecting && !leaving && progress>=1;

    const int NoPointer=int.MinValue;
    const int Mouse=-1;
    const float Seconds=.62f;
    static readonly int Lamp=Shader.PropertyToID("_Lamp");
    MaterialPropertyBlock brightness;
    Camera lens;
    Vector3 startPosition;
    Quaternion startRotation;
    float progress, light, lever;
    bool leaving;
    int pointer=NoPointer;
    enum Control { None, Power, Volume, Tuning, Back }
    Control control;
    Vector2 last, origin;
    bool vertical, axisChosen;

    void Start() => PositionControls();

    void Update()
    {
        float target=Powered?1:0;
        if (lever==target && light==target) return;
        lever=Mathf.MoveTowards(lever,target,Time.deltaTime*9);
        light=Mathf.MoveTowards(light,target,Time.deltaTime*(Powered?5:7));
        PositionControls();
    }

    void PositionControls()
    {
        power.transform.localRotation=Quaternion.Euler(0,0,Mathf.Lerp(45,-45,Mathf.SmoothStep(0,1,lever)));
        volume.transform.localRotation=Quaternion.Euler(0,0,135-270*Volume);
        float t=FmBand.Position(Frequency);
        tuning.transform.localRotation=Quaternion.Euler(0,0,125-1080*t);
        // The end ticks lie 96 printer pixels inside each edge of the glass.
        needle.localPosition=Vector3.right*((t-.5f)*FaceWidth*1856f/2048f);
        if (brightness==null) brightness=new MaterialPropertyBlock();
        brightness.SetFloat(Lamp,Mathf.SmoothStep(0,1,light));
        glass.SetPropertyBlock(brightness);
    }

    public bool InReach(Camera camera, out Vector3 point)
    {
        Vector3 anchor=receiver.bounds.center;
        point=default;
        Vector3 eye=camera.transform.position;
        Vector3 v=anchor-eye;
        if (v.z<.14f || v.sqrMagnitude>Reach*Reach || Mathf.Abs(v.x)>1.15f) return false;
        point=camera.WorldToViewportPoint(anchor);
        if (point.z<=0 || Mathf.Abs(point.x-.5f)>.28f || Mathf.Abs(point.y-.5f)>.39f) return false;
        if (!Physics.Raycast(eye,v,out var hit,Reach,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Collide)
            || hit.collider!=receiver) return false;
        point=camera.ViewportToScreenPoint(point);
        return true;
    }

    public Vector3 Seat(Camera camera)
    {
        float halfHeight=Mathf.Max(.241f,.455f/camera.aspect);
        float depth=halfHeight/Mathf.Tan(.5f*camera.fieldOfView*Mathf.Deg2Rad)+.043f;
        return transform.position-Vector3.forward*depth;
    }

    public bool Begin(Camera camera)
    {
        if (Inspecting || !InReach(camera,out _)) return false;
        lens=camera;
        startPosition=lens.transform.position;
        startRotation=lens.transform.rotation;
        Inspecting=true;
        leaving=false;
        progress=0;
        Release();
        return true;
    }

    public void AdvanceFocus(float dt)
    {
        if (!Inspecting) return;
        progress=Mathf.MoveTowards(progress,leaving?0:1,dt/Seconds);
        float t=Mathf.SmoothStep(0,1,progress);
        lens.transform.SetPositionAndRotation(Vector3.Lerp(startPosition,Seat(lens),t),
            Quaternion.Slerp(startRotation,transform.rotation,t));
        if (leaving && progress<=0) Inspecting=false;
    }

    public void Leave()
    {
        leaving=true;
        Release();
    }

    public void Cancel()
    {
        if (!Inspecting) return;
        Leave();
        AdvanceFocus(Seconds);
    }

    public Rect BackRect
    {
        get
        {
            var area=Screen.safeArea;
            float size=Mathf.Max(52,area.height*.103f);
            return new Rect(area.xMax-1.28f*size,area.yMin+.24f*size,size,size);
        }
    }

    Control Pick(Vector2 pixel)
    {
        if (BackRect.Contains(pixel)) return Control.Back;
        if (!Physics.Raycast(lens.ScreenPointToRay(pixel),out var hit,2f,1<<ControlLayer,
                             QueryTriggerInteraction.Collide)) return Control.None;
        if (hit.collider==power) return Control.Power;
        if (hit.collider==volume) return Control.Volume;
        return hit.collider==tuning?Control.Tuning:Control.None;
    }

    void Release()
    {
        pointer=NoPointer;
        control=Control.None;
        axisChosen=false;
    }

    // A drag remains attached to its originating knob and finger, even when
    // crossing a neighbour. Choose the dominant axis once, not every frame.
    public void Feed(int id,TouchPhase phase,Vector2 pixel)
    {
        if (!Ready) return;
        if (phase==TouchPhase.Began && pointer==NoPointer)
        {
            control=Pick(pixel);
            if (control==Control.None) return;
            pointer=id;
            origin=last=pixel;
            return;
        }
        if (pointer!=id) return;
        if (phase==TouchPhase.Canceled) { Release(); return; }
        if (phase==TouchPhase.Stationary) return;

        Vector2 total=pixel-origin;
        float height=Mathf.Max(1,lens.pixelHeight);
        if (control==Control.Power || control==Control.Back)
        {
            if (total.sqrMagnitude>height*height*.0025f) { Release(); return; }
            if (phase!=TouchPhase.Ended) return;
            if (control==Control.Back) Leave();
            else
            {
                Powered=!Powered;
                if (Application.isPlaying) sound.Click(Powered);
            }
        }
        else
        {
            if (!axisChosen && total.sqrMagnitude>height*height*.00002f)
            {
                vertical=Mathf.Abs(total.y)>Mathf.Abs(total.x);
                axisChosen=true;
            }
            if (axisChosen)
            {
                float amount=vertical?pixel.y-last.y:pixel.x-last.x;
                Adjust(control,amount/height);
                last=pixel;
            }
        }
        if (phase==TouchPhase.Ended) Release();
    }

    void Adjust(Control selected,float amount)
    {
        if (selected==Control.Volume) Volume=Mathf.Clamp01(Volume+amount*2.2f);
        else if (selected==Control.Tuning)
            Frequency=Mathf.Clamp(Frequency+amount*14f,FmBand.Low,FmBand.High);
        PositionControls();
    }

    public void Scroll(Vector2 pixel,float notches)
    {
        if (!Ready || pointer!=NoPointer) return;
        if (Pick(pixel)==Control.Volume) Adjust(Control.Volume,notches*.05f/2.2f);
        else
        {
            Frequency=Mathf.Clamp((Mathf.Round(Frequency*10)+notches)*.1f,FmBand.Low,FmBand.High);
            PositionControls();
        }
    }

    public void ReadInput(bool mobile)
    {
        if (Input.GetKeyDown(KeyCode.Escape) || (!mobile &&
            (Input.GetKeyDown(KeyCode.E) || Input.GetMouseButtonDown(1)))) { Leave(); return; }
        if (!Ready) return;
        if (mobile)
        {
            bool seen=false;
            for (int i=0;i<Input.touchCount;i++)
            {
                var touch=Input.GetTouch(i);
                Feed(touch.fingerId,touch.phase,touch.position);
                if (touch.fingerId==pointer) seen=true;
            }
            if (!seen) Release();
            return;
        }
        Vector2 pixel=Input.mousePosition;
        if (Input.GetMouseButtonDown(0)) Feed(Mouse,TouchPhase.Began,pixel);
        if (Input.GetMouseButtonUp(0)) Feed(Mouse,TouchPhase.Ended,pixel);
        else if (Input.GetMouseButton(0)) Feed(Mouse,TouchPhase.Moved,pixel);
        else Release();
        float scroll=Input.mouseScrollDelta.y;
        if (scroll!=0) Scroll(pixel,Mathf.Sign(scroll));
    }

    // One small unboxed return chevron, drawn in the safe area.
    public void DrawBack()
    {
        if (!Ready) return;
        Rect rect=BackRect;
        var center=new Vector2(rect.center.x,Screen.height-rect.center.y);
        var old=GUI.matrix;
        Color color=GUI.color;
        float w=rect.width*.27f;
        for (int i=-1;i<=1;i+=2)
        {
            GUIUtility.RotateAroundPivot(i*43,center);
            GUI.color=new Color(0,0,0,.65f);
            GUI.DrawTexture(new Rect(center.x-1,center.y-2,w+2,5),Texture2D.whiteTexture);
            GUI.color=Color.white;
            GUI.DrawTexture(new Rect(center.x-1,center.y-1,w,2),Texture2D.whiteTexture);
            GUI.matrix=old;
        }
        GUI.color=color;
    }

#if UNITY_EDITOR
    public void Preview(bool on,float mhz,float gain)
    {
        Powered=on;
        lever=light=on?1:0;
        Frequency=mhz;
        Volume=gain;
        PositionControls();
    }
#endif
}
