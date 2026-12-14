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

    // Once genuinely seen, vanish only when the player looks away.
    public static bool ShouldVanish(bool seen,bool inView) => seen && !inView;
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
    float eligibleTime, cooldown, scan, unseenTime;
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
        Reset();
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
            bool inView=EntersView() && (Visible(anchor) || Visible(anchor-Vector3.up*.41f));
            if (PeripheralSpiritRules.ShouldVanish(seen,inView))
            {
                Hide();
                return;
            }
            if (!seen && inView)
            {
                // Charge only an encounter that actually reaches the player's view.
                if (!game.RecordSpiritSighting()) { Hide(); return; }
                seen=true;
                house.sound.Checkpoint();
            }
            else if (!seen)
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
            showing=true;
            seen=false;
            unseenTime=0;
            return;
        }
    }

    void Hide()
    {
        bool wasSeen=seen;
        showing=seen=false;
        if (root) root.SetActive(false);
        eligibleTime=scan=unseenTime=0;
        cooldown=wasSeen?Random.Range(24f,42f):Random.Range(4f,7f);
    }

    public void Reset()
    {
        Hide();
        cooldown=Random.Range(4f,9f);
    }

    public void Dispose()
    {
        if (root) Object.Destroy(root);
    }
}
