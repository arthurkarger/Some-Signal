using UnityEngine;
using UnityEngine.Rendering;

public static class PeripheralSpiritRules
{
    // Within 35 degrees of straight behind, measured in the floor plane.
    public static bool Behind(Vector3 forward,Vector3 delta)
    {
        forward.y=delta.y=0;
        return forward.sqrMagnitude>.0001f && delta.sqrMagnitude>=2.25f &&
            Vector3.Dot(forward.normalized,delta.normalized)<=-.819152f;
    }

    public static bool EntersView(Plane[] planes,Bounds body) =>
        GeometryUtility.TestPlanesAABB(planes,body);

    public const float VisibleDuration=1f;

    // Do not start the clock on a stray hair or silhouette at the screen edge.
    public static bool ReadableView(Vector3 viewport) =>
        viewport.z>0f && viewport.x>=.12f && viewport.x<=.88f &&
        viewport.y>=.08f && viewport.y<=.92f;

    public static bool ShouldVanish(bool seen,float elapsed) =>
        seen && elapsed>=VisibleDuration;
}

internal sealed class PeripheralSpirit
{
    // Office interior is x=6.75..10.65, z=6.34..10.38.
    // The points are away from the desk, chair, cabinet and door sweep.
    static readonly Vector3[] Points={
        new Vector3(7.28f,.015f,7.24f), new Vector3(7.36f,.015f,9.63f),
        new Vector3(10.18f,.015f,7.16f), new Vector3(9.03f,.015f,7.21f),
        new Vector3(7.85f,.015f,9.75f)
    };
    readonly HousePuzzle house;
    readonly CorridorWalk walk;
    readonly Camera camera;
    internal const int Layer = 26;
    readonly Plane[] planes=new Plane[6];
    readonly Renderer[] meshes;
    readonly GameObject root;
    readonly AudioSource breathing;
    readonly Transform tremorPivot;
    float tremorTime, tremorPhase;
    float eligibleTime, cooldown, scan, unseenTime, seenTime;
    Vector3 anchor;
    bool showing, seen;

    public PeripheralSpirit(HousePuzzle house,CorridorWalk walk,GameObject model)
    {
        this.house=house;
        this.walk=walk;
        camera=walk.view.GetComponent<Camera>();
        if (!model) model=Resources.Load<GameObject>("Paranormal/Spirit");
        if (!model || !camera) return;
        root=new GameObject("Peripheral spirit");
        root.SetActive(false);
        var body=Object.Instantiate(model,root.transform,false);
        meshes=body.GetComponentsInChildren<Renderer>(true);
        if (meshes.Length==0)
        {
            Object.Destroy(root);
            return;
        }
        // Original appearance/materials; normalize to human-scale floor contact.
        Bounds bounds=meshes[0].bounds;
        foreach (var mesh in meshes)
        {
            bounds.Encapsulate(mesh.bounds);
            mesh.gameObject.layer=Layer;
            mesh.shadowCastingMode=ShadowCastingMode.Off;
            mesh.receiveShadows=true;
        }
        if (bounds.size.y>.001f)
        {
            float scale=1.72f/bounds.size.y;
            body.transform.localScale*=scale;
            body.transform.localPosition-=new Vector3(bounds.center.x,bounds.min.y,bounds.center.z)*scale;
        }
        // The authored FBX is a static mesh. Shake around a floor-level
        // pivot, keeping the encounter anchor and spatial audio stationary.
        tremorPivot=new GameObject("Ouvinte tremor pivot").transform;
        tremorPivot.SetParent(root.transform,false);
        body.transform.SetParent(tremorPivot,false);
        foreach (var collider in body.GetComponentsInChildren<Collider>(true)) collider.enabled=false;
        foreach (var rb in body.GetComponentsInChildren<Rigidbody>(true))
        {
            rb.isKinematic=true;
            rb.detectCollisions=false;
        }
        foreach (var behaviour in body.GetComponentsInChildren<MonoBehaviour>(true)) behaviour.enabled=false;
        foreach (var audio in body.GetComponentsInChildren<AudioSource>(true)) audio.enabled=false;
        foreach (var light in body.GetComponentsInChildren<Light>(true)) light.enabled=false;
        foreach (var cam in body.GetComponentsInChildren<Camera>(true)) cam.enabled=false;
        foreach (var animator in body.GetComponentsInChildren<Animator>(true)) animator.enabled=false;
        // A separate source follows the spirit, not the player or the camera.
        // The dedicated mono clip takes priority; use an existing breath until it is imported.
        var breathClip=Resources.Load<AudioClip>("Audio/SpiritBreath");
        bool dedicated=breathClip!=null;
        if (!breathClip) breathClip=Resources.Load<AudioClip>("Audio/ParanormalBreath1");
        if (!breathClip) breathClip=Resources.Load<AudioClip>("Audio/ParanormalBreath2");
        if (breathClip)
        {
            var emitter=new GameObject("Spirit breathing");
            emitter.transform.SetParent(root.transform,false);
            emitter.transform.localPosition=Vector3.up*1.48f;
            breathing=emitter.AddComponent<AudioSource>();
            breathing.clip=breathClip;
            breathing.playOnAwake=false;
            breathing.loop=false;
            breathing.spatialBlend=1f;
            breathing.dopplerLevel=0f;
            breathing.rolloffMode=AudioRolloffMode.Linear;
            breathing.minDistance=.9f;
            breathing.maxDistance=6f;
            // Keep the breath barely audible, beneath the room ambience.
            breathing.volume=dedicated ? .055f : .032f;
        }
        Reset();
    }

