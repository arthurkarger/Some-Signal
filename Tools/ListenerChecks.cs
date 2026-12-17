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
    }
}
