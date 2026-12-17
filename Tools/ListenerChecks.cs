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
    }
}
