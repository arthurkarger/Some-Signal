using System;

[Serializable]
public sealed class ListenerMood
{
    public float curiosity=.21f,irritation,hostility,attention,possessive,patience=.6f,anxiety;
    public bool irritated;
}
public sealed partial class ListenerRecord
{
    public ListenerDisposition traits;
    public ListenerMood mood;
    public float pressure,quiet;
    public int randomState;
}
internal sealed partial class ListenerBrain
{
    internal ListenerDisposition Traits=>data.traits;
    internal ListenerMood Mood=>data.mood;
    float neglected,interestLevel;
    float Random01()
    {
        uint x=(uint)data.randomState;
        x^=x<<13;x^=x>>17;x^=x<<5;
        data.randomState=(int)x;
        return (x>>8)*(1f/16777216);
    }
    float Vary(float center)=>Unit(center+(2*Random01()-1)*t.variation);
    partial void Initialize()
    {
        if(data.randomState==0)
        {
            int hash=17;
            foreach(char c in data.campaign) hash=unchecked(hash*31+c);
            data.randomState=hash==0?1:hash;
        }
        var p=t.personality;
        if(Traits==null)data.traits=new ListenerDisposition{
            curiosity=Vary(p.curiosity),ownership=Vary(p.ownership),patience=Vary(p.patience),
            aggression=Vary(p.aggression),manipulation=Vary(p.manipulation),territory=Vary(p.territory),
            radio=Vary(p.radio),neglect=Vary(p.neglect)};
        if(Mood==null){data.mood=new ListenerMood{patience=Traits.patience};data.quiet=t.firstObservation;}
    }
    float Change(float x,float target,float dt) =>
        Ease(x,Unit(target),target>x?t.emotionRise:t.emotionRecovery,dt);
    internal void React(ListenerResponse result)
    {
        if(result==ListenerResponse.Ignore)neglected=Unit(neglected+.31f);
        if(result==ListenerResponse.Turn || result==ListenerResponse.Approach)
            interestLevel=Unit(interestLevel+.56f);
    }
    internal void Feel(ListenerFrame f,float dt)
    {
        var m=Mood;
        var traits=Traits;
        neglected=Ease(neglected,0,t.habitDecay,dt);
        interestLevel=Ease(interestLevel,0,t.emotionRecovery,dt);
        float familiar=Familiarity(f.room);
        float staticLoad=Unit((StaticRun-t.staticTolerance)/t.staticTolerance);
        float linger=Unit((Delay-t.stagnation)/t.stagnation);
        float mistakes=Unit((Failures-.95f)*.63f);
        float evidence=Unit(f.confidence+(f.listening?.75f:0));
        float pressure=mistakes*t.mistakeWeight+staticLoad*t.staticWeight*(.55f+traits.radio)
            +linger*t.delayWeight+neglected*traits.neglect+Repeated*.21f*traits.ownership;
        m.patience=Change(m.patience,traits.patience-pressure*t.patienceDrain,dt);
        m.irritation=Change(m.irritation,pressure*(1-.46f*m.patience),dt);
        if(m.irritation>t.irritatedAt)m.irritated=true;
        if(m.irritation<t.irritatedAt*.62f)m.irritated=false;
        m.hostility=Change(m.hostility,Math.Min(t.hostilityLimit,m.irritation*traits.aggression*(m.irritated?1.4f:.6f)),dt);
        m.attention=Change(m.attention,t.attentionGain*(evidence*.72f+f.sound*.28f+interestLevel),dt);
        m.curiosity=Change(m.curiosity,t.curiosityGain*traits.curiosity*
            (evidence*(1-familiar*.7f)+staticLoad+interestLevel+profile.observant),dt);
        m.possessive=Change(m.possessive,t.territoryGain*(familiar*traits.territory+neglected*traits.ownership),dt);
        m.anxiety=Change(m.anxiety,t.anxietyGain*(Search+profile.impatient+profile.reckless*.43f),dt);
        data.pressure=Ease(data.pressure,0,t.recovery,dt);
        data.quiet=Math.Max(0,data.quiet-dt);
    }
}
