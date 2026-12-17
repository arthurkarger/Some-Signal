using System;
static class ListenerChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var t=new ListenerTuning();
        var data=new ListenerRecord{campaign="test",phase=ListenerPhase.Observing};
        var b=new ListenerBrain(data,t);
        var f=new ListenerFrame{room=ListenerRoom.Hall,confidence=1,turn=90};
        b.Profile(f,.2f);
        check(data.profile.impatient<.04f,"no instant label");
        for(int i=0;i<100;i++)b.Profile(f,.2f);
        float high=b.profile.impatient;
        f.turn=0;f.room=ListenerRoom.Office;b.Profile(f,.2f);
        f.room=ListenerRoom.Hall;
        for(int i=0;i<180;i++) b.Profile(f,.2f);
        Console.WriteLine($"returns {b.profile.returns} checks {b.profile.checks} peak {high} recovered {b.profile.impatient} still {b.Still}");
        check(b.profile.returns==1 && b.profile.checks>2 && high>.5f && b.profile.impatient<.2f && b.Still>35,"habit reversal");
        f.cue=ListenerCue.Presence;
        for(int i=0;i<20;i++)b.Remember(f,.1f,ListenerAct.Knock,ListenerResponse.Approach);
        check(b.Memory.memories[0].repeats==20 && b.profile.reckless>.8f,"reinforcement");
        for(int i=0;i<12;i++)b.Remember(f,.3f,ListenerAct.Knock,ListenerResponse.Ignore);
        check(b.Memory.response[1]<.1f && b.recent.Length==16,"contradiction");
        b.Recall(2500);check(b.Memory.evidence[1]<.05f,"decay");
        f.cue=ListenerCue.PuzzleMiss;f.turn=0;
        b.Profile(f,.25f);b.Feel(f,.25f);check(!b.Mood.irritated,"single error");
        for(int i=0;i<200;i++){b.Profile(f,.25f);b.Feel(f,.25f);}
        check(b.Mood.irritation>.3f && b.Mood.hostility<=t.hostilityLimit,"repeated errors");
        var other=new ListenerBrain(new ListenerRecord{campaign="test",phase=ListenerPhase.Observing},t);
        check(b.Traits.radio==other.Traits.radio,"stable disposition");
        data.quiet=0;b.Mood.attention=.7f;f.listening=true;f.staticNoise=true;b.StaticRun=70;
        b.Think(f,true);check(b.Choose(f,-1,3)==ListenerAct.Silence,"locked");
        b.Think(f,false);check(b.Goal==ListenerGoal.InfluenceRadio,"static goal");
        check(b.Choose(f,0,3)==0 && b.Choose(f,1<<5,2)==ListenerAct.Receiver,"utility");
        b.Started(ListenerAct.Receiver,-1);check(b.Choose(f,-1,3)==0,"exclusive");
        b.Finish(f,ListenerResponse.Interrupt);check(b.Plan.interrupted==1 && b.Choose(f,-1,3)==0,"recovery");
        data.quiet=0;b.Plan.last=ListenerAct.Knock;check(b.Choose(f,(1<<1)|(1<<5),3)==0,"repeat and cooldown");
    }
}
