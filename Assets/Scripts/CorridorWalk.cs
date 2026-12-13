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
    Vector2 move, stick;
    Texture2D ring, knob;
    const float FpsInterval = .5f;
    int fpsFrames;
    float fpsElapsed;
    string fpsLabel = "-- FPS";
    GUIStyle fpsStyle;
    const float StepDistance = .95f;
    AudioSource stepSource;
    AudioSource ambienceSource;
    bool ambiencePaused;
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
        else { Input.multiTouchEnabled=true; ring=MakeCircle(true); knob=MakeCircle(false); }
    }
    void StartAmbience(){
        AudioClip clip=Resources.Load<AudioClip>("Audio/CorridorAmbience");
        if(!clip){Debug.LogWarning("Missing Audio/CorridorAmbience ambience clip.");return;}
        ambienceSource=gameObject.AddComponent<AudioSource>();
        ambienceSource.clip=clip;
        ambienceSource.playOnAwake=false;
        ambienceSource.loop=true;
        ambienceSource.spatialBlend=0f;
        ambienceSource.volume=.85f;
        ambienceSource.Play();
    }
    void OnEnable(){if(ambienceSource && !ambiencePaused)ambienceSource.Play();}
    void Lock(bool value){Cursor.lockState=value?CursorLockMode.Locked:CursorLockMode.None;Cursor.visible=!value;}
    void OnDisable(){if(!Application.isMobilePlatform)Lock(false);ResetTouch();velocity=Vector3.zero;ResetSteps(true);if(ambienceSource)ambienceSource.Stop();}
    void OnDestroy(){if(ring)Destroy(ring);if(knob)Destroy(knob);}
    void OnApplicationFocus(bool focused){ResetFps();if(!focused){ResetTouch();velocity=Vector3.zero;ResetSteps(true);}}
    void OnApplicationPause(bool paused){
        ResetFps();
        if(paused){ResetTouch();velocity=Vector3.zero;ResetSteps(true);}
        ambiencePaused=paused;
        if(ambienceSource && isActiveAndEnabled){if(paused)ambienceSource.Pause();else ambienceSource.UnPause();}
    }
    void ResetFps(){fpsFrames=0;fpsElapsed=0f;fpsLabel="-- FPS";}
    void ResetTouch(){moveId=lookId=-1;move=stick=Vector2.zero;}
    float Radius(){return Mathf.Min(Screen.safeArea.height*.15f,Screen.safeArea.width*.09f);}
    Vector2 Center(){
        Rect a=Screen.safeArea; float r=Radius();
        return new Vector2(a.xMin+r*1.65f,a.yMin+r*1.55f);
    }
    static Texture2D MakeCircle(bool outline){
        const int n=128;
        var tex=new Texture2D(n,n,TextureFormat.RGBA32,false);
        var pixels=new Color32[n*n];
        for(int y=0;y<n;y++)for(int x=0;x<n;x++){
            float d=new Vector2((x+.5f)/n*2-1,(y+.5f)/n*2-1).magnitude;
            float edge=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.94f,1,d));
            float a=outline?Mathf.Lerp(.10f,.65f,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.83f,.91f,d)))*edge:.62f*edge;
            pixels[y*n+x]=new Color32(235,238,240,(byte)Mathf.RoundToInt(a*255));
        }
        tex.SetPixels32(pixels);tex.wrapMode=TextureWrapMode.Clamp;tex.filterMode=FilterMode.Bilinear;tex.Apply(false,true);return tex;
    }
    void Update(){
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
        move=stick=look=Vector2.zero;
        bool hasMove=false,hasLook=false;
        float r=Mathf.Max(1,Radius());
        Vector2 center=Center();
        Rect safe=Screen.safeArea;
        for(int i=0;i<Input.touchCount;i++){
            Touch t=Input.GetTouch(i);
            if(t.phase==TouchPhase.Began){
                bool inStick=(t.position-center).sqrMagnitude<=r*r*1.69f;
                if(inStick&&moveId<0)moveId=t.fingerId;
                else if(!inStick&&t.position.x>=safe.xMin+safe.width*.38f&&lookId<0)lookId=t.fingerId;
            }
            if(t.phase==TouchPhase.Ended||t.phase==TouchPhase.Canceled){
                if(t.fingerId==moveId)moveId=-1;
                if(t.fingerId==lookId)lookId=-1;
                continue;
            }
            if(t.fingerId==moveId){
                hasMove=true;
                stick=Vector2.ClampMagnitude((t.position-center)/r,1);
                float m=stick.magnitude;
                if(m>joystickDeadZone)move=stick/m*Mathf.InverseLerp(joystickDeadZone,1,m);
            }
            if(t.fingerId==lookId){
                hasLook=true;
                if(t.phase==TouchPhase.Moved)
                    look=t.deltaPosition*(touchSensitivity/Mathf.Max(1,safe.height));
            }
        }
        if(!hasMove)moveId=-1;if(!hasLook)lookId=-1;
        direction=move;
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
        if(Event.current.type!=EventType.Repaint)return;
        DrawFps();
        if(!Application.isMobilePlatform||!ring||!knob)return;
        float r=Radius();
        Vector2 p=Center();p.y=Screen.height-p.y;
        Color previous=GUI.color;
        GUI.color=new Color(1,1,1,moveId>=0?.85f:.75f);
        GUI.DrawTexture(new Rect(p.x-r,p.y-r,2*r,2*r),ring);
        Vector2 q=p+new Vector2(stick.x,-stick.y)*r*.65f;
        float k=r*.33f;
        GUI.DrawTexture(new Rect(q.x-k,q.y-k,k*2,k*2),knob);
        GUI.color=previous;
    }
}
