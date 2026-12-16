using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Refresh the HDR reflection only when the view or illumination changes.
[RequireComponent(typeof(Camera))]
[DefaultExecutionOrder(100)]
public sealed class RelayOptics : MonoBehaviour
{
    public RelayCircuit circuit;
    int lastRevision = -1;
    public Volume grade;
    public LayerMask floor;
    public Renderer[] boards;

    static readonly int Reflection = Shader.PropertyToID("_RelayMirror");
    static readonly int Projection = Shader.PropertyToID("_RelayVP");
    static readonly int Enabled = Shader.PropertyToID("_RelayValid");
    static readonly Vector3 Luma = new Vector3(.2126f, .7152f, .0722f);
    static readonly Vector3 Flip = new Vector3(1,-1,1);
    readonly Plane[] frustum = new Plane[6];
    readonly UniversalRenderPipeline.SingleCameraRequest request = new UniversalRenderPipeline.SingleCameraRequest();
    Camera view, mirror;
    RenderTexture target;
    ColorAdjustments adjustments;
    Vector3 lastPosition;
    Quaternion lastRotation;
    float lastFov;
    bool valid;

    void OnEnable()
    {
        view = GetComponent<Camera>();
        if (grade) grade.profile.TryGet(out adjustments);
        Shader.SetGlobalFloat(Enabled,0);
    }

    // A hinge or falling picture can move while the observer stands still.
    public void InvalidateReflection() => valid=false;

    void LateUpdate()
    {
        if (adjustments && circuit && circuit.Data!=null)
        {
            float targetEV = Meter(transform.position,transform.forward);
            float current = adjustments.postExposure.value;
            float rate = targetEV < current ? 2.3f : 1.05f;
            adjustments.postExposure.value = Mathf.Lerp(current,targetEV,1-Mathf.Exp(-rate*Time.unscaledDeltaTime));
        }
        UpdateReflection(view);
    }

    // Meter directional irradiance without GPU readback or frame-to-frame brightness feedback.
    public float Meter(Vector3 origin, Vector3 forward)
    {
        // Incident luminance in cd/m². A narrow adaptation range keeps a
        // power cut dark instead of metering the remaining window up to white.
        float luminance = 40*Vector3.Dot(circuit.SampleIndirect(origin,.58f*forward),Luma);
        float ev100 = Mathf.Log(Mathf.Max(.01f,luminance)*100/12.5f,2);
        return Mathf.Clamp(.31f+.23f*(4.5f-ev100),-.12f,.94f);
    }

    public void UpdateReflection(Camera source)
    {
        if (!source || !SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf)) return;
        GeometryUtility.CalculateFrustumPlanes(source,frustum);
        bool visible = false;
        foreach (var board in boards)
            if (GeometryUtility.TestPlanesAABB(frustum,board.bounds)) { visible=true; break; }
        if (!visible) return;
        var tr = source.transform;
        int width = Mathf.Clamp(source.pixelWidth/2,256,Application.isMobilePlatform ? 1024 : 1600);
        int height = Mathf.Max(64,Mathf.RoundToInt(width/source.aspect));
        if (valid && lastRevision==circuit.Revision && target && target.IsCreated() && width==target.width && height==target.height &&
            tr.position==lastPosition && tr.rotation==lastRotation && Mathf.Approximately(lastFov,source.fieldOfView)) return;

        Shader.SetGlobalFloat(Enabled,0);
        if (!mirror)
        {
            var go = new GameObject("Varnish reflection") { hideFlags=HideFlags.HideAndDontSave };
            mirror = go.AddComponent<Camera>();
            mirror.enabled = false;
            mirror.cameraType = CameraType.Reflection;
            mirror.allowHDR = true;
            mirror.allowMSAA = false;
            mirror.clearFlags = CameraClearFlags.SolidColor;
            mirror.backgroundColor = Color.black;
            mirror.useOcclusionCulling = false;
            var data = mirror.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.requiresColorTexture = false;
            data.requiresDepthTexture = false;
            data.renderShadows = false;
        }
        if (!target || width!=target.width || height!=target.height)
        {
            ReleaseTexture();
            target = new RenderTexture(width,height,24,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear)
            {
                name="Varnish HDR", useMipMap=true, autoGenerateMips=false,
                filterMode=FilterMode.Trilinear, wrapMode=TextureWrapMode.Clamp,
                hideFlags=HideFlags.HideAndDontSave
            };
            request.destination = target;
        }
        if (!target.IsCreated() && !target.Create()) return;

        // Reflect the view and reverse its local up. The right-handed basis avoids
        // global GL.invertCulling. All room geometry lies above the floor plane.
        mirror.transform.SetPositionAndRotation(Vector3.Scale(tr.position,Flip),
            Quaternion.LookRotation(Vector3.Scale(tr.forward,Flip),-Vector3.Scale(tr.up,Flip)));
        mirror.cullingMask = source.cullingMask & ~floor.value & ~(1 << PeripheralSpirit.Layer) &
            ~(1 << BathroomReflectionController.MistLayer);
        mirror.nearClipPlane = source.nearClipPlane;
        mirror.farClipPlane = source.farClipPlane;
        mirror.aspect = source.aspect;
        mirror.fieldOfView = source.fieldOfView;
        if (!RenderPipeline.SupportsRenderRequest(mirror,request)) return;
        Shader.SetGlobalFloat("_RelayLinearCapture",1);
        try { RenderPipeline.SubmitRenderRequest(mirror,request); }
        finally { Shader.SetGlobalFloat("_RelayLinearCapture",0); }
        target.GenerateMips();
        Shader.SetGlobalMatrix(Projection,mirror.projectionMatrix*mirror.worldToCameraMatrix);
        Shader.SetGlobalTexture(Reflection,target);
        Shader.SetGlobalFloat(Enabled,1);
        lastPosition = tr.position;
        lastRotation = tr.rotation;
        lastFov = source.fieldOfView;
        lastRevision = circuit.Revision;
        valid = true;
    }

    void ReleaseTexture()
    {
        valid=false;
        Shader.SetGlobalFloat(Enabled,0);
        Shader.SetGlobalTexture(Reflection,(Texture)null);
        if (!target) return;
        target.Release();
        if (Application.isPlaying) Destroy(target);
        else DestroyImmediate(target);
        target=null;
    }

    public void Release()
    {
        ReleaseTexture();
        Shader.SetGlobalFloat(Enabled,0);
        if (!mirror) return;
        if (Application.isPlaying) Destroy(mirror.gameObject);
        else DestroyImmediate(mirror.gameObject);
        mirror=null;
    }
    void OnDisable() => Release();
}
