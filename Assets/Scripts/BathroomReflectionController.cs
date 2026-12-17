using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Off-axis window onto the real bathroom. The eye reflected through the
// silver plane looks along +Z; the glass samples that window in world space.
internal sealed class BathroomReflectionController
{
    internal const int BodyLayer=24, GlassLayer=25, MistLayer=23;
    readonly Camera player;
    readonly Renderer glass;
    readonly Transform avatar,head;
    readonly Material material;
    readonly Plane[] planes=new Plane[6];
    readonly UniversalRenderPipeline.SingleCameraRequest request=new UniversalRenderPipeline.SingleCameraRequest();
    Camera mirror;
    RenderTexture target;
    Vector3 position;
    float yaw,headPitch,previousPower,previousDoor,lastCapture;
    bool absent,valid;
    const float Z=3.501f;
    static readonly int Capture=Shader.PropertyToID("_BathCapture");
    internal int Resolution => target?target.width:0;
    internal int Captures { get; private set; }

    internal BathroomReflectionController(Camera player,Renderer glass,Transform avatar)
    {
        this.player=player;
        this.avatar=avatar;
        head=avatar.Find("Gaze");
        this.glass=glass;
        material=glass.material;
        player.cullingMask &= ~(1<<BodyLayer);
        avatar.gameObject.SetActive(false);
    }

    float channel=-1,opacity=-1;
    bool numberOnly;
    internal void Inscription(float mhz,bool digitsOnly,float strength)
    {
        if(mhz!=channel)SetChannel(mhz);
        if(digitsOnly!=numberOnly || strength!=opacity)
        {
            numberOnly=digitsOnly;opacity=strength;
            material.SetVector("_EntryWriting",new Vector4(digitsOnly?1:0,strength,0,0));
        }
    }
    internal void SetChannel(float mhz)
    {
        channel=mhz;
        int f=Mathf.RoundToInt(mhz*10);
        material.SetVector("_Digits",new Vector4(f/1000,f/100%10,f/10%10,f%10));
    }

    internal void Tick(bool nearby,float fog,float time,bool hidden,float power,float door,bool changing)
    {
        if(!nearby || !player.enabled) { Suspend(); return; }
        GeometryUtility.CalculateFrustumPlanes(player,planes);
        var tr=player.transform;
        float distance=tr.position.z-Z;
        if(distance<.06f || !GeometryUtility.TestPlanesAABB(planes,glass.bounds)) { Suspend(); return; }

        material.SetFloat("_Fog",fog);
        material.SetFloat("_Written",time);
        var eye=new Vector3(tr.position.x,tr.position.y,Z-distance);
        float facing=tr.eulerAngles.y;
        float pitch=Mathf.Clamp(.55f*Mathf.DeltaAngle(0,tr.eulerAngles.x),-17,15);
        int width=Mathf.Clamp(player.pixelHeight/2,256,Application.isMobilePlatform?512:768);
        int height=Mathf.RoundToInt(width*.79f/.695f);
        bool resized=!target || target.width!=width || !target.IsCreated();
        bool switched=hidden!=absent;
        if(valid && !switched && !resized && Mathf.Abs(door-previousDoor)<.001f)
        {
            float age=Time.unscaledTime-lastCapture;
            if(!changing && Mathf.Abs(power-previousPower)<.003f && (position-eye).sqrMagnitude<.000001f && Mathf.Abs(Mathf.DeltaAngle(facing,yaw))<.12f &&
               Mathf.Abs(pitch-headPitch)<.12f) return;
            if(age<(Application.isMobilePlatform?.049f:.032f)) return;
        }
        if(!mirror)
        {
            mirror=new GameObject("Silver • reflected eye"){hideFlags=HideFlags.HideAndDontSave}.AddComponent<Camera>();
            mirror.enabled=false;
            mirror.cameraType=CameraType.Reflection;
            mirror.clearFlags=CameraClearFlags.SolidColor;
            mirror.backgroundColor=Color.black;
            mirror.useOcclusionCulling=false;
            mirror.allowHDR=true;
            mirror.allowMSAA=false;
            var data=mirror.GetUniversalAdditionalCameraData();
            data.renderPostProcessing=data.renderShadows=data.requiresColorTexture=data.requiresDepthTexture=false;
        }
        if(resized)
        {
            Release();
            target=new RenderTexture(width,height,24,SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf)?
                RenderTextureFormat.ARGBHalf:RenderTextureFormat.Default,RenderTextureReadWrite.Linear)
                {name="Bath • silver",filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp,
                 useMipMap=true,autoGenerateMips=false,hideFlags=HideFlags.HideAndDontSave};
            if(!target.Create()) { Release(); return; }
            request.destination=target;
        }

        // The mesh origin is between the boots. Align its optical centre
        // with the live eye, including small changes in head inclination.
        var heading=Quaternion.Euler(0,facing,0);
        Vector3 eyeOffset=new Vector3(0,1.675f,.132f);
        if(head)
        {
            head.localRotation=Quaternion.Euler(pitch,0,0);
            eyeOffset=head.localPosition+head.localRotation*(eyeOffset-head.localPosition);
        }
        avatar.SetPositionAndRotation(tr.position-heading*eyeOffset,heading);
        mirror.transform.SetPositionAndRotation(eye,Quaternion.identity);
        mirror.nearClipPlane=distance;
        mirror.farClipPlane=distance+9;
        mirror.aspect=width/(float)height;
        mirror.projectionMatrix=Matrix4x4.Frustum(1.9325f-eye.x,2.6275f-eye.x,
            1.183f-eye.y,1.973f-eye.y,distance,distance+9);
        mirror.cullingMask=(player.cullingMask & ~((1<<GlassLayer)|(1<<PeripheralSpirit.Layer))) |
            (hidden?0:1<<BodyLayer);
        if(!RenderPipeline.SupportsRenderRequest(mirror,request)) return;
        // The proxy is isolated from the player and from the floor reflection.
        if(!avatar.gameObject.activeSelf) avatar.gameObject.SetActive(true);
        // Include the jets, but don't sample the main camera depth for vapour in a secondary view.
        Shader.SetGlobalFloat(Capture,1);
        try { RenderPipeline.SubmitRenderRequest(mirror,request); }
        finally { Shader.SetGlobalFloat(Capture,0); }
        target.GenerateMips();
        material.SetTexture("_Window",target);
        material.SetFloat("_Captured",1);
        position=eye; yaw=facing; headPitch=pitch; previousDoor=door; previousPower=power; absent=hidden;
        valid=true; lastCapture=Time.unscaledTime; Captures++;
    }

    internal void Suspend()
    {
        if(avatar && avatar.gameObject.activeSelf) avatar.gameObject.SetActive(false);
        if(valid && material) material.SetFloat("_Captured",0);
        if(target && Time.unscaledTime-lastCapture>15) Release();
        valid=false;
    }
    void Release()
    {
        if(material) { material.SetFloat("_Captured",0); material.SetTexture("_Window",null); }
        if(target) {target.Release();Object.Destroy(target); target=null;}
        request.destination=null;
        valid=false;
    }
    internal void Dispose()
    {
        Release();
        if(mirror) Object.Destroy(mirror.gameObject);
        Object.Destroy(material);
    }
}
