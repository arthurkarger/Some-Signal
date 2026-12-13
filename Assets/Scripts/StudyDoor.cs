using UnityEngine;

// Rotates around the existing hinge line. The collider belongs to the leaf,
// so the same world-space ray works from either room at every angle.
[DefaultExecutionOrder(-40)]
public sealed class StudyDoor : MonoBehaviour
{
    public BoxCollider slab, knob;
    public CharacterController player;
    public AudioSource latch, hinge, room;
    public AudioClip release, catchSound;
    public AudioLowPassFilter filter;
    public AudioReverbZone reverb;
    public OcclusionPortal portal;
    float progress;
    bool opening, moving;
    public float Interior { get; private set; }
    public float Aperture => Mathf.SmoothStep(0,1,progress);
    public float Transmission => Mathf.Lerp(.09f,1f,Mathf.Sqrt(Aperture));

    public bool Interact(Ray ray)
    {
        if (!Physics.Raycast(ray, out var hit, 2.3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            || hit.collider.transform != transform) return false;
        opening = !opening;
        if (Application.isPlaying && progress == 0 && opening) latch.PlayOneShot(release,.74f);
        return true;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        Advance(dt);
        float side = Mathf.InverseLerp(6.44f,6.91f,player.transform.position.x);
        Interior = Mathf.Lerp(Interior,Mathf.SmoothStep(0,1,side),1-Mathf.Exp(-6*dt));
        float gain = Mathf.Lerp(Transmission,1,Interior);
        filter.cutoffFrequency = Mathf.Lerp(520,10500,gain*gain);
        room.volume = .092f*gain;
        reverb.enabled = Interior > .05f;
    }

    // Check the capsule against the next pose in leaf coordinates. Two-degree
    // substeps and a margin cover the arc even when a frame stalls.
    static float Separation(Vector3 point, BoxCollider shape)
    {
        Vector3 delta = point - shape.center;
        float x = Mathf.Max(0,Mathf.Abs(delta.x)-shape.size.x*.5f);
        float z = Mathf.Max(0,Mathf.Abs(delta.z)-shape.size.z*.5f);
        return x*x+z*z;
    }

    float Clearance(Vector3 point) => Mathf.Min(Separation(point,slab),Separation(point,knob));

    public void Advance(float dt)
    {
        float target = opening ? 1f : 0f;
        if (progress == target || dt <= 0) return;
        float next = Mathf.MoveTowards(progress,target,Mathf.Min(dt,.1f)/1.06f);
        while (progress != next)
        {
            float p = Mathf.MoveTowards(progress,next,.013f);
            var rotation = Quaternion.Euler(0,-94f*Mathf.SmoothStep(0,1,p),0);
            Vector3 local = Quaternion.Inverse(rotation)*(player.transform.position-transform.position);
            float radius = player.radius+.022f;
            float clearance = Clearance(local);
            if (clearance < radius*radius)
            {
                // A player touching a closed leaf must still be able to push it away.
                Vector3 last = transform.InverseTransformPoint(player.transform.position);
                if (clearance <= Clearance(last))
                {
                    if (moving && Application.isPlaying) hinge.Stop();
                    if (moving) Physics.SyncTransforms();
                    moving = false;
                    return;
                }
            }
            if (!moving && Application.isPlaying) hinge.Play();
            moving = true;
            progress = p;
            transform.rotation = rotation;
            portal.open = progress > 0;
        }
        Physics.SyncTransforms();
        if (progress == target)
        {
            moving = false;
            if (Application.isPlaying)
            {
                hinge.Stop();
                if (!opening) latch.PlayOneShot(catchSound);
            }
        }
    }
}
