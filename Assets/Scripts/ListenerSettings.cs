using System;
using UnityEngine;

[CreateAssetMenu(menuName="Some Signal/Listener")]
public sealed class ListenerSettings : ScriptableObject
{
    public ListenerTuning tuning=new ListenerTuning();
#if UNITY_EDITOR
    void OnValidate()
    {
        if(tuning==null || !tuning.Valid())Debug.LogError("Invalid Listener tuning or missing/duplicate action",this);
    }
#endif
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

[Serializable]
public sealed class ListenerDisposition
{
    [Range(0,1)] public float curiosity=.73f,ownership=.55f,patience=.62f,aggression=.44f;
    [Range(0,1)] public float manipulation=.67f,territory=.56f,radio=.73f,neglect=.51f;
}
public sealed partial class ListenerTuning
{
    public ListenerDisposition personality=new ListenerDisposition();
    [Range(0,.35f)] public float variation=.17f;
    [Min(.5f)] public float emotionRise=12,emotionRecovery=36;
    [Range(0,1)] public float staticWeight=.65f,mistakeWeight=.49f,delayWeight=.32f,irritatedAt=.42f;
    [Range(0,1)] public float curiosityGain=.6f,attentionGain=.85f,anxietyGain=.67f;
    [Range(.1f,1)] public float hostilityLimit=.71f,patienceDrain=.75f,territoryGain=.8f;
    [Min(3)] public float recovery=21;
}

[Serializable]
public sealed class ListenerActionRule
{
    public ListenerAct action;
    [Range(0,1)] public float weight,attention;
    [Min(1)] public float cooldown,range;
    [Min(.1f)] public float duration;
    [Range(1,3)] public int cost;
    public ListenerActionRule(ListenerAct a,float w,float threshold,float delay,float time,float distance,int price=1)
    {action=a;weight=w;attention=threshold;cooldown=delay;duration=time;range=distance;cost=price;}
}
public sealed partial class ListenerTuning
{
    [Min(1)] public float decideEvery=3.6f,commit=12,deadline=54,reactionWindow=5;
    [Range(.05f,.95f)] public float ceiling=.72f,silence=.39f,learningWeight=.37f,echoPenalty=.7f;
    [Range(0,.25f)] public float variationInChoice=.075f,hysteresis=.11f;
    [Range(.1f,2)] public float testReaction=1,attract=1,influenceRadio=1,pressureGoal=1,observeGoal=1;
    public ListenerActionRule[] actions={
        new ListenerActionRule(ListenerAct.Knock,.71f,.14f,45,1,7),
        new ListenerActionRule(ListenerAct.Steps,.66f,.15f,65,3.6f,8),
        new ListenerActionRule(ListenerAct.Breath,.71f,.22f,74,4.8f,4),
        new ListenerActionRule(ListenerAct.Silhouette,.8f,.25f,83,12,8,3),
        new ListenerActionRule(ListenerAct.Receiver,.91f,.13f,49,2.1f,4),
        new ListenerActionRule(ListenerAct.Power,.71f,.24f,86,5.8f,9,2),
        new ListenerActionRule(ListenerAct.Glass,.73f,.25f,95,3.8f,3,2),
        new ListenerActionRule(ListenerAct.Lure,.64f,.16f,65,1.05f,7)};
}

public sealed partial class ListenerTuning
{
    [Min(1.6f)] public float exclusion=2.15f;
    [Min(.18f)] public float withdrawAfter=.67f;
    [Min(1)] public float relocateEvery=7;
    [Range(.05f,1)] public float minAperture=.36f;
}

public sealed partial class ListenerTuning
{
    [Range(.01f,.35f)] public float audibleVolume=.08f;
    [Min(.25f)] public float tuneDwell=1.1f;
    [Range(.01f,.25f)] public float interference=.11f;
}

public sealed partial class ListenerTuning
{
    [Range(.01f,.22f)] public float soundLevel=.125f;
    [Range(.02f,.32f)] public float dim=.16f;
}

public sealed partial class ListenerTuning
{
    [Min(.1f)] public float approachDistance=.65f;
    [Range(.25f,.98f)] public float reactionDot=.89f;
    [Range(1,3)] public int mobileBudget=3,desktopBudget=3;
    [Min(1)] public float acknowledgeSeconds=3.5f;
}

public sealed partial class ListenerTuning
{
    // Validate at scene construction and binding, never in an update loop.
    public bool Valid()
    {
        if(actions==null || actions.Length!=(int)ListenerAct.Count-1 || personality==null)return false;
        int mask=0;
        foreach(var r in actions)
        {
            if(r==null || r.action<=0 || r.action>=ListenerAct.Count || (mask&(1<<(int)r.action))!=0 ||
               !(r.weight>=0 && r.weight<=1 && r.attention>=0 && r.attention<=1 &&
                 r.duration>=.1f && r.range>=1 && r.cooldown>=1 && r.cost>=1 && r.cost<=3))return false;
            mask|=1<<(int)r.action;
        }
        return initialSilence>=2 && afterAnomaly>=1 && firstObservation>=4 &&
            desktopScan>=.08f && mobileScan>=.08f && economyScan>=.08f &&
            desktopBudget>=1 && desktopBudget<=3 && mobileBudget>=1 && mobileBudget<=3 &&
            decideEvery>=1 && commit>=1 && deadline>=commit && reactionWindow>=1 &&
            exclusion>=1.6f && relocateEvery>=1 && sightRange>=2 && hearingRange>=2 &&
            learningSeconds>=1 && habitDecay>=1 && staticTolerance>=1 && stagnation>=1 &&
            memoryLifetime>=15 && emotionRise>=.5f && emotionRecovery>=.5f &&
            recovery>=3 && ceiling>0 && ceiling<1 && soundLevel>=0 && soundLevel<=.22f;
    }
}
