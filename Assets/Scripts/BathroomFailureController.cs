using System;

[Serializable]
public sealed class BathroomFailureController
{
    public bool intensify=true;
    [UnityEngine.Range(2,8)] public float seconds=4.1f;
    [UnityEngine.Range(0,1)] public float extraSeconds=.65f;
    [UnityEngine.Range(.1f,.56f)] public float loss=.36f;
    [UnityEngine.Range(0,.14f)] public float extraLoss=.09f;
    [UnityEngine.Range(.01f,.22f)] public float volume=.085f;
    [UnityEngine.Range(.2f,1)] public float approach=.61f;
    [UnityEngine.Range(0,.25f)] public float extraApproach=.17f;
    [UnityEngine.Range(.08f,.35f)] public float eraseAt=.22f;
    [UnityEngine.Range(.5f,.85f)] public float returnAt=.70f;
    float clock,duration;
    int tier;
    public bool Active => duration>0;
    public float Dimming { get; private set; }
    public bool Hidden { get; private set; }
    public float Near { get; private set; }
    public float Breath { get; private set; }

    public void Begin(int errors)
    {
        if(Active) return;
        tier=intensify?Math.Min(2,Math.Max(0,errors-1)):0;
        duration=Math.Max(2,Math.Min(10,seconds+tier*extraSeconds));
        clock=0;
    }
    static float Smooth(float x)
    {
        x=Math.Min(1,Math.Max(0,x)); return x*x*(3-2*x);
    }
    public void Tick(float dt)
    {
        if(!Active) return;
        clock+=dt;
        if(clock>=duration) { Clear(); return; }
        float t=clock/duration;
        float envelope=Smooth(t/.31f)*Smooth((1-t)/.28f);
        Dimming=Math.Min(.65f,envelope*(loss+tier*extraLoss)*(1+.033f*(float)Math.Sin(clock*6.4)));
        Hidden=t>=eraseAt && t<returnAt;
        Near=Smooth(t/.73f)*Math.Min(1,approach+extraApproach*tier);
        Breath=volume*(.43f+.7f*Near)*envelope;
    }
    public void Clear()
    {
        duration=clock=Dimming=Near=Breath=0;
        Hidden=false;
    }
}
