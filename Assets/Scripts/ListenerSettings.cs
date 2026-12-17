using System;
using UnityEngine;

[CreateAssetMenu(menuName="Some Signal/Listener")]
public sealed class ListenerSettings : ScriptableObject
{
    public ListenerTuning tuning=new ListenerTuning();
}

[Serializable]
public sealed partial class ListenerTuning
{
    [Min(2)] public float initialSilence=13;
    [Min(1)] public float afterAnomaly=7;
    [Min(4)] public float firstObservation=16;
}

public sealed partial class ListenerTuning
{
    [Min(.08f)] public float desktopScan=.16f,mobileScan=.23f,economyScan=.36f;
    [Min(2)] public float sightRange=9,hearingRange=12;
    [Range(.02f,.4f)] public float gazeRadius=.14f;
    [Range(.02f,.5f)] public float detectionFloor=.09f;
}

public sealed partial class ListenerTuning
{
    [Min(1)] public float learningSeconds=14,habitDecay=120,staticTolerance=22,stagnation=75;
    [Min(.2f)] public float studyObject=1.1f,repeatWindow=12;
    [Min(10)] public float turnThreshold=68;
}

public sealed partial class ListenerTuning
{
    [Min(15)] public float memoryLifetime=720;
    [Range(.05f,.8f)] public float reinforcement=.33f;
    [Min(2)] public float mergeWindow=45;
}
