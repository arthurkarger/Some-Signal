using UnityEngine;

// Floor anchors in the generated house. Sound and hidden attention use the same topology.
internal sealed class ListenerSpace
{
    static readonly Vector3[] points={
        new Vector3(-.36f,.015f,1.14f),new Vector3(.46f,.015f,3.77f),
        new Vector3(.41f,.015f,5.62f),new Vector3(-.48f,.015f,7.15f),
        new Vector3(.52f,.015f,8.72f),new Vector3(2.17f,.015f,7.93f),
        new Vector3(4.83f,.015f,8.72f),new Vector3(6.13f,.015f,8.11f),
        new Vector3(7.35f,.015f,7.3f),new Vector3(7.44f,.015f,9.61f),
        new Vector3(9.11f,.015f,7.19f),new Vector3(10.16f,.015f,7.26f),
        new Vector3(1.68f,.015f,5.52f),new Vector3(2.46f,.015f,4.55f),
        new Vector3(1.55f,.015f,4.32f),new Vector3(7.31f,.015f,8.07f)
    };
    readonly HousePuzzle h;
    readonly Camera camera;
    readonly ListenerTuning tuning;
    readonly Plane[] planes=new Plane[6];
    internal static int Count=>points.Length;
    internal static Vector3 Foot(int index)=>points[index];
    internal static Vector3 Eye(int index)=>points[index]+Vector3.up*1.47f;
    internal ListenerSpace(HousePuzzle house,ListenerTuning config)
    {h=house;camera=h.steam.view;tuning=config;}
    bool Connected(ListenerRoom a,ListenerRoom b)
    {
        if(a==b)return true;
        if((a==ListenerRoom.Office || b==ListenerRoom.Office) && h.office.Aperture<tuning.minAperture)return false;
        if((a==ListenerRoom.Bath || b==ListenerRoom.Bath) && h.bath.Aperture<tuning.minAperture)return false;
        return true;
    }
    internal static bool Clear(Vector3 p) =>
        !Physics.CheckCapsule(p+Vector3.up*.34f,p+Vector3.up*1.43f,.305f,
            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
    internal float Exposure(int i)
    {
        Vector3 p=Eye(i);
        var room=ListenerPerception.Room(p);
        if(room==ListenerRoom.Office || room==ListenerRoom.Bath)return h.circuit.roomPower;
        return Mathf.Clamp01(h.circuit.SampleIndirect(p,Vector3.up*.5f).magnitude*3);
    }
    internal int Find(int previous,float range,bool visibleBody,bool behind,Vector3? trace=null)
    {
        Transform eye=camera.transform;
        GeometryUtility.CalculateFrustumPlanes(camera,planes);
        var here=ListenerPerception.Room(eye.position);
        float best=-1;
        int chosen=-1;
        for(int k=1;k<=Count;k++)
        {
            int i=(previous+k+Count)%Count;
            if(i==previous)continue;
            Vector3 point=Eye(i),delta=point-eye.position;
            float d=delta.magnitude;
            if(d<tuning.exclusion || d>range)continue;
            var there=ListenerPerception.Room(point);
            if(!Connected(here,there))continue;
            float facing=Vector3.Dot(delta/d,eye.forward);
            if(behind && facing>-.24f)continue;
            if(GeometryUtility.TestPlanesAABB(planes,new Bounds(points[i]+Vector3.up*.88f,new Vector3(.8f,1.8f,.8f))))continue;
            float score=(1-d/range)*.42f+.22f*(1-facing)+(there==here?.04f:.24f);
            if(trace.HasValue)
            {
                float offset=Vector3.Distance(trace.Value,point);
                if(offset>tuning.hearingRange)continue;
                score=.2f*score+.8f*(1-offset/tuning.hearingRange);
            }
            if(score+.15f<=best || !Clear(points[i]))continue;
            if(visibleBody)
            {
                if(Physics.Linecast(eye.position,point,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                float light=Exposure(i);
                if(light<.015f)continue;
                score+=.15f*(1-light);
            }
            if(score>best){best=score;chosen=i;}
        }
        return chosen;
    }
}
