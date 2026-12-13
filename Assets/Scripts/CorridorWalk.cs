using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public sealed class CorridorWalk : MonoBehaviour
{
    public Transform view;
    public float speed=2.25f, mouseSensitivity=2.1f;
    [Range(60,240)] public float touchSensitivity=150f;
    [Range(0,.3f)] public float joystickDeadZone=.10f;
    CharacterController body;
    float pitch, vertical;
    Vector3 velocity;
    int moveId=-1, lookId=-1;
    Vector2 moveOrigin;
    const float FpsInterval = .5f;
    int fpsFrames;
    float fpsElapsed;
    string fpsLabel = "-- FPS";
    GUIStyle fpsStyle;
    const float StepDistance = .95f;
    AudioSource stepSource;
    AudioSource ambienceSource, windowSource;
    AudioLowPassFilter windowFilter;
    bool ambiencePaused;
    const float WindowNear = .85f, WindowFar = 4.5f;
    const float InteriorVolume = .45f, WindowVolume = 1f;
    AudioClip[] stepClips;
    int nextStep;
    float walked, idleTime;
    void Awake(){body=GetComponent<CharacterController>();}
    void Start(){
        Application.targetFrameRate=60;
        StartAmbience();
        stepClips = new[] { Resources.Load<AudioClip>("Audio/StepWood1"), Resources.Load<AudioClip>("Audio/StepWood2") };
        stepSource = gameObject.AddComponent<AudioSource>();
        stepSource.playOnAwake = false;
        stepSource.loop = false;
        stepSource.spatialBlend = 0f;
        stepSource.volume = .75f;
        nextStep = Random.Range(0, 2);
        walked = StepDistance - .25f;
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
        float distance=Vector3.Distance(listener,windowSource.transform.position);
        float proximity=1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(WindowNear,WindowFar,distance));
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
    void OnDisable(){if(!Application.isMobilePlatform)Lock(false);ResetTouch();velocity=Vector3.zero;ResetSteps(true);if(ambienceSource)ambienceSource.Stop();if(windowSource){windowSource.Stop();windowSource.volume=0f;}}
    void OnDestroy(){if(windowSource)Destroy(windowSource.gameObject);}
    void OnApplicationFocus(bool focused){ResetFps();if(!focused){ResetTouch();velocity=Vector3.zero;ResetSteps(true);}}
    void OnApplicationPause(bool paused){
        ResetFps();
        if(paused){ResetTouch();velocity=Vector3.zero;ResetSteps(true);}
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
    void ResetTouch(){moveId=lookId=-1;moveOrigin=Vector2.zero;}
    float Radius(){return Mathf.Max(1f,Mathf.Min(Screen.safeArea.height*.15f,Screen.safeArea.width*.09f));}
    void Update(){
        UpdateAmbience();
        // Count rendered game frames, independent of timeScale and input state.
        fpsElapsed += Time.unscaledDeltaTime;
        fpsFrames++;
        if(fpsElapsed >= FpsInterval){
            fpsLabel = Mathf.RoundToInt(fpsFrames / fpsElapsed) + " FPS";
            fpsFrames = 0;
            fpsElapsed = 0f;
        }
        Vector2 direction, look;
        if(Application.isMobilePlatform){
            ReadTouch(out direction,out look);
        }else{
            if(Input.GetKeyDown(KeyCode.Escape))Lock(false);
            if(Cursor.lockState!=CursorLockMode.Locked){velocity=Vector3.zero;ResetSteps(true);if(Input.GetMouseButtonDown(0))Lock(true);return;}
            look=new Vector2(Input.GetAxisRaw("Mouse X"),Input.GetAxisRaw("Mouse Y"))*mouseSensitivity;
            direction=new Vector2((Input.GetKey(KeyCode.D)?1:0)-(Input.GetKey(KeyCode.A)?1:0),(Input.GetKey(KeyCode.W)?1:0)-(Input.GetKey(KeyCode.S)?1:0));
        }
        transform.Rotate(0,look.x,0);
        pitch=Mathf.Clamp(pitch-look.y,-82,82);
        if(view)view.localRotation=Quaternion.Euler(pitch,0,0);
        Vector3 target=transform.TransformDirection(Vector3.ClampMagnitude(new Vector3(direction.x,0,direction.y),1))*speed;
        velocity=Vector3.MoveTowards(velocity,target,12*Time.deltaTime);
        vertical=body.isGrounded?-1.5f:Mathf.Max(vertical-18*Time.deltaTime,-20);
        Vector3 before=transform.position;
        body.Move((velocity+Vector3.up*vertical)*Time.deltaTime);
        Vector3 displacement=transform.position-before;
        displacement.y=0f;
        UpdateSteps(displacement.magnitude, direction.sqrMagnitude>.0001f);
    }
    void ResetSteps(bool stopAudio){
        walked=StepDistance-.25f;
        idleTime=0f;
        if(stopAudio && stepSource)stepSource.Stop();
    }
    void UpdateSteps(float distance,bool moving){
        if(!stepSource || stepClips==null)return;
        if(!body.isGrounded || !moving || distance<.05f*Time.deltaTime){
            idleTime+=Time.deltaTime;
            if(idleTime>.18f)walked=StepDistance-.25f;
            return;
        }
        idleTime=0f;
        walked+=distance;
        if(walked<StepDistance)return;
        walked%=StepDistance;
        AudioClip clip=stepClips[nextStep];
        nextStep=1-nextStep;
        if(!clip)return;
        stepSource.pitch=Random.Range(.96f,1.04f);
        stepSource.panStereo=nextStep==0?-.08f:.08f;
        stepSource.PlayOneShot(clip,Random.Range(.85f,1f));
    }
    void ReadTouch(out Vector2 direction,out Vector2 look){
        direction=look=Vector2.zero;
        bool hasMove=false,hasLook=false;
        float r=Radius();
        Rect safe=Screen.safeArea;
        float split=safe.xMin+safe.width*.5f;

        // Release ended touches first, regardless of their order in the input list.
        for(int i=0;i<Input.touchCount;i++){
            Touch t=Input.GetTouch(i);
            if(t.phase!=TouchPhase.Ended && t.phase!=TouchPhase.Canceled)continue;
            if(t.fingerId==moveId){moveId=-1;moveOrigin=Vector2.zero;}
            if(t.fingerId==lookId)lookId=-1;
        }
        for(int i=0;i<Input.touchCount;i++){
            Touch t=Input.GetTouch(i);
            if(t.phase==TouchPhase.Ended || t.phase==TouchPhase.Canceled)continue;
            if(t.phase==TouchPhase.Began){
                // Assign each finger to its original half until release.
                if(t.position.x<split && moveId<0){
                    moveId=t.fingerId;
                    moveOrigin=t.position;
                }else if(t.position.x>=split && lookId<0){
                    lookId=t.fingerId;
                }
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
        if(Event.current.type==EventType.Repaint)DrawFps();
    }
}
