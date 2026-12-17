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
