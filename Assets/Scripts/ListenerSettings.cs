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