    void TickTremor(float dt)
    {
        if (!tremorPivot || dt<=0f) return;
        tremorTime+=dt;
        float t=tremorTime;
        float p=tremorPhase;
        // Irregular bursts rather than a constant mechanical oscillation.
        float noise=Mathf.PerlinNoise(t*4.1f,p);
        float burst=Mathf.SmoothStep(.18f,1f,Mathf.InverseLerp(.35f,.72f,noise));
        float pitch=(Mathf.Sin(t*47f+p)*1.5f+Mathf.Sin(t*29f-p)*.8f)*burst;
        float yaw=(Mathf.Sin(t*61f+p)*3.5f+Mathf.Sin(t*37f+p*.6f)*1.7f)*burst;
        float roll=(Mathf.Sin(t*53f-p)*2.1f+Mathf.Sin(t*23f+p)*1.2f)*burst;
        // Brief, asymmetric spasms interrupt the smaller tremors.
        float jolt=Mathf.Pow(Mathf.Clamp01(Mathf.Sin(t*11.7f+p)),8f)*burst;
        tremorPivot.localRotation=Quaternion.Euler(pitch+jolt*1.2f,yaw-jolt*2f,roll+jolt*1.1f);
    }

    void ResetTremor()
    {
        tremorTime=0f;
        if (tremorPivot) tremorPivot.localRotation=Quaternion.identity;
    }

    static bool Inside(Vector3 p) => p.x>6.95f && p.x<10.55f && p.z>6.45f && p.z<10.25f;

    bool EntersView()
    {
        GeometryUtility.CalculateFrustumPlanes(camera,planes);
        foreach (var mesh in meshes)
            if (PeripheralSpiritRules.EntersView(planes,mesh.bounds)) return true;
        return false;
    }

