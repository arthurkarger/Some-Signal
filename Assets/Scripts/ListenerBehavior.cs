using System;

[Serializable]
public sealed class ListenerProfile
{
    public float[] seconds=new float[5];
    public int[] visits=new int[5],inspections=new int[6];
    public float certainty,curious,cautious,persistent,impatient,exploratory,avoidant,observant,repetitive,reckless;
    public float listening,staticTime,special,still,travel,accuracy;
    public int puzzlesLeft,puzzlesResumed,turns,checks,returns,retunes,revisits,abandons,doors,interactions,errors,tries;
    public float puzzleTime,lastAttempt,attemptGap;
}

public sealed partial class ListenerRecord
{
    public ListenerProfile profile;
}

internal sealed partial class ListenerBrain
{
    internal readonly ListenerRecord data;
    readonly ListenerTuning t;
    internal readonly ListenerProfile profile;
    internal float Still,StaticRun,Repeated,Delay,Search,Failures;
    float recentTurn,inspection,effort;
    ListenerRoom previous;
    int target;
    internal bool Entered,Investigated;
    internal ListenerBrain(ListenerRecord memory,ListenerTuning tuning)
    {
        if(memory==null || memory.phase!=ListenerPhase.Observing)
            throw new InvalidOperationException("Listener not awake");
        data=memory;
        t=tuning;
        profile=data.profile??(data.profile=new ListenerProfile());
        Initialize();
        if(data.history==null)data.history=new ListenerHistory();
        if(data.progress==null)data.progress=new ListenerProgress();
        data.initialized=true;
    }
    partial void Initialize();
    static float Unit(float x)=>ListenerEvidence.Saturate(x);
    static float Ease(float value,float goal,float seconds,float dt) =>
        value+(goal-value)*(1-(float)Math.Exp(-dt/Math.Max(.01f,seconds)));
    internal void Profile(ListenerFrame f,float dt)
    {
        Entered=Investigated=false;
        float c=Unit(f.confidence);
        var p=profile;
        Repeated=Ease(Repeated,0,t.repeatWindow,dt);
        Search=Ease(Search,0,t.repeatWindow,dt);
        Failures=Ease(Failures,0,t.habitDecay,dt);
        recentTurn=Ease(recentTurn,0,1.2f,dt);
        StaticRun=f.staticNoise?StaticRun+dt:Math.Max(0,StaticRun-2*dt);
        if(f.listening)
        {
            p.listening+=dt;
            if(f.staticNoise)p.staticTime+=dt;
            if(f.unusual)p.special+=dt;
            p.accuracy=Ease(p.accuracy,f.strength,8,dt);
            if(f.tuning)p.retunes++;
            if(f.revisit){p.revisits++;Repeated=Unit(Repeated+.35f);}
        }
        if(f.abandoned)p.abandons++;
        if(f.room!=ListenerRoom.Unknown && c>=t.detectionFloor)
        {
            int r=(int)f.room;
            p.seconds[r]+=dt*c;
            if(data.room!=f.room)
            {
                Entered=true;
                if(previous==f.room) {p.returns++;Repeated=Unit(Repeated+.4f);}
                previous=data.room;
                data.room=f.room;
                p.visits[r]++;
                Delay=0;
            }
            Delay+=dt;
            if(!f.acousticOnly && c>=.5f)
            {
                p.travel+=Math.Min(3,f.speed)*dt;
                Still=f.speed<.085f && f.turn<3?Still+dt:0;
                if(Still>1)p.still+=dt;
                recentTurn+=f.turn;
                if(recentTurn>=t.turnThreshold)
                {
                    p.turns++;recentTurn=0;
                    if(f.target==0) {p.checks++;Search=Unit(Search+.48f);}
                }
                if(target!=f.target) {inspection=0;target=f.target;}
                if(f.target>0 && inspection<t.studyObject && f.focus>=t.studyObject)
                {
                    if(p.inspections[target]++>0)Repeated=Unit(Repeated+.22f);
                    Investigated=true;
                }
                inspection=f.focus;
            }
        }
        if(f.acousticOnly){ Still=0;inspection=0;target=0;recentTurn=0; }
        if(f.cue==ListenerCue.Door) p.doors++;
        if(f.cue==ListenerCue.Door || f.cue==ListenerCue.Shower || f.cue==ListenerCue.Object)
        { p.interactions++;Delay=0; }
        if(f.cue==ListenerCue.PuzzleTry || f.cue==ListenerCue.PuzzleMiss)
        {
            if(p.tries++>0) p.attemptGap=data.clock-p.lastAttempt;
            p.lastAttempt=data.clock;
            if(f.cue==ListenerCue.PuzzleMiss){Failures=Math.Min(4,Failures+1);p.errors++;}
        }
        if(f.cue==ListenerCue.PuzzleLeave)p.puzzlesLeft++;
        if(f.cue==ListenerCue.PuzzleResume)p.puzzlesResumed++;
        if(f.cue==ListenerCue.PuzzleSolved) {p.puzzleTime=effort;effort=Delay=0;}
        if(f.listening || f.investigating)c=Math.Max(.7f,c);
        if(f.investigating)effort+=dt;
        p.certainty=Ease(p.certainty,c,t.learningSeconds,dt);
        float weight=dt*c;
        if(weight<=0) return;
        p.persistent=Ease(p.persistent,Unit(Failures*.35f+StaticRun/t.staticTolerance),t.learningSeconds,weight);
        p.repetitive=Ease(p.repetitive,Unit(Repeated),t.learningSeconds,weight);
        if(f.acousticOnly)return;
        p.observant=Ease(p.observant,Unit(f.focus/2+Search*.4f),t.learningSeconds,weight);
        p.impatient=Ease(p.impatient,Unit(Search*.6f+f.turn/90+(f.tuning?.5f:0)),t.learningSeconds,weight);
        p.exploratory=Ease(p.exploratory,Unit(f.speed*.52f+(Entered?.35f:0)),t.learningSeconds,weight);
        p.cautious=Ease(p.cautious,Unit(Still/5+Search*.35f),t.learningSeconds,weight);
        p.curious=Ease(p.curious,Unit(f.focus*.35f+(f.unusual?.5f:0)),t.learningSeconds,weight);
    }
}
public sealed partial class ListenerRecord
{
    public ListenerRoom room;
    public float clock;
}
