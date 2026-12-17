using System;

public enum ListenerGoal { Observe, Study, Attract, InfluenceRadio, Pressure, Withdraw }
public enum ListenerTactic { Wait, Audio, Spatial, Psychological, Visual, Radio, Environment, Reflection }
public enum ListenerPlan { Waiting, Prepare, Manifest, Evaluate, Recover }

[Serializable]
public sealed class ListenerProgress
{
    public int completed,failed,interrupted;
    public ListenerGoal goal;
    public float expires,committed,decision;
    public ListenerAct last,previous;
    public int lastAnchor=-1;
    public float[] availableAt=new float[(int)ListenerAct.Count];
}
public sealed partial class ListenerRecord
{
    public ListenerProgress progress;
}

internal sealed partial class ListenerBrain
{
    internal ListenerProgress Plan => data.progress??(data.progress=new ListenerProgress());
    internal readonly float[] scores=new float[(int)ListenerAct.Count],goals=new float[6];
    internal ListenerPlan stage;
    internal ListenerAct active;
    internal ListenerGoal Goal=>Plan.goal;

    internal void Think(ListenerFrame f,bool locked)
    {
        var m=Mood;
        var p=Plan;
        bool recover=locked || data.pressure>=t.ceiling || data.quiet>0;
        goals[0]=Unit(t.observeGoal*(.25f+.17f*Traits.patience+.18f*(1-f.confidence)));
        goals[1]=Unit(t.testReaction*(.19f+.3f*Traits.curiosity+.32f*m.curiosity+.23f*profile.repetitive));
        goals[2]=Unit(t.attract*(.17f+.25f*Traits.manipulation+.34f*m.possessive+.22f*profile.avoidant+
            .18f*Unit(Delay/t.stagnation)));
        goals[3]=f.listening?Unit(t.influenceRadio*(.32f+.36f*Traits.radio+.32f*Unit(StaticRun/t.staticTolerance))):0;
        goals[4]=Unit(t.pressureGoal*(.14f+.55f*m.hostility+.38f*m.irritation+.22f*m.anxiety+.12f*Traits.aggression));
        goals[5]=recover?1:Unit(data.pressure+.12f*profile.cautious);
        if(recover){p.goal=ListenerGoal.Withdraw;stage=ListenerPlan.Recover;p.committed=0;return;}
        bool invalid=Goal==ListenerGoal.Withdraw || (Goal==ListenerGoal.InfluenceRadio && !f.listening);
        if(!invalid && p.committed>data.clock && p.expires>data.clock)return;
        int best=0;
        for(int i=1;i<goals.Length;i++)if(goals[i]>goals[best])best=i;
        if(!invalid && p.expires>data.clock && goals[best]<=goals[(int)Goal]+t.hysteresis) return;
        if(p.expires>0 && data.clock>=p.expires && Goal!=ListenerGoal.Withdraw)p.failed++;
        p.goal=(ListenerGoal)best;
        p.expires=data.clock+t.deadline;
        p.committed=data.clock+t.commit;
        stage=ListenerPlan.Prepare;
    }

    internal static ListenerTactic Tactic(ListenerAct a)
    {
        switch(a)
        {
            case ListenerAct.Knock:return ListenerTactic.Audio;
            case ListenerAct.Steps:
            case ListenerAct.Lure:return ListenerTactic.Spatial;
            case ListenerAct.Breath:return ListenerTactic.Psychological;
            case ListenerAct.Silhouette:return ListenerTactic.Visual;
            case ListenerAct.Receiver:return ListenerTactic.Radio;
            case ListenerAct.Power:return ListenerTactic.Environment;
            case ListenerAct.Glass:return ListenerTactic.Reflection;
            default:return ListenerTactic.Wait;
        }
    }

    float Strategy(ListenerTactic tactic,ListenerFrame f)
    {
        switch(tactic)
        {
            case ListenerTactic.Audio:return Goal==ListenerGoal.Study?.9f:.55f;
            case ListenerTactic.Spatial:return Unit(.52f+.26f*profile.avoidant+.25f*profile.exploratory);
            case ListenerTactic.Psychological:return Unit(.52f+.45f*Search+.4f*profile.cautious+.24f*Mood.anxiety);
            case ListenerTactic.Visual:return Unit(.74f+.2f*profile.observant-.22f*Search);
            case ListenerTactic.Radio:return f.staticNoise?1:0;
            case ListenerTactic.Environment:return Unit(.55f+.5f*Mood.irritation+.23f*Repeated);
            case ListenerTactic.Reflection:return f.target==1?1:0;
            default:return 0;
        }
    }

