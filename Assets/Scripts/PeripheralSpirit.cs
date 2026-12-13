using UnityEngine;
using UnityEngine.Rendering;

// Pure gaze rules are shared with editor tests. Angles are signed horizontally;
// viewport bands adapt to both widescreen mobile and desktop aspect ratios.
public static class PeripheralSpiritRules
{
    public static bool InPeripheral(float angle,float x) =>
        Mathf.Abs(angle)>=18f && Mathf.Abs(angle)<=65f && (x>=.06f && x<=.20f || x>=.80f && x<=.94f);

    public static bool ShouldVanish(float initial,float current,float x) =>
        Mathf.Abs(current)<=Mathf.Abs(initial)-2.5f || Mathf.Sign(initial)!=Mathf.Sign(current) ||
        x<.025f || x>.975f || (x>.23f && x<.77f);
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
    readonly RelayOptics optics;
    readonly GameObject root;
    float eligibleTime, cooldown, scan, life, entryAngle;
    Vector3 anchor;
    bool showing;

    public PeripheralSpirit(HousePuzzle house,CorridorWalk walk,GameObject model,RelayOptics optics)
    {
        this.house=house;
        this.walk=walk;
        this.optics=optics;
        camera=walk.view.GetComponent<Camera>();
        if (!model) model=Resources.Load<GameObject>("Paranormal/Spirit");
        if (!model || !camera) return;
        root=new GameObject("Peripheral spirit");
        root.SetActive(false);
        var body=Object.Instantiate(model,root.transform,false);
        var meshes=body.GetComponentsInChildren<Renderer>(true);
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

    float Angle(Vector3 p)
    {
        Vector3 d=camera.transform.InverseTransformPoint(p);
        return Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg;
    }

    bool Visible(Vector3 p)
    {
        Vector3 eye=camera.transform.position;
        Vector3 delta=p-eye;
        if (!Physics.Raycast(eye,delta.normalized,out var hit,delta.magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) return true;
        return false;
    }

    bool Candidate(Vector3 p,out float angle)
    {
        angle=0;
        if ((p-walk.transform.position).sqrMagnitude<1.5f*1.5f) return false;
        if (Physics.CheckCapsule(p+Vector3.up*.30f,p+Vector3.up*1.48f,.24f,
            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) return false;
        Vector3 target=p+Vector3.up*1.36f;
        Vector3 uv=camera.WorldToViewportPoint(target);
        angle=Angle(target);
        if (uv.z<=0 || uv.y<.15f || uv.y>.85f || !PeripheralSpiritRules.InPeripheral(angle,uv.x)) return false;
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
            life-=dt;
            Vector3 uv=camera.WorldToViewportPoint(anchor);
            if (!valid || life<=0 || uv.z<=0 || uv.y<.04f || uv.y>.96f ||
                PeripheralSpiritRules.ShouldVanish(entryAngle,Angle(anchor),uv.x) || !Visible(anchor))
                Hide();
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
            if (!Candidate(p,out float angle)) continue;
            if (!game.RecordSpiritSighting()) return;
            Vector3 toward=walk.transform.position-p;
            toward.y=0;
            root.transform.SetPositionAndRotation(p,Quaternion.LookRotation(toward.normalized,Vector3.up));
            anchor=p+Vector3.up*1.36f;
            entryAngle=angle;
            life=Random.Range(.75f,1.25f);
            showing=true;
            root.SetActive(true);
            if (optics) optics.InvalidateReflection();
            house.sound.Checkpoint();
            return;
        }
    }

    void Hide()
    {
        showing=false;
        if (root) root.SetActive(false);
        if (optics) optics.InvalidateReflection();
        eligibleTime=scan=0;
        cooldown=Random.Range(24f,42f);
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
