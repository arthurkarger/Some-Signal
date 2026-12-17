using UnityEngine;

// Use the actual player capsule and lens for the whole shot, including the last
// pose, so normal movement resumes without a camera switch or a teleport.
public sealed partial class CorridorWalk
{
    bool inEntry;
    float controlWeight=1;
    Vector3 entryFeet,entryEye;
    Quaternion entryLook;
    internal bool InEntry=>inEntry;
    internal void BeginEntry()
    {
        entryFeet=transform.position;
        entryEye=view.position-transform.position;
        entryLook=view.rotation;
        inEntry=true;
        promptVisible=false;
        promptAlpha=0;
        ResetTouch();
        motion.Reset();
        vertical=0;
        if(stepSource)stepSource.Stop();
    }
    internal void FrameEntry(double clock)
    {
        float t=(float)clock;
        float approach=EntryMotion.Ease(clock,0,EntryMotion.Approach);
        float peek=EntryMotion.Ease(clock,4.18,7.61);
        float settle=EntryMotion.Ease(clock,7.75,EntryMotion.Duration);
        float tremor=approach*(1-settle);
        float breath=Mathf.Sin(2.04f*t+.32f*Mathf.Sin(t*.77f));
        float shake=Mathf.Sin(26.9f*t)+.43f*Mathf.Sin(43.1f*t);
        // A player pressed against the jamb leans down instead of stepping back.
        Vector3 close=new Vector3(-.205f,0,Mathf.Min(.565f,entryFeet.z));
        Vector3 feet=Vector3.Lerp(entryFeet,close,approach);
        feet.x+=.085f*peek+.12f*settle;
        feet.z=Mathf.Lerp(feet.z,.34f,settle);
        Vector3 delta=feet-transform.position;
        delta.y=-.8f*Mathf.Min(.1f,Time.deltaTime);
        body.Move(delta);

        Vector3 eye=Vector3.Lerp(entryEye,eyeAnchor,approach);
        eye+=new Vector3(.006f*breath+.00115f*shake,
            -.208f+.0085f*breath+.00081f*shake,-.046f-.003f*breath)*tremor;
        Vector3 aim=Vector3.Lerp(new Vector3(-.389f,1.047f,.108f),new Vector3(-.215f,1.25f,-.66f),peek);
        aim=Vector3.Lerp(aim,new Vector3(0,.72f,-3.85f),settle);
        Quaternion gaze=Quaternion.LookRotation(aim-transform.position-eye);
        gaze=Quaternion.Slerp(entryLook,gaze,approach)*
            Quaternion.Euler(tremor*(.12f*breath+.037f*shake),tremor*.076f*Mathf.Sin(t*11.3f),
                tremor*(-.71f+.18f*breath+.039f*shake));
        yaw=gaze.eulerAngles.y;
        pitch=Mathf.Clamp(Mathf.DeltaAngle(0,gaze.eulerAngles.x),-82f,82f);
        transform.rotation=Quaternion.Euler(0,yaw,0);
        view.SetPositionAndRotation(transform.position+eye,gaze);
    }
    internal void EndEntry()
    {
        inEntry=false;
        suspended=false;
        controlWeight=0;
        ResetTouch();
        motion.Reset();
        if(body && view)ApplyPose();
    }
}