    float Affinity(ListenerAct a,ListenerFrame f)
    {
        switch(a)
        {
            case ListenerAct.Receiver:return Goal==ListenerGoal.InfluenceRadio?1:.4f*Traits.radio;
            case ListenerAct.Lure:return Goal==ListenerGoal.Attract?1:.35f+.38f*profile.avoidant;
            case ListenerAct.Silhouette:return .37f+.31f*profile.observant+.16f*Traits.manipulation+
                (Goal==ListenerGoal.Pressure?.36f:0);
            case ListenerAct.Power:return .23f+.34f*Traits.ownership+.4f*Mood.irritation;
            case ListenerAct.Glass:return .48f+.36f*Traits.territory+(f.target==1?.16f:0);
            case ListenerAct.Breath:return .3f+.33f*profile.cautious+.47f*Mood.hostility;
            case ListenerAct.Steps:return .43f+.34f*profile.exploratory+.18f*Traits.curiosity;
            default:return Goal==ListenerGoal.Study?.88f:.55f;
        }
    }
    internal ListenerAct Choose(ListenerFrame f,int allowed,int budget)
    {
        Array.Clear(scores,0,scores.Length);
        float best=scores[0]=Unit(t.silence+.26f*data.pressure+.08f*Traits.patience);
        if(active!=ListenerAct.Silence || Goal==ListenerGoal.Withdraw || Goal==ListenerGoal.Observe ||
            data.quiet>0 || data.pressure>=t.ceiling)return ListenerAct.Silence;
        ListenerAct picked=ListenerAct.Silence;
        foreach(var rule in t.actions)
        {
            var a=rule.action;
            int k=(int)a;
            if((allowed&(1<<k))==0 || rule.cost>budget || Mood.attention<rule.attention ||
               data.clock<Plan.availableAt[k] || a==Plan.last)continue;
            float learned=(Memory.response[k]-.5f)*Memory.evidence[k]*t.learningWeight;
            var tactic=Tactic(a);
            float opportunity=Strategy(tactic,f);
            if(tactic==Tactic(Plan.last))opportunity*=t.echoPenalty;
            float score=rule.weight*(.19f+.32f*Unit(Affinity(a,f))+.29f*opportunity+
                .10f*Mood.attention+.10f*goals[(int)Goal]);
            score+=learned;
            if(a==Plan.previous)score*=t.echoPenalty;
            scores[k]=Unit(score+(Random01()-.5f)*t.variationInChoice);
            if(scores[k]>best){best=scores[k];picked=a;}
        }
        return picked;
    }
    internal ListenerActionRule Rule(ListenerAct kind)
    {
        foreach(var rule in t.actions) if(rule.action==kind)return rule;
        return null;
    }
    internal void Started(ListenerAct kind,int anchor)
    {
        active=kind;
        stage=ListenerPlan.Manifest;
        // If the game exits during an effect, allow a quiet restart without replaying it.
        Plan.decision=data.clock+Rule(kind).duration+t.reactionWindow+t.recovery;
        Plan.previous=Plan.last;Plan.last=kind;
        if(anchor>=0)Plan.lastAnchor=anchor;
        Plan.availableAt[(int)kind]=data.clock+Rule(kind).cooldown;
    }
    internal void Finish(ListenerFrame f,ListenerResponse result)
    {
        if(active==ListenerAct.Silence)return;
        bool cancelled=result==ListenerResponse.Interrupt;
        if(cancelled)Plan.interrupted++;
        else if(result!=ListenerResponse.None)
        {
            bool achieved=Goal==ListenerGoal.Study || (Goal==ListenerGoal.Attract?
                result==ListenerResponse.Approach:result!=ListenerResponse.Ignore);
            if(achieved)Plan.completed++;else Plan.failed++;
            f.cue=ListenerCue.Presence;
            Remember(f,Mood.irritation,active,result,Plan.lastAnchor);
            React(result);
        }
        data.pressure=Unit(data.pressure+(cancelled?.08f:.18f+.09f*Rule(active).cost+.15f*profile.cautious));
        data.quiet=t.recovery*(cancelled?.52f:.64f+.75f*Traits.patience+.48f*Random01()+data.pressure*.42f);
        Plan.expires=Plan.committed=0;
        Plan.decision=data.clock+t.decideEvery;
        stage=ListenerPlan.Recover;
        active=ListenerAct.Silence;
    }
}

internal static class ListenerReaction
{
    internal static ListenerResponse Read(float start,float current,float startDot,float dot,ListenerTuning t)
    {
        if(current<start-t.approachDistance)return ListenerResponse.Approach;
        if(current>start+t.approachDistance)return ListenerResponse.Retreat;
        if(dot>=t.reactionDot && dot-startDot>.24f)return ListenerResponse.Turn;
        return ListenerResponse.None;
    }
}
