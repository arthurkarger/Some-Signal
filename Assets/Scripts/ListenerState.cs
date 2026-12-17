using System;
using UnityEngine;

public enum ListenerPhase { Dormant, Quiet, Anomaly, Observing }

[Serializable]
public sealed partial class ListenerRecord
{
    public int version=1;
    public string campaign;
    public ListenerPhase phase;
    public float elapsed;
    public bool Advance(float dt,ListenerTuning t)
    {
        if(dt<=0 || phase==ListenerPhase.Observing || phase==ListenerPhase.Dormant) return false;
        elapsed+=dt;
        if(elapsed<(phase==ListenerPhase.Quiet?t.initialSilence:t.afterAnomaly)) return false;
        phase++;
        elapsed=0;
        return true;
    }
}

public sealed partial class RadioCampaign
{
    internal ListenerRecord Listener {get;private set;}
    bool rehearsal;
    internal void IsolateRehearsal(){ rehearsal=true;Listener=null; }
    internal bool OwnsListener(RadioCampaign live) =>
        !rehearsal && ReferenceEquals(this,live) && Complete && Heard && Revealed &&
        Progress==Step.Unlocked && Listener!=null && Listener.campaign==Seed;
    internal void ChangedListener() { if(OwnsListener(this)) Dirty=true; }

    void BeginListener(bool resume)
    {
        if(rehearsal || !Complete || Listener!=null) return;
        Listener=new ListenerRecord{campaign=Seed,phase=resume?ListenerPhase.Observing:ListenerPhase.Quiet};
        Dirty=true;
    }
    void RestoreListener(string payload)
    {
        if(!Complete) return;
        if(!string.IsNullOrEmpty(payload))
        {
            try
            {
                var data=JsonUtility.FromJson<ListenerRecord>(payload);
                if(data!=null && data.campaign==Seed && data.version==1 &&
                    data.phase>=ListenerPhase.Quiet && data.phase<=ListenerPhase.Observing &&
                    data.elapsed>=0 && data.elapsed<86400) Listener=data;
            }
            catch(Exception e) when (!(e is OutOfMemoryException)) { /* Only the optional block is unreadable. */ }
        }
        // Legacy completions already received the reward. Never replay the initial anomaly.
        if(Listener==null) BeginListener(true);
    }
}
