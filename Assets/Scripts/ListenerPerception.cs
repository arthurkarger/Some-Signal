using UnityEngine;

internal sealed class ListenerPerception
{
    internal struct Noise
    {
        public Vector3 origin;
        public ListenerCue kind;
        public float level,remaining,low,high;
    }
    readonly Noise[] inbox=new Noise[12];
    readonly HousePuzzle house;
    readonly Camera camera;
    readonly ListenerTuning config;
    readonly Bounds[] interests;
    Vector3 lastPosition,lastForward;
    int next,interest;
    float gaze,dwell;
    internal Vector3 Observer {get;private set;}
    internal Vector3 LastSound {get;private set;}
    internal ListenerPerception(HousePuzzle h,ListenerTuning t)
    {
        house=h;config=t;camera=h.steam.view;
        interests=new[]{h.steam.glass.bounds,h.sound.radio.receiver.bounds,h.bath.knob.bounds,
            h.office.knob.bounds,h.steam.tap.bounds};
        Observer=new Vector3(1.86f,1.52f,4.27f);
        lastPosition=camera.transform.position;lastForward=camera.transform.forward;
    }
    internal static ListenerRoom Room(Vector3 p) =>
        ParanormalAudio.InsideBathroom(p)?ListenerRoom.Bath:p.x>6.73f?ListenerRoom.Office:
        p.z>7.4f?ListenerRoom.Bend:ListenerRoom.Hall;

    internal void Emit(ListenerCue kind,Vector3 p,float level,float duration,float low,float high)
    {
        inbox[next]=new Noise{origin=p,level=level,kind=kind,remaining=duration,low=low,high=high};
        next=(next+1)%inbox.Length;
    }
    static bool Blocked(Vector3 a,Vector3 b)
    {
        Vector3 v=b-a;
        return v.sqrMagnitude>.09f && Physics.Raycast(a,v.normalized,v.magnitude-.28f,
            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
    }
    internal void MoveEar(Vector3 origin) { Observer=origin; }
    internal ListenerFrame Sample(float dt,bool visibleBody)
    {
        var f=new ListenerFrame();
        var eye=camera.transform.position;
        var forward=camera.transform.forward;
        f.distance=Vector3.Distance(Observer,eye);
        bool seen=f.distance<config.sightRange && !Blocked(Observer,eye);
        float strongest=0;
        int picked=-1;
        for(int i=0;i<inbox.Length;i++)
        {
            var n=inbox[i];
            if(n.remaining<=0) continue;
            float d=Vector3.Distance(Observer,n.origin);
            float weight=ListenerEvidence.Heard(n.level,d,config.hearingRange,false,0,n.high);
            if(weight>strongest){strongest=weight;picked=i;}
            inbox[i].remaining-=dt;
        }
        if(picked>=0)
        {
            var n=inbox[picked];
            float pass=Room(n.origin)==ListenerRoom.Office?house.office.Aperture:house.bath.Aperture;
            f.sound=ListenerEvidence.Heard(n.level,Vector3.Distance(Observer,n.origin),config.hearingRange,
                Blocked(Observer,n.origin),pass,n.high);
            if(f.sound>=config.detectionFloor)
            {
                f.cue=n.kind;
                LastSound=n.origin;
                f.room=Room(n.origin);
                inbox[picked].remaining=0;
            }
        }
        f.confidence=seen?Mathf.Clamp01(1-.5f*f.distance/config.sightRange):f.sound;
        if(seen)
        {
            f.room=Room(eye);
            f.speed=Vector3.Distance(lastPosition,eye)/dt;
            f.turn=Vector3.Angle(lastForward,forward);
            interests[2]=house.bath.knob.bounds;
            interests[3]=house.office.knob.bounds;
            int best=0;
            float alignment=.972f;
            for(int i=0;i<interests.Length;i++)
            {
                var delta=interests[i].center-eye;
                if(delta.sqrMagnitude>18) continue;
                float dot=Vector3.Dot(forward,delta.normalized);
                if(dot>alignment){best=i+1;alignment=dot;}
            }
            if(best!=0 && Blocked(eye,interests[best-1].center)) best=0;
            dwell=best!=0 && best==interest?dwell+dt:0;
            f.target=interest=best;
            f.focus=dwell;
        }
        else {interest=0;dwell=0;}
        var projected=camera.WorldToViewportPoint(Observer);
        bool onScreen=seen && projected.z>0 && projected.x>=0 && projected.x<=1 && projected.y>=0 && projected.y<=1;
        float eccentricity=new Vector2(projected.x-.5f,projected.y-.5f).magnitude;
        gaze=onScreen && eccentricity<=config.gazeRadius?gaze+dt:0;
        f.sight=ListenerEvidence.View(onScreen,eccentricity,gaze,config.gazeRadius);
        f.light=house.circuit.roomPower;
        lastPosition=eye;lastForward=forward;
        return f;
    }
}
