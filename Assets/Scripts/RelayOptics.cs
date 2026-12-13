using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// This scene is static. View changes are the only reason to refresh the planar reflection.
[RequireComponent(typeof(Camera))]
[DefaultExecutionOrder(100)]
public sealed class RelayOptics : MonoBehaviour
{
    [Serializable] public struct Probe
    {
        public Vector3 position, dc, x, y, z;
    }
    [Serializable] public sealed class Field { public Probe[] samples; }
    public Probe[] samples;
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

    void LateUpdate()
    {
        if (adjustments && samples != null && samples.Length != 0)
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
        float sum = 0, weights = 0;
        for (int i=0;i<samples.Length;i++)
        {
            var s = samples[i];
            float d2 = (origin-s.position).sqrMagnitude;
            if (d2 > 4) continue;
            float t = (1-d2*.25f)/(.125f+d2);
            float w = t*t;
            var incident = s.x*forward.x + s.y*forward.y + s.z*forward.z;
            sum += Mathf.Max(.004f,Vector3.Dot(s.dc+.58f*incident,Luma))*w;
            weights += w;
        }
        if (weights == 0) return .36f;
        return Mathf.Clamp(.38f+.29f*Mathf.Log(.078f/(sum/weights),2),.08f,.77f);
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
        if (valid && target && target.IsCreated() && width==target.width && height==target.height &&
            tr.position==lastPosition && tr.rotation==lastRotation && Mathf.Approximately(lastFov,source.fieldOfView)) return;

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
        mirror.cullingMask = source.cullingMask & ~floor.value;
        mirror.nearClipPlane = source.nearClipPlane;
        mirror.farClipPlane = source.farClipPlane;
        mirror.aspect = source.aspect;
        mirror.fieldOfView = source.fieldOfView;
        if (!RenderPipeline.SupportsRenderRequest(mirror,request)) return;
        RenderPipeline.SubmitRenderRequest(mirror,request);
        target.GenerateMips();
        Shader.SetGlobalMatrix(Projection,mirror.projectionMatrix*mirror.worldToCameraMatrix);
        Shader.SetGlobalTexture(Reflection,target);
        Shader.SetGlobalFloat(Enabled,1);
        lastPosition = tr.position;
        lastRotation = tr.rotation;
        lastFov = source.fieldOfView;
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
        if (!mirror) return;
        if (Application.isPlaying) Destroy(mirror.gameObject);
        else DestroyImmediate(mirror.gameObject);
        mirror=null;
    }
    void OnDisable() => Release();
}
