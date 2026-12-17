using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public sealed partial class CorridorWalk : MonoBehaviour
{
    public Transform view;
    public StudyDoor study;
    public AnalogRadio receiver;
    public HousePuzzle puzzle;
    BoxCollider pressedTarget;
    int interactionId=-1;
    Vector2 interactionStart;
    float interactionTime;
    bool interactionTap;
    Texture2D doorPcIcon, doorTouchIcon;
    Rect promptRect;
    float promptAlpha;
    bool promptVisible;
    public float speed=1.60f, mouseSensitivity=2.1f;
    [Range(60,240)] public float touchSensitivity=150f;
    [Range(0,.3f)] public float joystickDeadZone=.10f;
    CharacterController body;
    readonly WalkMotion motion = new WalkMotion();
    float yaw, pitch, vertical;
    Vector3 eyeAnchor, capCenter;
    float eyeRadius;
    Camera lens;
    int screenWidth, screenHeight;
    bool suspended;
    int moveId=-1, lookId=-1;
    Vector2 moveOrigin;
    const float FpsInterval = .5f;
    int fpsFrames;
    float fpsElapsed;
    string fpsLabel = "-- FPS";
    GUIStyle fpsStyle;
    // Both recordings have about 135 ms before the first strong transient.
    const float StepLeadIn = .12f;
    AudioSource stepSource;
    AudioSource ambienceSource, windowSource;
    AudioLowPassFilter windowFilter;
    bool ambiencePaused;
    const float WindowNear = .85f, WindowFar = 4.5f;
    const float InteriorVolume = .45f, WindowVolume = 1f;
    AudioClip[] stepClips;
    void Awake() => Bind();

    void Bind()
    {
        body = GetComponent<CharacterController>();
        yaw = transform.eulerAngles.y;
        eyeAnchor = view.localPosition;
        lens = view.GetComponent<Camera>();
        capCenter = body.center + Vector3.up * (body.height * .5f - body.radius);
        FitLens();
    }

    void FitLens()
    {
        screenWidth = Screen.width;
        screenHeight = Screen.height;
        // Keep the complete near rectangle inside the swept upper capsule.
        // This works at every pitch and roll, without casting rays each frame.
        float halfHeight = lens.nearClipPlane * Mathf.Tan(.5f * lens.fieldOfView * Mathf.Deg2Rad);
        float nearRadius = Mathf.Sqrt(lens.nearClipPlane * lens.nearClipPlane +
                                       halfHeight * halfHeight * (1f + lens.aspect * lens.aspect));
        eyeRadius = Mathf.Max(0f, body.radius - body.skinWidth - nearRadius - .002f);
    }

    void Start(){
        Application.targetFrameRate=60;
        SignalMainMenu.ApplySettings(this);
        StartAmbience();
        doorPcIcon=Resources.Load<Texture2D>("UI/DoorPC");
        doorTouchIcon=Resources.Load<Texture2D>("UI/DoorTouch");
        stepClips = new[] { Resources.Load<AudioClip>("Audio/StepWood1"), Resources.Load<AudioClip>("Audio/StepWood2") };
        stepSource = gameObject.AddComponent<AudioSource>();
        stepSource.playOnAwake = false;
        stepSource.loop = false;
        stepSource.spatialBlend = 0f;
        stepSource.volume = .75f;
        if(!Application.isMobilePlatform) Lock(true);
        else Input.multiTouchEnabled=true;
    }
    void StartAmbience(){
        // The new indoor recording is global; the previous recording belongs to the window only.
        AudioClip interior=Resources.Load<AudioClip>("Audio/InteriorAmbience");
        if(interior){
            ambienceSource=gameObject.AddComponent<AudioSource>();
            ConfigureLoop(ambienceSource,interior,0f,InteriorVolume);
        }else Debug.LogWarning("Missing Audio/InteriorAmbience clip.");
        AudioClip exterior=Resources.Load<AudioClip>("Audio/CorridorAmbience");
        if(!exterior){Debug.LogWarning("Missing Audio/CorridorAmbience window clip.");return;}
        var emitter=new GameObject("Window ambience (localized)");
        // Interior-facing side of the verified Window_Bay mesh in the relay house.
        emitter.transform.position=new Vector3(0f,1.595f,9.05f);
        var pane=GameObject.Find("Window_Bay_Night");
        if(pane){
            var mesh=pane.GetComponent<Renderer>();
            if(mesh)emitter.transform.position=mesh.bounds.center+Vector3.back*.46f;
        }
        windowSource=emitter.AddComponent<AudioSource>();
        windowSource.rolloffMode=AudioRolloffMode.Custom;
        windowSource.minDistance=WindowNear;
        windowSource.maxDistance=WindowFar;
        // Distance envelope is calculated once below; do not attenuate it twice.
        windowSource.SetCustomCurve(AudioSourceCurveType.CustomRolloff,AnimationCurve.Linear(0f,1f,1f,1f));
        windowSource.dopplerLevel=0f;
        windowSource.spread=55f;
        windowFilter=emitter.AddComponent<AudioLowPassFilter>();
        windowFilter.cutoffFrequency=650f;
        windowFilter.lowpassResonanceQ=1f;
        ConfigureLoop(windowSource,exterior,1f,0f);
    }
    void ConfigureLoop(AudioSource source,AudioClip clip,float spatial,float volume){
        source.clip=clip;
        source.playOnAwake=false;
        source.loop=true;
        source.spatialBlend=spatial;
        source.volume=volume;
        if(!ambiencePaused)source.Play();
    }
    void UpdateAmbience(){
        if(!windowSource || ambiencePaused)return;
        Vector3 listener=view?view.position:transform.position;
        float inside = study ? study.Interior : 0;
        if (ambienceSource) ambienceSource.volume = InteriorVolume * Mathf.Lerp(1,.54f,inside);
        float distance=Vector3.Distance(listener,windowSource.transform.position);
        float proximity=1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(WindowNear,WindowFar,distance));
        if (study) proximity *= Mathf.Lerp(1,study.Transmission,inside);
        float fade=1f-Mathf.Exp(-Time.unscaledDeltaTime/ .35f);
        windowSource.volume=Mathf.Lerp(windowSource.volume,WindowVolume*proximity,fade);
        if(proximity==0f && windowSource.volume<.0001f)windowSource.volume=0f;
        if(windowFilter){
            float cutoff=Mathf.Lerp(650f,6500f,proximity);
            windowFilter.cutoffFrequency=Mathf.Lerp(windowFilter.cutoffFrequency,cutoff,fade);
        }
    }
    void OnEnable(){
        if(ambiencePaused)return;
        if(ambienceSource)ambienceSource.Play();
        if(windowSource)windowSource.Play();
    }
    void Lock(bool value){Cursor.lockState=value?CursorLockMode.Locked:CursorLockMode.None;Cursor.visible=!value;}
    void OnDisable(){
        if(!Application.isMobilePlatform)Lock(false);
        Suspend();
        if(ambienceSource)ambienceSource.Stop();
        if(windowSource){windowSource.Stop();windowSource.volume=0f;}
    }
    void OnDestroy(){if(windowSource)Destroy(windowSource.gameObject);}
    void OnApplicationFocus(bool focused){ResetFps();if(!focused)Suspend();}
    void OnApplicationPause(bool paused){
        ResetFps();
        if(paused)Suspend();
        ambiencePaused=paused;
        if(isActiveAndEnabled){
            PauseAmbience(ambienceSource,paused);
            PauseAmbience(windowSource,paused);
        }
    }
    static void PauseAmbience(AudioSource source,bool paused){
        if(!source)return;
        if(paused)source.Pause();else source.UnPause();
    }
    void ResetFps(){fpsFrames=0;fpsElapsed=0f;fpsLabel="-- FPS";}
    void ResetTouch(){moveId=lookId=interactionId=-1;interactionTap=false;moveOrigin=Vector2.zero;}
    float Radius(){return Mathf.Max(1f,Mathf.Min(Screen.safeArea.height*.15f,Screen.safeArea.width*.09f));}
    void Update(){
        // Count rendered game frames, independent of timeScale and input state.
        fpsElapsed += Time.unscaledDeltaTime;
        fpsFrames++;
        if(fpsElapsed >= FpsInterval){
            fpsLabel = Mathf.RoundToInt(fpsFrames / fpsElapsed) + " FPS";
            fpsFrames = 0;
            fpsElapsed = 0f;
        }
        if (ambiencePaused || !Application.isFocused || Time.deltaTime <= 0f)
        {
            Suspend();
            return;
        }
        if (inEntry)
        {
            puzzle.entry.AdvanceOpening(Time.deltaTime);
            UpdateAmbience();
            return;
        }
        if (receiver && receiver.Inspecting)
        {
            receiver.ReadInput(Application.isMobilePlatform);
            receiver.AdvanceFocus(Time.deltaTime);
            if (!receiver.Inspecting && !Application.isMobilePlatform) Lock(true);
            UpdateAmbience();
            return;
        }
        Vector2 direction, look;
        if(Application.isMobilePlatform){
            ReadTouch(out direction,out look);
        }else{
            if(Input.GetKeyDown(KeyCode.Escape))Lock(false);
            if(Cursor.lockState!=CursorLockMode.Locked){
                Suspend();
                if(Input.GetMouseButtonDown(0))Lock(true);
                UpdateAmbience();
                return;
            }
            if (Input.GetKeyDown(KeyCode.E) && TryPrompt(out _,out var ray,out var targetBox))
                Interact(targetBox,ray);
            look=new Vector2(Input.GetAxisRaw("Mouse X"),Input.GetAxisRaw("Mouse Y"))*mouseSensitivity;
            direction=new Vector2((Input.GetKey(KeyCode.D)?1:0)-(Input.GetKey(KeyCode.A)?1:0),(Input.GetKey(KeyCode.W)?1:0)-(Input.GetKey(KeyCode.S)?1:0));
        }
        if(inEntry){ResetTouch();return;}
        controlWeight=Mathf.MoveTowards(controlWeight,1,Time.deltaTime/.36f);
        if (!receiver || !receiver.Inspecting) Tick(direction*controlWeight, look*controlWeight, Time.deltaTime);
        else ResetTouch();
        UpdateAmbience();
    }

    void Suspend()
    {
        if (suspended) return;
        suspended = true;
        if (receiver && receiver.Inspecting)
        {
            receiver.Cancel();
            if (!Application.isMobilePlatform && isActiveAndEnabled) Lock(true);
        }
        promptVisible=false;
        promptAlpha=0f;
        ResetTouch();
        motion.Reset();
        vertical = 0;
        if (stepSource) stepSource.Stop();
        if (body && view && !inEntry) ApplyPose();
    }

    void ApplyPose()
    {
        if (screenWidth != Screen.width || screenHeight != Screen.height) FitLens();
        Vector3 eye = capCenter + Vector3.ClampMagnitude(eyeAnchor + motion.Offset - capCenter, eyeRadius);
        Vector3 rotation = motion.Angles;
        rotation.x += pitch;
        view.SetLocalPositionAndRotation(eye, Quaternion.Euler(rotation));
    }

    // Look is already an integrated delta in degrees. Subdivide only long frames,
    // distributing the same total turn and limiting displacement after a hitch.
    bool Tick(Vector2 direction, Vector2 look, float elapsed)
    {
        suspended = false;
        float duration = Mathf.Min(elapsed, .1f);
        int count = Mathf.Max(1, Mathf.CeilToInt(duration * 30f));
        float dt = duration / count;
        look /= count;
        bool contact = false;
        for (int i = 0; i < count; i++)
        {
            float midYaw = yaw + look.x * .5f;
            Vector2 travel = motion.Plan(direction, midYaw, speed, dt);
            yaw = Mathf.Repeat(yaw + look.x, 360f);
            float oldPitch = pitch;
            pitch = Mathf.Clamp(pitch - look.y, -82f, 82f);
            if (look.x != 0f) transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            vertical = body.isGrounded ? -1.5f : Mathf.Max(vertical - 18f * dt, -20f);
            Vector3 before = transform.position;
            CollisionFlags flags = body.Move(new Vector3(travel.x, vertical * dt, travel.y));
            Vector3 accepted = transform.position - before;
            if (motion.Resolve(new Vector2(accepted.x, accepted.z), (flags & CollisionFlags.Below) != 0,
                               yaw, new Vector2(look.x, oldPitch - pitch), speed, dt))
            {
                contact = true;
                if (stepSource) PlayStep();
            }
        }
        ApplyPose();
        return contact;
    }

    void PlayStep()
    {
        AudioClip clip = stepClips[motion.RightFoot ? 1 : 0];
        if (!clip) return;
        stepSource.clip = clip;
        stepSource.timeSamples = Mathf.RoundToInt(StepLeadIn * clip.frequency);
        stepSource.pitch = Random.Range(.975f, 1.025f);
        stepSource.panStereo = motion.RightFoot ? .065f : -.065f;
        stepSource.volume = Mathf.Lerp(.32f, .75f, motion.Pace) * Random.Range(.94f, 1f);
        stepSource.Play();
        if(puzzle) puzzle.Ear?.Emit(ListenerCue.Step,transform.position+Vector3.up*.13f,stepSource.volume,.46f,60,1400);
    }

