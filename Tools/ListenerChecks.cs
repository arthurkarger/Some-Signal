using System;
static class ListenerChecks
{
    // Independent of Unity rendering and physics. One scan per .2 simulated seconds.
    static int Exercise(ListenerBrain brain,int samples,int[] totals)
    {
        int decisions=0;
        for(int i=0;i<samples;i++)
        {
            var state=brain.data;
            state.clock+=.2f;
            int step=i%2000;
            bool dial=step>=800 && step<1400;
            var f=new ListenerFrame{confidence=.87f,room=dial?ListenerRoom.Office:step<400?
                ListenerRoom.Bath:ListenerRoom.Hall,speed=i%60<15?.1f:1.1f,
                staticNoise=dial,listening=dial,turn=i%24==0?78:0,target=step<400?1:0,focus=step<400?2:0};
            brain.Profile(f,.2f);
            brain.Feel(f,.2f);
            brain.Recall(.2f);
            if(brain.Entered)brain.Remember(f,brain.Mood.irritation);
            if(state.clock<brain.Plan.decision)continue;
            if(brain.active!=0)
            {
                f.cue=ListenerCue.Presence;
                brain.Finish(f,(ListenerResponse)(1+(decisions%4)));
                continue;
            }
            brain.Plan.decision=state.clock+3.6f;
            bool locked=step<60;
            brain.Think(f,locked);
            int permitted=dial?(1<<(int)ListenerAct.Receiver):~(1<<(int)ListenerAct.Receiver);
            if(!dial)
            {
                permitted&=~(1<<(int)(step<400?ListenerAct.Power:ListenerAct.Glass));
                if(step%120<80)permitted&=~(1<<(int)ListenerAct.Lure);
                if(step%160<65)permitted&=~(1<<(int)ListenerAct.Silhouette);
            }
            else if(brain.StaticRun<22)permitted=0;
            var action=brain.Choose(f,permitted,3);
            totals[(int)action]++;
            decisions++;
            if(action==0)continue;
            if(locked || action==brain.Plan.last || state.clock<brain.Plan.availableAt[(int)action] ||
                state.quiet>0 || (dial && action!=ListenerAct.Receiver))throw new Exception("Director invariant");
            brain.Started(action,-1);
            brain.Plan.decision=state.clock+brain.Rule(action).duration+5;
        }
        return decisions;
    }

    static void Stress(Action<bool,string> check)
    {
        var t=new ListenerTuning();
        var record=new ListenerRecord{campaign="lab",phase=ListenerPhase.Observing};
        var b=new ListenerBrain(record,t);
        var counts=new int[(int)ListenerAct.Count];
        Exercise(b,4000,counts);
        Array.Clear(counts,0,counts.Length);
        var timer=new System.Diagnostics.Stopwatch();
        long before=GC.GetAllocatedBytesForCurrentThread();
        timer.Start();
        var decisions=Exercise(b,100000,counts);
        timer.Stop();
        long allocated=GC.GetAllocatedBytesForCurrentThread()-before;
        Console.WriteLine($"Mono core only: 100000 scans, {decisions} decisions, {timer.Elapsed.TotalMilliseconds:F2} ms, {allocated} allocated B; actions "+string.Join(",",counts));
        check(counts[0]>0 && counts[0]<decisions && counts[(int)ListenerAct.Receiver]>0,"adaptive pacing");
        for(int i=1;i<counts.Length;i++)check(counts[i]>0,"missing action "+(ListenerAct)i);
        check(record.SoundData("lab") && b.Memory.memories.Length==24,"bounded long simulation");
        var resumed=new ListenerBrain(UnityEngine.JsonUtility.FromJson<ListenerRecord>(UnityEngine.JsonUtility.ToJson(record)),t);
        check(resumed.data.SoundData("lab") && resumed.data.randomState==record.randomState &&
            resumed.Plan.last==b.Plan.last && resumed.Plan.availableAt[1]==b.Plan.availableAt[1],"resume long simulation");
    }

