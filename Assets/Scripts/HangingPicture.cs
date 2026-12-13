using UnityEngine;

// The existing mouldings, mount and print all move as one rigid body.
public sealed class HangingPicture : MonoBehaviour
{
    public string id;
    public Vector3 mount;
    public Quaternion orientation;
    public Rigidbody body;
    public BoxCollider box;
    public AudioSource impact;
    public Renderer[] finishes;
    public Renderer backing,wall;
    float lastImpact;

    public void Hang(CharacterController player)
    {
        body.collisionDetectionMode=CollisionDetectionMode.Discrete;
        body.isKinematic=true;
        body.useGravity=false;
        body.interpolation=RigidbodyInterpolation.None;
        transform.SetPositionAndRotation(mount,orientation);
        body.position=mount;
        body.rotation=orientation;
        Physics.IgnoreCollision(box,player,true);
        wall.enabled=backing.enabled=false;
        foreach (var finish in finishes) finish.SetPropertyBlock(null);
        lastImpact=-1;
    }

    public void Drop(bool restore,RelayCircuit circuit,Renderer key)
    {
        Vector3 forward=orientation*Vector3.forward;
        // The old static UV2 has the shadow of the painting baked into it.
        // Relight both the exposed plaster and the detached surfaces from the house probes.
        var props=new MaterialPropertyBlock();
        void Light(Vector3 point,Vector3 normal)
        {
            Vector3 e=circuit.SampleIndirect(point,normal);
            props.SetVector("_Loose",new Vector4(e.x,e.y,e.z,1));
        }
        Light(mount+forward*.16f,forward);
        wall.SetPropertyBlock(props);
        key.SetPropertyBlock(props);
        wall.enabled=backing.enabled=true;
        Vector3 landing=mount+forward*(box.size.y*.5f+.089f);
        landing.y=box.size.z*.5f+.002f;
        Light(landing+Vector3.up*.12f,Vector3.up);
        foreach (var finish in finishes) finish.SetPropertyBlock(props);
        backing.SetPropertyBlock(props);
        if (restore)
        {
            // Resume on the boards even if the player quit during the fall.
            body.position=landing;
            body.rotation=orientation*Quaternion.Euler(-90,0,-4);
            transform.SetPositionAndRotation(body.position,body.rotation);
            return;
        }
        body.isKinematic=false;
        body.useGravity=true;
        body.interpolation=RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
        body.linearVelocity=forward*.92f;
        body.angularVelocity=orientation*new Vector3(-2.55f,.16f,.09f);
        body.WakeUp();
    }

    void OnCollisionEnter(Collision hit)
    {
        if (!Application.isPlaying || body.isKinematic || Time.time-lastImpact<.072f) return;
        float speed=hit.relativeVelocity.magnitude;
        if (speed<.42f) return;
        lastImpact=Time.time;
        impact.pitch=Mathf.Lerp(1.14f,.94f,Mathf.Clamp01(speed/5));
        impact.PlayOneShot(impact.clip,Mathf.Clamp01(speed*.19f));
    }
}