#if UNITY_EDITOR
    // Exercise the exact player code with deterministic inputs and no audio.
    public void BindForReview() => Bind();
    public bool ReviewTick(Vector2 move, Vector2 look, float dt) => Tick(move, look, dt);
    public void ResetForReview() => Suspend();
#endif

    void ReadTouch(out Vector2 direction,out Vector2 look){
        direction=look=Vector2.zero;
        bool hasMove=false,hasLook=false,hasInteraction=false;
        float r=Radius();
        Rect safe=Screen.safeArea;
        float split=safe.xMin+safe.width*.5f;

        // Release ended touches first, regardless of their order in the input list.
        for(int i=0;i<Input.touchCount;i++){
            Touch t=Input.GetTouch(i);
            if(t.phase!=TouchPhase.Ended && t.phase!=TouchPhase.Canceled)continue;
            if(t.fingerId==moveId){moveId=-1;moveOrigin=Vector2.zero;}
            if(t.fingerId==interactionId){
                if(interactionTap && t.phase==TouchPhase.Ended &&
                   Time.unscaledTime-interactionTime < .5f &&
                   (t.position-interactionStart).magnitude < safe.height*.035f &&
                   TryPrompt(out var currentPrompt,out var ray,out var targetBox) &&
                   pressedTarget==targetBox &&
                   TouchHit(currentPrompt,t.position))
                    Interact(targetBox,ray);
                interactionId=-1;
                interactionTap=false;
            }
            if(t.fingerId==lookId)lookId=-1;
        }
        for(int i=0;i<Input.touchCount;i++){
            Touch t=Input.GetTouch(i);
            if(t.phase==TouchPhase.Ended || t.phase==TouchPhase.Canceled)continue;
            if(t.phase==TouchPhase.Began){
                // Reserve a finger on a visible interaction before assigning camera or movement.
                if(interactionId<0 && TryPrompt(out var prompt,out _,out var selected) && TouchHit(prompt,t.position)){
                    pressedTarget=selected;
                    interactionId=t.fingerId;
                    interactionStart=t.position;
                    interactionTime=Time.unscaledTime;
                    interactionTap=true;
                    hasInteraction=true;
                    continue;
                }
                // Assign each finger to its original half until release.
                if(t.position.x<split && moveId<0){
                    moveId=t.fingerId;
                    moveOrigin=t.position;
                }else if(t.position.x>=split && lookId<0){
                    lookId=t.fingerId;
                }
            }
            if(t.fingerId==interactionId){
                hasInteraction=true;
                if((t.position-interactionStart).magnitude>=safe.height*.035f)interactionTap=false;
                continue;
            }
            if(t.fingerId==moveId){
                hasMove=true;
                Vector2 offset=t.position-moveOrigin;
                float distance=offset.magnitude;
                // Float the invisible origin along with long drags so reversing
                // direction never requires dragging back across the whole screen.
                if(distance>r){
                    moveOrigin=t.position-offset*(r/distance);
                    offset=t.position-moveOrigin;
                }
                Vector2 stick=Vector2.ClampMagnitude(offset/r,1f);
                float m=stick.magnitude;
                if(m>joystickDeadZone)
                    direction=stick/m*Mathf.InverseLerp(joystickDeadZone,1f,m);
            }else if(t.fingerId==lookId){
                hasLook=true;
                if(t.phase==TouchPhase.Moved)
                    look=t.deltaPosition*(touchSensitivity/Mathf.Max(1f,safe.height));
            }
        }
        if(!hasMove){moveId=-1;moveOrigin=Vector2.zero;}
        if(!hasLook)lookId=-1;
        if(!hasInteraction){interactionId=-1;interactionTap=false;}
    }
    void Interact(BoxCollider targetBox,Ray ray)
    {
        if (!receiver || targetBox!=receiver.receiver)
        {
            if (puzzle) puzzle.Use(targetBox,ray);
            else if (study && targetBox==study.knob) study.Interact(ray);
            return;
        }
        if (!receiver.Begin(lens)) return;
        motion.Reset();
        vertical=0;
        if (stepSource) stepSource.Stop();
        if (!Application.isMobilePlatform) Lock(false);
    }

    bool TryPrompt(out Rect rect,out Ray ray,out BoxCollider targetBox)
    {
        rect=default;
        ray=default;
        targetBox=null;
        if(inEntry || suspended || !lens || !Application.isFocused || (receiver && receiver.Inspecting) ||
           (!Application.isMobilePlatform && Cursor.lockState!=CursorLockMode.Locked))return false;
        if (receiver && receiver.InReach(lens,out var pixel))
        {
            float w=Mathf.Clamp(Screen.safeArea.height*(Application.isMobilePlatform ? .046f : .034f),24,64);
            if (Screen.safeArea.Contains((Vector2)pixel))
            {
                rect=new Rect(pixel.x-w*.5f,Screen.height-pixel.y-w*.5f,w,w);
                targetBox=receiver.receiver;
                return true;
            }
        }
        if(puzzle && puzzle.steam)
        {
            targetBox=puzzle.steam.Target(out ray);
            if(targetBox)
            {
                float w=Mathf.Clamp(Screen.safeArea.height*(Application.isMobilePlatform?.046f:.034f),24,64);
                rect=new Rect((Screen.width-w)*.5f,(Screen.height-w)*.5f,w,w);
                return true;
            }
        }
        if(puzzle && puzzle.entry && puzzle.entry.Accessible &&
            Project(lens,puzzle.entry.handle,false,false,Screen.safeArea,Screen.height,Application.isMobilePlatform,out rect,out ray,true))
        {
            targetBox=puzzle.entry.handle;
            return true;
        }
        var next=puzzle?puzzle.Available:null;
        if (next && Project(lens,next,next==puzzle.bath.knob,next==puzzle.key,
            Screen.safeArea,Screen.height,Application.isMobilePlatform,out rect,out ray))
        {
            targetBox=next;
            return true;
        }
        targetBox=study?study.knob:null;
        return targetBox && Project(lens,targetBox,true,false,Screen.safeArea,Screen.height,
            Application.isMobilePlatform,out rect,out ray);
    }

    public static bool Project(Camera camera,BoxCollider targetBox,bool door,bool isKey,
        Rect safe,int height,bool mobile,out Rect rect,out Ray ray,bool trigger=false)
    {
        rect=default;
        ray=default;
        Vector3 eye=camera.transform.position;
        Vector3 local=targetBox.center;
        if (door)
        {
            float side=targetBox.transform.InverseTransformPoint(eye).x-local.x;
            local.x+=Mathf.Sign(side)*Mathf.Max(0f,targetBox.size.x*.5f-.008f);
        }
        Vector3 anchor=targetBox.transform.TransformPoint(local);
        Vector3 delta=anchor-eye;
        float reach=door?2.3f:HousePuzzle.Reach;
        if (delta.sqrMagnitude>reach*reach || delta.sqrMagnitude<.0001f) return false;
        Vector3 screen=camera.WorldToScreenPoint(anchor);
        float size=Mathf.Clamp(safe.height*(mobile?.040f:.032f),22f,56f);
        // Keep the brass visible below the contextual icon.
        if (isKey) screen.y+=size*1.1f;
        Rect screenRect=new Rect(screen.x-size*.5f,screen.y-size*.5f,size,size);
        if (screen.z<=camera.nearClipPlane || !safe.Contains(screenRect.min) || !safe.Contains(screenRect.max)) return false;
        ray=new Ray(eye,delta);
        var triggers=isKey || trigger?QueryTriggerInteraction.Collide:QueryTriggerInteraction.Ignore;
        if (!InteractionRaycast(ray,reach,triggers,out var hit) || hit.collider!=targetBox)
            return false;
        rect=new Rect(screen.x-size*.5f,height-screen.y-size*.5f,size,size);
        return true;
    }

    // Ignore only the player's own controller; keep all environmental blockers.
    internal static bool InteractionRaycast(Ray ray,float reach,QueryTriggerInteraction triggers,out RaycastHit hit)
    {
        hit=default;
        float nearest=float.PositiveInfinity;
        foreach(var candidate in Physics.RaycastAll(ray,reach,Physics.DefaultRaycastLayers,triggers))
        {
            if(candidate.collider is CharacterController && candidate.collider.GetComponent<CorridorWalk>()) continue;
            if(candidate.distance>=nearest) continue;
            nearest=candidate.distance;
            hit=candidate;
        }
        return hit.collider!=null;
    }

    static bool TouchHit(Rect prompt,Vector2 screenPoint) =>
        TouchHit(prompt,screenPoint,Screen.height,Screen.safeArea.height);

    public static bool TouchHit(Rect prompt,Vector2 screenPoint,int height,float safeHeight)
    {
        float target=Mathf.Max(prompt.width,safeHeight*.080f);
        Vector2 guiPoint=new Vector2(screenPoint.x,height-screenPoint.y);
        return (guiPoint-prompt.center).sqrMagnitude<=target*target*.25f;
    }

    void LateUpdate()
    {
        promptVisible=TryPrompt(out promptRect,out _,out _);
        promptAlpha=promptVisible?Mathf.MoveTowards(promptAlpha,1f,Time.unscaledDeltaTime*9f):0f;
    }

    void DrawPrompt()
    {
        if(!promptVisible || suspended)return;
        Texture2D icon=Application.isMobilePlatform?doorTouchIcon:doorPcIcon;
        if(!icon)return;
        Color previous=GUI.color;
        GUI.color=new Color(1,1,1,promptAlpha);
        GUI.DrawTexture(promptRect,icon,ScaleMode.ScaleToFit,true);
        GUI.color=previous;
    }

    void DrawFps(){
        Rect safe = Screen.safeArea;
        int font = Mathf.Clamp(Mathf.RoundToInt(safe.height * .022f), 12, 60);
        if(fpsStyle == null){
            fpsStyle = new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleLeft, fontStyle=FontStyle.Normal, padding=new RectOffset(0,0,0,0)};
            fpsStyle.normal.textColor=Color.white;
        }
        fpsStyle.fontSize=font;
        float margin=Mathf.Max(6f,font*.45f);
        Rect rect=new Rect(safe.xMin+margin,Screen.height-safe.yMax+margin,font*6f,font*1.5f);
        Color old=GUI.color;
        GUI.color=new Color(0,0,0,.8f);
        GUI.Label(new Rect(rect.x+1,rect.y+1,rect.width,rect.height),fpsLabel,fpsStyle);
        GUI.color=new Color(1,1,1,.85f);
        GUI.Label(rect,fpsLabel,fpsStyle);
        GUI.color=old;
    }
    void OnGUI(){
        if(Event.current.type==EventType.Repaint){
            DrawPrompt();
            if (receiver) receiver.DrawBack();
            DrawFps();
        }
    }
}
