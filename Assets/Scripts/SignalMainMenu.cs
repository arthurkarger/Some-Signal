using System;
using UnityEngine;
using UnityEngine.SceneManagement;

// Static 2D background, a small procedural dust atlas, and native IMGUI controls.
// No corridor objects, realtime lights, post-processing or 3D scene in this menu.
public sealed class SignalMainMenu : MonoBehaviour
{
    public FmBand band;
    const string VolumeKey="signal.menu.volume";
    const string SensitivityKey="signal.menu.sensitivity";
    enum Page { Main, Confirm, Options, Credits }
    Page page;
    RadioCampaignStore store;
    Texture2D background,dust;
    GUIStyle title,button,body,small;
    struct Mote { public float x,y,speed,drift,size,phase,alpha; }
    readonly Mote[] motes=new Mote[44];
    bool loading,hasSave;
    static readonly string[] Labels={"CONTINUAR","NOVO JOGO","CONFIGURAÇÕES","CRÉDITOS","SAIR"};
    string error="";
    float volume,sensitivity;
    int selected;

    public static void ApplySettings(CorridorWalk walk)
    {
        AudioListener.volume=Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey,1f));
        float factor=Mathf.Clamp(PlayerPrefs.GetFloat(SensitivityKey,1f),.5f,1.6f);
        walk.mouseSensitivity*=factor;
        walk.touchSensitivity*=factor;
    }

    void Awake()
    {
        Application.targetFrameRate=60;
        Cursor.lockState=CursorLockMode.None;
        Cursor.visible=true;
        store=new RadioCampaignStore(Application.persistentDataPath);
        volume=Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey,1f));
        sensitivity=Mathf.Clamp(PlayerPrefs.GetFloat(SensitivityKey,1f),.5f,1.6f);
        AudioListener.volume=volume;
        hasSave=store.HasSave;
        selected=hasSave?0:1;
        MakeTextures();
        var rng=new System.Random(478);
        float R()=> (float)rng.NextDouble();
        for(int i=0;i<motes.Length;i++)
            motes[i]=new Mote {x=R(),y=R(),speed=.009f+R()*.019f,drift=.004f+R()*.009f,
                size=1.2f+R()*2.6f,phase=R()*6.28f,alpha=.12f+R()*.26f};
    }

    void MakeTextures()
    {
        const int w=512,h=256;
        background=new Texture2D(w,h,TextureFormat.RGB24,false);
        background.name="Static menu atmosphere";
        background.wrapMode=TextureWrapMode.Clamp;
        background.filterMode=FilterMode.Bilinear;
        var pixels=new Color32[w*h];
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            float u=x/(float)(w-1),v=y/(float)(h-1);
            float cloud=Mathf.PerlinNoise(u*3.3f+8,v*3.8f+2);
            float detail=Mathf.PerlinNoise(u*13f+2,v*11f+9);
            float light=Mathf.Exp(-((u-.76f)*(u-.76f)*5f+(v-.60f)*(v-.60f)*3f));
            float vignette=1f-.45f*Mathf.Clamp01((new Vector2(u-.52f,v-.5f)).sqrMagnitude*2.6f);
            float fade=Mathf.SmoothStep(.08f,1f,Mathf.InverseLerp(.10f,.80f,u));
            float n=(cloud*.64f+detail*.36f)*light*vignette*fade;
            float grain=((x*13+y*71+x*y*17)%19-9)*.00055f;
            pixels[y*w+x]=new Color(.009f+n*.14f+grain,.013f+n*.22f+grain,.017f+n*.245f+grain);
        }
        background.SetPixels32(pixels);
        background.Apply(false,true);
        dust=new Texture2D(16,16,TextureFormat.RGBA32,false);
        dust.name="Soft dust sprite";
        dust.wrapMode=TextureWrapMode.Clamp;
        dust.filterMode=FilterMode.Bilinear;
        var dots=new Color32[256];
        for(int y=0;y<16;y++)
        for(int x=0;x<16;x++)
        {
            float d=new Vector2((x-7.5f)/7.5f,(y-7.5f)/7.5f).magnitude;
            dots[y*16+x]=new Color(1,1,1,Mathf.Pow(Mathf.Clamp01(1-d),2));
        }
        dust.SetPixels32(dots);
        dust.Apply(false,true);
    }

    void Update()
    {
        float dt=Mathf.Min(Time.unscaledDeltaTime,.1f);
        for(int i=0;i<motes.Length;i++)
        {
            var p=motes[i];
            p.x=Mathf.Repeat(p.x+p.speed*dt,1.02f);
            p.y=Mathf.Repeat(p.y+(Mathf.Sin(Time.unscaledTime*.35f+p.phase)*p.drift-.003f)*dt,1.02f);
            motes[i]=p;
        }
        if(loading)return;
        if(Input.GetKeyDown(KeyCode.Escape) && page!=Page.Main){page=Page.Main;error="";return;}
        if(page!=Page.Main)return;
        if(Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S))
            selected=(selected+1)%5;
        if(!hasSave && selected==0)selected=1;
        if(Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W))
            {
            selected=(selected+4)%5;
            if(!hasSave && selected==0)selected=4;
        }
        if(Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) Choose(selected);
    }

    void Styles()
    {
        if(title!=null)return;
        title=new GUIStyle(GUI.skin.label){fontSize=37,fontStyle=FontStyle.Normal,
            alignment=TextAnchor.MiddleLeft,padding=new RectOffset(0,0,0,0)};
        title.normal.textColor=new Color(.87f,.90f,.90f);
        button=new GUIStyle(GUI.skin.label){fontSize=14,alignment=TextAnchor.MiddleLeft,
            padding=new RectOffset(10,0,0,0)};
        button.normal.textColor=new Color(.58f,.65f,.67f);
        button.hover.textColor=button.active.textColor=button.focused.textColor=new Color(.94f,.97f,.96f);
        body=new GUIStyle(GUI.skin.label){fontSize=13,wordWrap=true,padding=new RectOffset(0,0,0,0)};
        body.normal.textColor=new Color(.76f,.81f,.81f);
        small=new GUIStyle(body){fontSize=10};
        small.normal.textColor=new Color(.53f,.62f,.63f);
    }

    void Fill(Rect rect,Color color)
    {
        var old=GUI.color;GUI.color=color;
        GUI.DrawTexture(rect,Texture2D.whiteTexture);
        GUI.color=old;
    }

    bool Item(Rect rect,string label,bool highlight=false)
    {
        bool hover=GUI.enabled && rect.Contains(Event.current.mousePosition);
        if(Event.current.type==EventType.Repaint && GUI.enabled && (highlight || hover))
        {
            Fill(new Rect(rect.x,rect.y+5,1.5f,rect.height-10),new Color(.80f,.88f,.86f));
            Fill(rect,new Color(.55f,.70f,.70f,.045f));
        }
        Color old=GUI.contentColor;
        if(highlight && GUI.enabled)GUI.contentColor=new Color(1.6f,1.5f,1.4f);
        bool pressed=GUI.Button(rect,label,button);
        GUI.contentColor=old;
        return pressed;
    }

    void OnGUI()
    {
        Styles();
        var old=GUI.matrix;
        var tint=GUI.color;
        var screen=new Rect(0,0,Screen.width,Screen.height);
        if(Event.current.type==EventType.Repaint)
        {
            GUI.DrawTexture(screen,background,ScaleMode.StretchToFill);
            for(int i=0;i<motes.Length;i++)
            {
                var p=motes[i];
                float s=p.size*Screen.height/360f;
                float fade=Mathf.SmoothStep(.14f,1f,p.x);
                GUI.color=new Color(.68f,.79f,.77f,p.alpha*fade);
                GUI.DrawTexture(new Rect(p.x*Screen.width,p.y*Screen.height,s,s),dust);
            }
            GUI.color=tint;
        }
        Rect safe=Screen.safeArea;
        float scale=Mathf.Min(safe.height/360f,safe.width/640f);
        if(scale<=0)return;
        float y=Screen.height-safe.yMax+(safe.height-360f*scale)*.5f;
        GUI.matrix=Matrix4x4.TRS(new Vector3(safe.xMin,y,0),Quaternion.identity,new Vector3(scale,scale,1));
        float right=safe.width/scale;
        GUI.Label(new Rect(40,47,360,45),"S O M E",title);
        GUI.Label(new Rect(40,87,360,45),"S I G N A L",title);
        if(Event.current.type==EventType.Repaint)
            Fill(new Rect(40,145,170,.6f),new Color(.59f,.68f,.70f,.40f));
        if(loading)GUI.Label(new Rect(40,178,300,40),"CARREGANDO...",body);
        else if(page==Page.Main)
        {
            for(int i=0;i<Labels.Length;i++)
            {
                GUI.enabled=i!=0 || hasSave;
                if(Item(new Rect(40,165+i*30,240,29),Labels[i],i==selected))Choose(i);
            }
            GUI.enabled=true;
        }
        else if(page==Page.Confirm)
        {
            GUI.Label(new Rect(40,158,330,53),"Iniciar um novo jogo substituirá todo o progresso atual. Esta ação não poderá ser desfeita.",body);
            if(Item(new Rect(40,222,250,35),"SUBSTITUIR SAVE",true))Enter(true);
            if(Item(new Rect(40,261,250,35),"CANCELAR")){page=Page.Main;error="";}
        }
        else if(page==Page.Options)
        {
            GUI.Label(new Rect(40,158,250,23),"VOLUME  "+Mathf.RoundToInt(volume*100)+"%",body);
            float next=GUI.HorizontalSlider(new Rect(40,185,210,20),volume,0,1);
            GUI.Label(new Rect(40,212,250,23),"SENSIBILIDADE  "+Mathf.RoundToInt(sensitivity*100)+"%",body);
            float sens=GUI.HorizontalSlider(new Rect(40,239,210,20),sensitivity,.5f,1.6f);
            if(!Mathf.Approximately(volume,next) || !Mathf.Approximately(sensitivity,sens))
            {
                volume=next;sensitivity=sens;AudioListener.volume=volume;
                PlayerPrefs.SetFloat(VolumeKey,volume);
                PlayerPrefs.SetFloat(SensitivityKey,sensitivity);
                PlayerPrefs.Save();
            }
            if(Item(new Rect(40,275,230,32),"VOLTAR",true))page=Page.Main;
        }
        else
        {
            GUI.Label(new Rect(40,164,320,45),"SOME SIGNAL\nUm jogo de terror psicológico.",body);
            if(Item(new Rect(40,242,230,32),"VOLTAR",true))page=Page.Main;
        }
        if(!string.IsNullOrEmpty(error))GUI.Label(new Rect(40,319,440,36),error,small);
        GUI.Label(new Rect(right-92,332,90,22),"NO SIGNAL",small);
        GUI.matrix=old;
        GUI.color=tint;
    }

    void Choose(int index)
    {
        if(loading)return;
        selected=index;
        error="";
        switch(index)
        {
            case 0: if(store.HasSave)Enter(false);break;
            case 1: if(store.HasSave)page=Page.Confirm;else Enter(true);break;
            case 2: page=Page.Options;break;
            case 3: page=Page.Credits;break;
            case 4: Application.Quit();break;
        }
    }

    void Enter(bool fresh)
    {
        if(loading)return;
        try
        {
            // Explicit overwrite only: a cancel or merely opening the menu never writes a save.
            if(fresh)store.NewCampaign(band.stations);
            else if(!store.HasSave)return;
            loading=true;
            SceneManager.LoadSceneAsync("Corridor",LoadSceneMode.Single);
        }
        catch(Exception e)
        {
            loading=false;
            hasSave=store.HasSave;
            error="Não foi possível iniciar. Verifique o armazenamento e tente novamente.";
            Debug.LogError("Menu campaign start failed: "+e,this);
        }
    }

    void OnDestroy()
    {
        if(background)Destroy(background);
        if(dust)Destroy(dust);
    }
}
