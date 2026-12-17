using System;

// The optional payload has its own validation boundary. Never discard the FM save for bad AI data.
public sealed partial class ListenerRecord
{
    public bool initialized;
    static bool Valid(float x,float max=100000000)=>x>=0 && x<=max;
    static bool Normal(float x)=>Valid(x,1);
    static bool ActionId(ListenerAct a)=>a>=0 && a<ListenerAct.Count;
    static bool RoomId(ListenerRoom r)=>r>=0 && r<=ListenerRoom.Bath;
    static bool Length(Array a,int count)=>a!=null && a.Length==count;
    internal bool SoundData(string seed)
    {
        if(version!=1 || campaign!=seed || phase<ListenerPhase.Quiet || phase>ListenerPhase.Observing ||
           !Valid(elapsed,86400) || !Valid(clock) || !Normal(pressure) || !Valid(quiet,3600) || !RoomId(room))return false;
        // Inline Unity objects can be deserialized as empty instances, even when saved as null.
        if(!initialized)
        {
            traits=null;mood=null;history=null;progress=null;profile=null;
            return true;
        }
        if(phase!=ListenerPhase.Observing || traits==null || mood==null || profile==null || history==null ||
            progress==null || randomState==0)return false;
        var p=profile;
        if(!Length(p.seconds,5) || !Length(p.visits,5) || !Length(p.inspections,6) ||
            !Length(history.memories,24) || !Length(history.evidence,(int)ListenerAct.Count) ||
            !Length(history.response,(int)ListenerAct.Count) || !Length(progress.availableAt,(int)ListenerAct.Count))
            return false;
        foreach(float x in p.seconds)if(!Valid(x))return false;
        foreach(int x in p.visits)if(x<0)return false;
        foreach(int x in p.inspections)if(x<0)return false;
        foreach(float x in history.evidence)if(!Normal(x))return false;
        foreach(float x in history.response)if(!Normal(x))return false;
        foreach(float x in progress.availableAt)if(!Valid(x,clock+86400))return false;
        foreach(var e in history.memories)
            if(!Normal(e.confidence) || !Normal(e.importance) || !Normal(e.irritation) || !RoomId(e.room) ||
                !Valid(e.at,clock) || e.id<0 || e.repeats<0 || e.repeats>999 || !ActionId(e.action) ||
                e.category<0 || e.category>ListenerCue.PuzzleResume || e.outcome<0 || e.outcome>ListenerResponse.Interrupt)
                return false;
        if(!ActionId(progress.last) || !ActionId(progress.previous) || progress.goal<0 || progress.goal>ListenerGoal.Withdraw ||
            !Valid(progress.expires,clock+86400) || !Valid(progress.committed,clock+86400) ||
            !Valid(progress.decision,clock+86400) || progress.lastAnchor< -1 || progress.lastAnchor>255)return false;
        return Normal(traits.curiosity) && Normal(traits.ownership) && Normal(traits.patience) && Normal(traits.aggression) &&
            Normal(traits.manipulation) && Normal(traits.territory) && Normal(traits.radio) && Normal(traits.neglect) &&
            Normal(mood.curiosity) && Normal(mood.irritation) && Normal(mood.hostility) && Normal(mood.attention) &&
            Normal(mood.possessive) && Normal(mood.patience) && Normal(mood.anxiety) && Normal(p.certainty) &&
            Normal(p.curious) && Normal(p.cautious) && Normal(p.persistent) && Normal(p.impatient) && Normal(p.exploratory) &&
            Normal(p.avoidant) && Normal(p.observant) && Normal(p.repetitive) && Normal(p.reckless) &&
            Normal(p.accuracy) && Valid(p.listening) && Valid(p.staticTime) && Valid(p.still) && Valid(p.travel) &&
            Valid(p.special) && Valid(p.puzzleTime) && Valid(p.lastAttempt) && Valid(p.attemptGap);
    }
}
