using System;

public enum ListenerCue { None, Step, Door, Shower, Radio, PuzzleTry, PuzzleMiss, PuzzleSolved, Object, Presence, Water, PuzzleLeave, PuzzleResume }
public enum ListenerRoom { Unknown, Hall, Bend, Office, Bath }
public enum ListenerSight { Hidden, Peripheral, Glance, Direct }

public struct ListenerFrame
{
    public ListenerRoom room;
    public ListenerCue cue;
    public ListenerSight sight;
    public int target;
    public float confidence, speed, turn, sound, distance, focus, light;
    public bool staticNoise, listening, unusual, tuning, revisit, abandoned, investigating;
    public float strength,volume,frequency;
    public bool radioOn,acousticOnly;
}

public static class ListenerEvidence
{
    public static float Saturate(float x)=>Math.Max(0,Math.Min(x,1));
    public static float Heard(float intensity,float distance,float range,bool blocked,float aperture,float highHz)
    {
        float direct=Saturate(1-distance/Math.Max(.1f,range));
        float transfer=blocked?.12f+.26f*aperture+.13f*(1-Saturate(highHz/6000)):1;
        return Saturate(intensity*direct*transfer);
    }
    public static ListenerSight View(bool visible,float eccentricity,float seconds,float radius)
    {
        if(!visible) return ListenerSight.Hidden;
        if(eccentricity>radius) return ListenerSight.Peripheral;
        return seconds<.48f?ListenerSight.Glance:ListenerSight.Direct;
    }
}