    bool Visible(Vector3 p)
    {
        Vector3 eye=camera.transform.position;
        Vector3 delta=p-eye;
        if (!Physics.Raycast(eye,delta.normalized,out var hit,delta.magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) return true;
        return false;
    }

    bool Readable(Vector3 p) =>
        PeripheralSpiritRules.ReadableView(camera.WorldToViewportPoint(p)) && Visible(p);

    bool Candidate(Vector3 p)
    {
        if (!PeripheralSpiritRules.Behind(camera.transform.forward,p-camera.transform.position)) return false;
        if (Physics.CheckCapsule(p+Vector3.up*.30f,p+Vector3.up*1.48f,.24f,
            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) return false;
        Vector3 target=p+Vector3.up*1.36f;
        return Visible(target) && Visible(p+Vector3.up*.95f);
    }

    public void Tick(RadioCampaign game)
    {
        if (!root || !camera) return;
        float dt=Time.deltaTime;
        bool valid=game!=null && Application.isFocused && !AudioListener.pause && dt>0 &&
            Inside(walk.transform.position) && (!walk.receiver || !walk.receiver.Inspecting);
        if (showing)
        {
            // The encounter begins offscreen, but a turn toward it must reveal it.
            if (!valid || (walk.transform.position-root.transform.position).sqrMagnitude<.64f)
            {
                Hide();
                return;
            }
            TickTremor(dt);
            if (seen)
            {
                // One second from first readable view, independent of subsequent gaze.
                seenTime+=dt;
                if (PeripheralSpiritRules.ShouldVanish(seen,seenTime)) Hide();
                return;
            }
            bool inView=EntersView() && (Readable(anchor) || Readable(anchor-Vector3.up*.41f));
            if (inView)
            {
                // Charge only an encounter that actually reaches the player's view.
                if (!game.RecordSpiritSighting()) { Hide(); return; }
                seen=true;
                seenTime=0f;
                house.sound.Checkpoint();
            }
            else
            {
                unseenTime+=dt;
                if (unseenTime>=18f) Hide();
            }
            return;
        }
        if (!valid || !game.CanSeeSpirit) { eligibleTime=0; return; }
        cooldown=Mathf.Max(0,cooldown-dt);
        eligibleTime+=dt;
        if (cooldown>0 || eligibleTime<4f) return;
        scan-=dt;
        if (scan>0) return;
        scan=.20f;
        int start=Random.Range(0,Points.Length);
        for(int i=0;i<Points.Length;i++)
        {
            Vector3 p=Points[(start+i)%Points.Length];
            if (!Candidate(p)) continue;
            Vector3 toward=walk.transform.position-p;
            toward.y=0;
            root.transform.SetPositionAndRotation(p,Quaternion.LookRotation(toward.normalized,Vector3.up));
            anchor=p+Vector3.up*1.36f;
            root.SetActive(true);
            // Check the actual transformed meshes, including hair and skirt,
            // before arming an encounter.
            if (EntersView())
            {
                root.SetActive(false);
                continue;
            }
            ResetTremor();
            tremorPhase=Mathf.Repeat(Time.unscaledTime*.731f+start*3.17f,83f);
            showing=true;
            seen=false;
            unseenTime=seenTime=0;
            if (breathing) breathing.Play();
            return;
        }
    }

    // Same pooled, non-colliding Ouvinte and reflection exclusions as the original encounters.
    MaterialPropertyBlock pose;
    float headYaw;
    internal bool Present(Vector3 foot,Vector3 toward)
    {
        if(!root || root.activeSelf || !ListenerSpace.Clear(foot))return false;
        toward.y=0;
        if(toward.sqrMagnitude<1)return false;
        root.transform.SetPositionAndRotation(foot,Quaternion.LookRotation(toward,Vector3.up));
        ResetTremor();
        root.SetActive(true);
        if(EntersView()) {root.SetActive(false);return false;}
        if(pose==null)pose=new MaterialPropertyBlock();
        headYaw=0;
        return true;
    }

    internal bool Pose(float seconds,float strain)
    {
        if(!root || !root.activeSelf)return false;
        Vector3 gaze=camera.transform.position-root.transform.position;
        if(gaze.sqrMagnitude<1.5f)return false;
        float yaw=Mathf.Clamp(Vector3.SignedAngle(root.transform.forward,gaze,Vector3.up),-14,14);
        var rest=Quaternion.Euler(-.85f+Mathf.Sin(seconds*1.57f)*.42f,yaw*.3f,
            Mathf.Sin(seconds*.91f)*(.6f+strain*1.1f));
        tremorPivot.localRotation=Quaternion.Slerp(tremorPivot.localRotation,rest,1-Mathf.Exp(-4*Time.deltaTime));
        headYaw=Mathf.Lerp(headYaw,yaw*.7f+1.2f*Mathf.Sin(seconds*.72f),1-Mathf.Exp(-6*Time.deltaTime));
        var pivot=tremorPivot.TransformPoint(Vector3.up*1.42f);
        pose.SetVector("_ListenerNeck",new Vector4(pivot.x,pivot.y,pivot.z,headYaw*Mathf.Deg2Rad));
        foreach(var mesh in meshes)if(mesh)mesh.SetPropertyBlock(pose);
        return true;
    }
    internal void Retire()
    {
        if(pose!=null && meshes!=null)foreach(var mesh in meshes)if(mesh)mesh.SetPropertyBlock(null);
        if(root)root.SetActive(false);
        ResetTremor();
    }

    void Hide()
    {
        bool wasSeen=seen;
        showing=seen=false;
        ResetTremor();
        if (breathing) breathing.Stop();
        if (root) root.SetActive(false);
        eligibleTime=scan=unseenTime=seenTime=0;
        cooldown=wasSeen?Random.Range(24f,42f):Random.Range(4f,7f);
    }

    public void Reset()
    {
        Hide();
        cooldown=Random.Range(4f,9f);
    }

    public void Dispose()
    {
        if (breathing) breathing.Stop();
        if (root) Object.Destroy(root);
    }
}
