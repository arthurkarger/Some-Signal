using System;
using System.Collections.Generic;
using Game=RadioCampaign;

static class CryChecks
{
    static readonly HashSet<int> centers=new HashSet<int>();
    internal static void Seed(Game a,Game b,Action<bool,string> ok)
    {
        int channel=a.BallerinaHundredKHz;
        centers.Add(channel);
        float f=channel/10f;
        ok(a.Cry==null && channel==b.BallerinaHundredKHz,"ballerina independent of catalog order");
        ok(a.Data.stations.Length==a.Count && Array.Exists(a.Data.stations,
            row=>row.id==Game.BallerinaStation && row.hundredKHz==channel),"existing music frequency");
        a.Sample(f,true,22);
        ok(!a.InCry && a.Receiving<0,"locked before bathroom unlock");
    }

    internal static void Completed(Game g,RadioCampaignStore store,FmBand.Station[] band,Action<bool,string> ok)
    {
        float f=g.Cry.MHz;
        string seed=g.Seed;
        var cfg=new CryTiming();
        ok(g.Cry.stage==CryStage.BathroomCompleted && g.Cry.Reserved && g.OwnsListener(g),"simultaneous reservation");
        int music=Array.FindIndex(band,s=>s.id==Game.BallerinaStation);
        ok(f==g.Center(music),"mirror uses the campaign music frequency");
        g.Sample(f,true,25);
        ok(!g.InCry && g.Receiving==music && !g.CryTuned(true),"music without exposure during wall");
        var old=g.Data;old.cry=null;
        var restored=Game.Restore(band,old);
        ok(restored.Complete && restored.Cry.MHz==f && restored.Cry.stage==CryStage.BathroomCompleted &&
            restored.Picture==g.Picture && restored.Variant==g.Variant,"old solved campaign");
        ok(!restored.OwnsCry(g) && restored.OwnsCry(restored),"detached save cannot start live chapter");
        var copy=Game.Restore(band,old);
        copy.IsolateRehearsal();
        ok(copy.Cry==null && !copy.OwnsCry(copy),"post-completion previews are isolated");
        var q=new CrySequence(g.Cry,cfg);
        q.Tick(.01,false,false,0,0,0);q.Tick(4,false,false,0,0,0);
        store.Save(g);g=store.Open(band);
        q=new CrySequence(g.Cry,cfg);
        ok(q.Stage==CryStage.Wall && q.data.elapsed==4 && !q.Touch(),"resume behind tiles");
        q.Tick(cfg.WallDuration(0)-4-.02,false,false,0,0,0);
        ok(!q.data.Revealed,"missing wall line reserves time");
        q.Tick(.03,false,false,0,0,0);
        ok(q.data.Revealed && q.data.Reserved && !q.data.Physical,"frequency unlocked");
        q.Tick(9,false,false,0,0,0);
        ok(q.Ink==0 && q.Erase==1,"dry glass");
        for(int i=0;i<240;i++)q.Tick(1d/60,false,false,.73f,0,0);
        ok(q.Ink==1,"reheated glass");
        q.Tick(.1,false,false,.01f,0,0);
        ok(q.Ink==0 && q.data.Revealed,"evaporation keeps channel");
        ok(g.Count==band.Length+1,"only bathroom transmission extends the FM catalog");
        var legacy=g.Data;
        int oldCenter=878;
        while(Array.Exists(legacy.stations,row=>Math.Abs(row.hundredKHz-oldCenter)<10) ||
            Math.Abs(legacy.steam.channel.hundredKHz-oldCenter)<8)oldCenter++;
        legacy.cry=new CrySave{stage=CryStage.AwaitingTuning,
            channel=new Game.Assignment{id=Game.CryId,hundredKHz=oldCenter,exposureSeconds=8}};
        var migrated=Game.Restore(band,legacy);
        ok(migrated.Dirty && migrated.Cry.MHz==f && migrated.Cry.stage==CryStage.AwaitingTuning &&
            migrated.Cry.channel.exposureSeconds==8 && migrated.WhisperMHz==g.WhisperMHz,"migrate separate frequency");
        migrated.Sample(oldCenter/10f,true,21);
        ok(!migrated.CryTuned(true) && migrated.Receiving<0,"retired frequency no longer broadcasts");
        g.Sample(f+.15f,true,21);
        ok(g.InCry && !g.CryTuned(true),"partial tuning");
        g.Sample(f,true,.01f);
        ok(g.CryTuned(true) && !g.CryTuned(false) && g.Receiving==music && g.Station(g.Receiving).id==Game.BallerinaStation &&
            Math.Abs(g.Center(g.Receiving)-f)<.0001f,"exact station and display");
        q.Tick(9.9,g.CryTuned(true),false,0,0,0);
        ok(q.Stage==CryStage.Exposure && q.Wail>.95f && !q.data.Physical,"no early trail");
        g.Sample(g.WhisperMHz,true,.1f);
        q.Tick(.1,g.CryTuned(true),false,0,0,0);
        g.Sample(f,true,.2f);
        q.Tick(.2,g.CryTuned(true),false,0,0,0);
        ok(q.Exposure==.2f && !q.data.Physical,"retuning restarts the full ten seconds");
        store.Save(g);g=store.Open(band);
        q=new CrySequence(g.Cry,cfg);
        ok(q.Stage==CryStage.AwaitingTuning && q.Exposure==0,"load is not listening");
        g.Sample(f,true,10);q.Tick(10,g.CryTuned(true),false,0,0,0);
        g.Sample(0,false,0);q.Tick(12,false,false,0,0,0);
        ok(q.Stage==CryStage.Corridor && q.Wail==1 && q.data.pool>0 && q.VoltageLoss==1,"receiver off after lock");
        store.Save(g);g=store.Open(band);
        float pool=q.data.pool;
        q=new CrySequence(g.Cry,cfg);
        ok(q.data.Physical && Math.Abs(q.data.pool-pool)<.0001 && q.VoltageLoss==1,"resume physical source");
        q.Tick(.2,false,true,0,0,0);
        ok(q.Stage==CryStage.DoorFound && q.Touch() && !q.Touch(),"one handle reply");
        store.Save(g);
        var consumed=store.Open(band);
        ok(consumed.Cry.stage==CryStage.Reply && !consumed.Cry.BeginOpening(),"quit cannot bypass reply");
        q.Tick(1.25,false,true,0,0,0);
        store.Save(g);g=store.Open(band);
        q=new CrySequence(g.Cry,cfg);
        ok(q.data.elapsed==1.25 && !q.Touch(),"reply resumes without another rattle");
        q.Tick(cfg.ReplyDuration(0)-1.25-.03,false,true,0,0,0);
        ok(q.Stage==CryStage.Reply && q.data.Reserved,"missing door line pause");
        q.Tick(.04,false,true,0,0,0);
        q.Tick(90,false,true,0,0,0);
        ok(q.Stage==CryStage.Completed && q.data.Physical && !q.data.Reserved && q.data.pool==1 &&
            !q.Touch() && q.Wail==1 && q.VoltageLoss==0,"return to autonomous behavior");
        store.Save(g);g=store.Open(band);
        ok(g.Seed==seed && g.Complete && g.Cry.MHz==f && g.Cry.stage==CryStage.Completed && g.Cry.pool==1 &&
            g.OwnsListener(g) && g.Heard && g.Progress==Game.Step.Unlocked,"persistent reply");
        g.Sample(f,true,22);
        ok(g.Receiving==music && !g.InCry && !g.CryTuned(true),"music continues without replay after completion");
        ok(g.Cry.Unlocked && !g.Cry.Open && !g.Cry.Opening,"existing completed saves wait for handle");
        ok(g.Cry.BeginOpening() && !g.Cry.BeginOpening(),"single activation");
        g.Cry.AdvanceOpening(5.38);
        store.Save(g);g=store.Open(band);
        ok(g.Cry.Opening && g.Cry.Hushed && Math.Abs(g.Cry.nurserySeconds-5.38)<.001 &&
            !g.Cry.BeginOpening() && EntryMotion.Angle(g.Cry.nurserySeconds)==9,"resume at first pause");
        g.Cry.AdvanceOpening(8);
        store.Save(g);g=store.Open(band);
        ok(g.Cry.Open && !g.Cry.Opening && !g.Cry.BeginOpening() && g.Cry.pool==1 &&
            new CrySequence(g.Cry,cfg).Wail==0 && g.Cry.MHz==f,"permanent quiet open passage");
        var bad=g.Data;
        bad.cry.stage=CryStage.DoorFound;
        var guarded=Game.Restore(band,bad);
        ok(!guarded.Cry.Open && !guarded.Cry.BeginOpening() && guarded.Cry.nurserySeconds==0,"ignore premature clock");
        g=store.Open(band);
        var damaged=g.Data;damaged.cry.channel.hundredKHz=damaged.steam.channel.hundredKHz;
        var repaired=Game.Restore(band,damaged);
        ok(repaired.Cry.MHz==f && repaired.Cry.Open,"recover bad frequency without repeats");
    }