    internal static void Run(Action<bool,string> check)
    {
        var locks=new ListenerNarrative();
        var a=locks.Reserve();var second=locks.Reserve();a.Dispose();a.Dispose();
        check(locks.Locked,"nested lock");second.Dispose();locks.Protect(2);locks.Tick(1);
        check(locks.Locked && !ListenerNarrative.Permit(true,true,true,ListenerAct.Receiver),"narrative priority");
        locks.Tick(1);
        check(!locks.Locked && !ListenerNarrative.Permit(false,true,true,ListenerAct.Silhouette),"focus protection");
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
        var rx=new ListenerRadio();
        for(int i=0;i<300;i++){var sample=new ListenerFrame();rx.Read(ref sample,.2f,true,.7f,94.2f,0,false,true,true,t);other.Profile(sample,.2f);other.Feel(sample,.2f);}
        check(other.Mood.irritation>.3f && other.profile.staticTime>59,"sustained real listening");
        var protectedChannel=new ListenerFrame();rx.Read(ref protectedChannel,.2f,true,.7f,93,1,true,true,true,t);
        check(protectedChannel.unusual && !protectedChannel.staticNoise,"programme exclusion");
        var far=new ListenerFrame();rx.Read(ref far,.2f,true,.7f,93,0,false,false,false,t);
        check(!far.listening && !far.staticNoise,"unattended radio");
        check(ListenerReaction.Read(4,3,0,.9f,t)==ListenerResponse.Approach && ListenerReaction.Read(4,5,0,.1f,t)==ListenerResponse.Retreat && ListenerReaction.Read(4,4,-1,.97f,t)==ListenerResponse.Turn,"response window");
        check(t.Valid(),"config");
        var invalid=new ListenerTuning();
        invalid.actions[4]=invalid.actions[1];
        check(!invalid.Valid(),"duplicate rule");
        invalid=new ListenerTuning{commit=70};
        check(!invalid.Valid(),"bad durations");
        var unknown=new ListenerBrain(new ListenerRecord{campaign="ear",phase=ListenerPhase.Observing},t);
        for(int i=0;i<100;i++)unknown.Profile(new ListenerFrame{confidence=.8f,room=ListenerRoom.Bath,acousticOnly=true},.25f);
        check(unknown.Still==0 && unknown.profile.still==0 && unknown.profile.cautious==0,"no inferred motion from sound");
        unknown.Started(ListenerAct.Knock,1);unknown.Finish(f,ListenerResponse.None);
        check(unknown.Memory.evidence[1]==0 && unknown.Plan.failed==0,"unseen reaction is unknown");
        b.data.pressure=t.ceiling;b.Think(f,false);
        check(b.Goal==ListenerGoal.Withdraw && b.Choose(f,-1,3)==0,"pressure ceiling");
        b.data.pressure=0;b.data.clock=100;
        b.Think(f,false);
        check(b.Choose(f,1<<5,1)==ListenerAct.Receiver,"cooldown expires");
        b.Remember(f,0,ListenerAct.Knock,ListenerResponse.Retreat);
        check(b.profile.avoidant>0,"avoidance");
        var goals=new ListenerBrain(new ListenerRecord{campaign="conflict",phase=ListenerPhase.Observing},t);
        goals.data.quiet=0;
        var observing=new ListenerFrame{confidence=1,room=ListenerRoom.Office};
        goals.profile.repetitive=.9f;
        goals.Think(observing,false);
        var held=goals.Goal;
        goals.StaticRun=120;
        goals.Think(f,false);
        check(held!=ListenerGoal.InfluenceRadio && goals.Goal==held,"commit despite competing goal");
        goals.data.clock=t.deadline+1;
        goals.Think(f,false);
        check(goals.Goal==ListenerGoal.InfluenceRadio,"replan on deadline");
        goals.Mood.attention=1;
        check(goals.Choose(f,1<<(int)ListenerAct.Silhouette,1)==0,"reject expensive body");
        f.cue=ListenerCue.PuzzleLeave;goals.Profile(f,.2f);
        f.cue=ListenerCue.PuzzleResume;goals.Profile(f,.2f);
        check(goals.profile.puzzlesLeft==1 && goals.profile.puzzlesResumed==1,"future puzzle cues");
        var rx2=new ListenerRadio();
        var dial=new ListenerFrame();
        for(int i=0;i<3;i++)
        {
            dial=new ListenerFrame();
            rx2.Read(ref dial,1.2f,true,.8f,i==1?96.7f:102,0,false,true,true,t);
        }
        check(dial.revisit && dial.tuning,"repeated tuning");
        check(!ListenerNarrative.Permit(false,false,true,ListenerAct.Receiver),"unattended interference blocked");
        Stress(check);
    }
}
