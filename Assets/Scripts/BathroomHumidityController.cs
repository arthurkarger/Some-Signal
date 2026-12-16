using System;

// Scaled game seconds. Only the portion of a frame beyond ten seconds drives steam.
public sealed class BathroomHumidityController
{
    public bool Running { get; private set; }
    public double Seconds { get; private set; }
    public float Steam { get; private set; }
    public float Fog { get; private set; }
    public float Wet { get; private set; }
    public float Heat { get; private set; }
    public float RelativeHumidity => 48+50*Steam;
    public float Celsius => 19+8*Heat;
    public float Writing { get; private set; }
    public const float TextTime=7.6f, NumberStart=8.65f, Duration=11.9f;
    public bool Finished => Writing>=Duration;
    public void Toggle() { Running=!Running; Seconds=0; }
    static float Approach(float x,float target,double dt,float tau) =>
        (float)(target+(x-target)*Math.Exp(-dt/tau));

    public void Tick(double dt,float aperture)
    {
        if(!(dt>0)) return;
        if(Running) Seconds+=dt;
        double hot=Running?Math.Min(dt,Math.Max(0,Seconds-10)):0;
        float vent=1+.52f*aperture;
        Heat=Approach(Heat,Running?1:0,dt,Running?14:29/vent);
        Wet=Approach(Wet,Running?1:0,dt,Running?5:40);
        Steam=Approach(Steam,0,dt-hot,10/vent);
        Fog=Approach(Fog,0,dt-hot,21/vent);
        if(hot>0)
        {
            Steam=Approach(Steam,1,hot,4);
            double delay=Fog>=.52f?0:5*Math.Log((1-Fog)/.48);
            Fog=Approach(Fog,1,hot,5);
            Writing=Math.Min(Duration,Writing+(float)Math.Max(0,hot-delay));
        }
        if(Fog<.08f) Writing=0;
    }
    public void Clear()
    {
        Running=false; Seconds=0; Steam=Fog=Wet=Heat=Writing=0;
    }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    internal void Preview(float fog) { Running=true; Seconds=14; Steam=1; Fog=fog; Writing=0; }
#endif
}
