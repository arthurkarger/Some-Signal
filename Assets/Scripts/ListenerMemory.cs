using System;

public enum ListenerAct { Silence, Knock, Steps, Breath, Silhouette, Receiver, Power, Glass, Lure, Count }
public enum ListenerResponse { None, Ignore, Turn, Approach, Retreat, Interrupt }
[Serializable]
public struct ListenerEpisode
{
    public int id,repeats,target,anchor;
    public float at,confidence,importance,irritation;
    public ListenerRoom room;
    public ListenerCue category;
    public ListenerAct action;
    public ListenerResponse outcome;
}
[Serializable]
public sealed class ListenerHistory
{
    public ListenerEpisode[] memories=new ListenerEpisode[24];
    public float[] response=new float[(int)ListenerAct.Count],evidence=new float[(int)ListenerAct.Count];
    public int serial;
}
public sealed partial class ListenerRecord
{
    public ListenerHistory history;
}
internal sealed partial class ListenerBrain
{
    internal readonly ListenerEpisode[] recent=new ListenerEpisode[16];
    internal int next;
    internal ListenerHistory Memory => data.history??(data.history=new ListenerHistory());
    internal void Recall(float dt)
    {
        float factor=(float)Math.Exp(-dt/t.memoryLifetime);
        var m=Memory;
        for(int i=0;i<m.evidence.Length;i++)m.evidence[i]*=factor;
    }
    internal float Relevance(ListenerEpisode e) =>
        e.importance*e.confidence*(float)Math.Exp(-Math.Max(0,data.clock-e.at)/t.memoryLifetime);
    internal void Remember(ListenerFrame f,float irritation,ListenerAct action=ListenerAct.Silence,
        ListenerResponse outcome=ListenerResponse.None,int anchor=-1)
    {
        var m=Memory;
        var e=new ListenerEpisode{id=++m.serial,repeats=1,at=data.clock,category=f.cue,target=f.target,
            room=f.room,confidence=Unit(f.confidence),irritation=irritation,action=action,outcome=outcome,anchor=anchor};
        bool response=outcome!=ListenerResponse.None && outcome!=ListenerResponse.Interrupt;
        e.importance=response?1:f.cue==ListenerCue.PuzzleMiss?.85f:f.staticNoise?.78f:Entered?.56f:Investigated?.42f:.12f;
        recent[next]=e;
        next=(next+1)%recent.Length;
        if(response)
        {
            int k=(int)action;
            float observed=outcome==ListenerResponse.Ignore?0:1;
            float alpha=t.reinforcement*e.confidence;
            m.response[k]+=alpha*(observed-m.response[k]);
            m.evidence[k]=Unit(m.evidence[k]+alpha);
            profile.avoidant=Ease(profile.avoidant,outcome==ListenerResponse.Retreat?1:0,3,e.confidence);
            profile.reckless=Ease(profile.reckless,outcome==ListenerResponse.Approach?1:0,3,e.confidence);
        }
        if(e.importance<.3f || e.confidence<t.detectionFloor) return;
        int slot=0;
        float weakest=float.MaxValue;
        for(int i=0;i<m.memories.Length;i++)
        {
            var old=m.memories[i];
            if(old.id!=0 && old.category==e.category && old.room==e.room && old.action==action &&
                old.target==e.target && old.outcome==outcome && data.clock-old.at<t.mergeWindow)
            {
                e.repeats=Math.Min(999,old.repeats+1);
                e.confidence=Unit(old.confidence+t.reinforcement*e.confidence);
                e.importance=Unit(old.importance+.1f);
                slot=i;break;
            }
            float value=Relevance(old);
            if(value<weakest){weakest=value;slot=i;}
        }
        if(e.repeats>1 || Relevance(e)>=weakest)m.memories[slot]=e;
    }
    internal float Familiarity(ListenerRoom room)
    {
        float weight=0;
        foreach(var e in Memory.memories) if(e.id>0 && e.room==room) weight+=Relevance(e)*e.repeats*.14f;
        return Unit(weight);
    }
}