    internal static void Rates(Action<bool,string> ok)
    {
        var t=new CryTiming();
        for(var stage=CryStage.Locked;stage<CryStage.Completed;stage++)
            ok(!new CrySave{stage=stage}.BeginOpening(),"guard every mandatory stage");
        ok(EntryMotion.FirstGap-EntryMotion.Approach==2 && EntryMotion.Duration>=8 && EntryMotion.Duration<=12,"shot duration");
        foreach(int fps in new[]{24,30,60,90,120,144})
        {
            var s=new CrySequence(new CrySave{stage=CryStage.AwaitingTuning},t);
            double dt=1d/fps;
            var passage=new CrySequence(new CrySave{stage=CryStage.Completed},t);
            passage.data.BeginOpening();
            float last=0;
            for(int i=0;i<fps*11;i++)
            {
                passage.data.AdvanceOpening(dt);
                double time=passage.data.nurserySeconds;
                float angle=EntryMotion.Angle(time);
                ok(angle>=last && angle<=94 && (time>=EntryMotion.FirstGap || angle==0),"no backtracking or early gap");
                ok((passage.Wail==0)==(time>=EntryMotion.FirstGap),"cut both cry paths at motion");
                if(time>=5.32 && time<=5.79)ok(angle==9,"first pause");
                if(time>=7.54 && time<=7.88)ok(angle==38,"second pause");
                last=angle;
            }
            ok(passage.data.Open && last==94 && !passage.data.BeginOpening(),"one reveal per save");
            for(int i=0;i<fps*13/2;i++)s.Tick(dt,true,false,0,0,0);
            float before=s.VoltageLoss;
            s.Tick(dt,false,false,0,0,0);
            ok(s.Exposure==0 && s.VoltageLoss>0 && s.VoltageLoss<before,"immediate reset and smooth recovery");
            s.Tick(6,false,false,0,0,0);
            ok(s.VoltageLoss==0 && s.Wail==0,"power recovers");
            for(int i=1;i<=fps*10;i++)
            {
                s.Tick(dt,true,false,0,0,0);
                if(i==fps*2)ok(s.StaticSurge==0 && s.RadioCry==0 && s.VoltageLoss==0,"initial noise");
                if(i==fps*4)ok(s.StaticSurge>0 && s.VoltageLoss==0,"low carrier");
                if(i==fps*13/2)ok(s.RadioCry>0 && s.Wail==0 && s.VoltageLoss>0,"distant speaker");
                if(i==fps*17/2)ok(s.RadioCry>0 && s.Wail>0,"source handover");
                ok(s.data.Physical==(i==fps*10),"10 consecutive seconds");
            }
        }
        var q=new CrySequence(new CrySave{stage=CryStage.Wall},t);
        q.Tick(t.WallDuration(0)+.4,false,false,0,7,0);
        ok(q.Stage==CryStage.Wall,"real clip overrides estimate");
        q.Tick(6,false,false,0,7,0);
        ok(q.Stage==CryStage.AwaitingTuning,"long recording finishes");
        q.Tick(10,true,false,0,7,0);
        var rehearsal=new CrySequence(new CrySave{stage=CryStage.DoorFound},t);
        rehearsal.Touch();
        rehearsal.Tick(t.ReplyDuration(0)+.2,false,true,0,6,7);
        ok(rehearsal.Stage==CryStage.Reply,"door clip overrides pause");
        var reserve=new ListenerNarrative();
        using(reserve.Reserve())
        {
            for(int i=1;i<(int)ListenerAct.Count;i++)
                ok(!ListenerNarrative.Permit(reserve.Locked,true,true,(ListenerAct)i),"story suppresses all competing tactics");
        }
        ok(!reserve.Locked && ListenerNarrative.Permit(false,false,false,ListenerAct.Knock),"autonomy released");
        var sw=new System.Diagnostics.Stopwatch();
        long bytes=GC.GetAllocatedBytesForCurrentThread();
        sw.Start();
        for(int i=0;i<100000;i++)q.Tick(.016,false,false,0,0,0);
        sw.Stop();
        long allocated=GC.GetAllocatedBytesForCurrentThread()-bytes;
        Console.WriteLine($"Door: {centers.Count} ballerina centers. 100000 corridor ticks {sw.Elapsed.TotalMilliseconds:F2} ms, {allocated} B (Mono core).");
    }
}
