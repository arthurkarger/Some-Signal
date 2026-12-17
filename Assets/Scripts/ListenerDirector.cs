using UnityEngine;
using UnityEngine.Profiling;

// Runs on the activation gate. No independent update loop or second entity.
public sealed partial class ListenerActivationGate
{
    ListenerNarrative narrative;
    bool puzzleInProgress;
    // Future puzzles can reserve the room without giving this system any solution data.
    public System.IDisposable ReserveStory()
    {
        if(game==null)return null;
        if(narrative==null)narrative=new ListenerNarrative();
        Interrupt();
        return narrative.Reserve();
    }
    public void ReportInteraction(ListenerCue kind,Vector3 origin,float intensity)
    {
        if(brain==null || !isActiveAndEnabled || !game.OwnsListener(house.sound.Campaign))return;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if(house.steam.Sandbox)return;
#endif
        if(kind==ListenerCue.PuzzleTry || kind==ListenerCue.PuzzleMiss || kind==ListenerCue.PuzzleResume)puzzleInProgress=true;
        if(kind==ListenerCue.PuzzleSolved || kind==ListenerCue.PuzzleLeave)puzzleInProgress=false;
        senses.Emit(kind,origin,Mathf.Clamp01(intensity),.85f,80,2600);
        narrative.Protect(tuning.acknowledgeSeconds);
    }

    ListenerBrain brain;
    ListenerWorld world;
    ListenerPerception senses;
    ListenerRadio radioMemory;
    ListenerSpace space;
    ListenerFrame frame;
    float accumulator,checkpoint,relocate,responseTime,startDistance,startDot,waterPulse,anomalyTime;
    int previousEar=-1;
    ListenerResponse response;
    float witnessTime;
    ListenerFrame evidence;
    StudyDoor LureDoor=>frame.room==ListenerRoom.Bend || frame.room==ListenerRoom.Office?house.office:house.bath;
    Vector3 target;
    bool economy;
    Transform Eye=>house.steam.view.transform;
    float Interval=>economy?tuning.economyScan:Application.isMobilePlatform?tuning.mobileScan:tuning.desktopScan;
    int Budget=>economy?1:Application.isMobilePlatform?tuning.mobileBudget:tuning.desktopBudget;

    void PrepareWorld()
    {
        if(space==null)space=new ListenerSpace(house,tuning);
        if(world==null)world=new ListenerWorld(house,tuning);
    }
    partial void Anomaly()
    {
        if(Critical || house.sound.radio.Inspecting)return;
        PrepareWorld();
        int index=space.Find(-1,7,false,false);
        if(index>=0 && world.Begin(ListenerAct.Knock,ListenerSpace.Eye(index),.96f,.26f))
            anomalyTime=.96f;
    }
    partial void Observe(float dt)
    {
        if(brain==null)
        {
            PrepareWorld();
            world.End();
            brain=new ListenerBrain(game.Listener,tuning);
            house.Ear=senses=new ListenerPerception(house,tuning);
            radioMemory=new ListenerRadio();
            house.Narrative=narrative??(narrative=new ListenerNarrative());
            economy=Application.isMobilePlatform && SystemInfo.systemMemorySize>0 && SystemInfo.systemMemorySize<5000;
            game.ChangedListener();
        }
        var data=game.Listener;
        data.clock+=dt;
        accumulator+=dt;checkpoint+=dt;
        narrative.Tick(dt);
        bool locked=Critical;

        if(brain.active!=0 && (!ListenerNarrative.Permit(locked,house.sound.radio.Inspecting,
            house.sound.radio.Powered,brain.active) ||
            (brain.active==ListenerAct.Receiver && !world.Available(ListenerAct.Receiver))))
            CancelAction();
        Profiler.BeginSample("Listener.WorldInteraction");
        world.Tick(dt);
        Profiler.EndSample();
        if(accumulator<Interval*(frame.room==ListenerRoom.Unknown && brain.active==0?1.5f:1))return;
        dt=accumulator;accumulator=0;
        Profiler.BeginSample("Listener.Perception");
        waterPulse-=dt;
        if(waterPulse<=0 && house.steam.Flowing)
        {
            senses.Emit(ListenerCue.Water,house.steam.tap.bounds.center,.57f,.5f,400,7800);
            waterPulse=2.5f;
        }
        frame=senses.Sample(dt);
        world.Sight(frame.sight,dt);
        world.Filter();
        Profiler.EndSample();
        Profiler.BeginSample("Listener.Radio");
        var set=house.sound.radio;
        bool office=ListenerPerception.Room(Eye.position)==ListenerRoom.Office;
        bool nearby=office && (Eye.position-house.sound.transform.position).sqrMagnitude<16;
        radioMemory.Read(ref frame,dt,set.Powered,set.Volume,set.Frequency,game.Strength,
            house.sound.ProtectProgramme,nearby,set.Inspecting,tuning);
        if(frame.tuning)senses.Emit(ListenerCue.Radio,house.sound.transform.position,.56f,.55f,400,4800);
        Profiler.EndSample();
        Profiler.BeginSample("Listener.Behavior");
        frame.investigating=puzzleInProgress && frame.confidence>=tuning.detectionFloor;
        brain.Profile(frame,dt);
        brain.Feel(frame,dt);
        Profiler.EndSample();
        Profiler.BeginSample("Listener.Memory");
        brain.Recall(dt);
        if(brain.Entered || brain.Investigated || frame.cue!=0 ||
            (frame.staticNoise && brain.StaticRun>=tuning.staticTolerance && brain.StaticRun-dt<tuning.staticTolerance))
            brain.Remember(frame,brain.Mood.irritation);
        Profiler.EndSample();
        Profiler.BeginSample("Listener.Manifestation");
        if(brain.active!=0)Evaluate(dt);
        else if(!locked && data.clock>=brain.Plan.decision)Decide();
        else if(!locked && data.clock>=relocate)Reposition();
        Profiler.EndSample();
        game.ChangedListener();
        if(checkpoint>=15){checkpoint=0;house.sound.Checkpoint();}
    }

    void Reposition()
    {
        relocate=game.Listener.clock+tuning.relocateEvery*(1+brain.Traits.patience);
        // A sound can draw hidden attention, but never move the visible model.
        if(frame.cue==0 && frame.confidence>.28f && brain.Search<.45f)return;
        var trace=senses.Trace;
        if(!trace.HasValue)return;
        int index=space.Find(previousEar,tuning.hearingRange,false,false,trace);
        if(index<0)return;
        previousEar=index;
        senses.MoveEar(ListenerSpace.Eye(index));
    }
    void Decide()
    {
        var plan=brain.Plan;
        plan.decision=game.Listener.clock+tuning.decideEvery;
        Profiler.BeginSample("Listener.Planning");
        brain.Think(frame,false);
        Profiler.EndSample();
        Profiler.BeginSample("Listener.Decision");
        int allowed=0;
        foreach(var r in tuning.actions)
            if(Allowed(r) && world.Available(r.action))allowed|=1<<(int)r.action;
        ListenerAct act=brain.Choose(frame,allowed,Budget);
        Profiler.EndSample();
        if(act==0)return;
        var rule=brain.Rule(act);
        int index=-1;
        Transform eye=Eye;
        switch(act)
        {
            case ListenerAct.Glass:target=house.steam.glass.bounds.center;break;
            case ListenerAct.Receiver:target=house.sound.transform.position;break;
            case ListenerAct.Lure:
                target=LureDoor.knob.bounds.center;
                break;
            case ListenerAct.Power:target=eye.position+eye.forward*2+Vector3.up;break;
            default:
                index=space.Find(plan.lastAnchor,rule.range,act==ListenerAct.Silhouette,act==ListenerAct.Breath);
                if(index<0){plan.availableAt[(int)act]=game.Listener.clock+tuning.decideEvery*2;return;}
                target=act==ListenerAct.Silhouette?ListenerSpace.Foot(index):act==ListenerAct.Steps?
                    ListenerSpace.Foot(index)+Vector3.up*.14f:ListenerSpace.Eye(index);
                break;
        }
        if(Vector3.Distance(eye.position,target)>rule.range)
        {plan.availableAt[(int)act]=game.Listener.clock+tuning.decideEvery*2;return;}
        float intensity=Mathf.Clamp01(.32f+.36f*brain.Mood.attention+.3f*brain.Mood.hostility);
        if(!world.Begin(act,target,rule.duration,intensity))return;
        brain.Started(act,index);
        target=world.Target;
        var delta=target-eye.position;
        startDistance=delta.magnitude;startDot=Vector3.Dot(eye.forward,delta.normalized);
        if(index>=0){senses.MoveEar(ListenerSpace.Eye(index));previousEar=index;}
        witnessTime=responseTime=0;response=ListenerResponse.None;evidence=frame;
        game.ChangedListener();house.sound.Checkpoint();
    }
    void Evaluate(float dt)
    {
        Vector3 delta=target-Eye.position;
        if(!frame.acousticOnly && frame.confidence>=tuning.detectionFloor)
        {
            witnessTime+=dt;
            evidence=frame;
            var result=ListenerReaction.Read(startDistance,delta.magnitude,startDot,
                Vector3.Dot(Eye.forward,delta.normalized),tuning);
            if(result!=0 && (response==0 || response==ListenerResponse.Turn))response=result;
        }
        if(world.Playing)return;
        brain.stage=ListenerPlan.Evaluate;
        responseTime+=dt;
        if(responseTime<tuning.reactionWindow && (response==0 || responseTime<.85f))return;
        // Unseen reactions are missing data, not indifference.
        brain.Finish(evidence,response!=0?response:witnessTime>=.85f?ListenerResponse.Ignore:ListenerResponse.None);
        game.ChangedListener();house.sound.Checkpoint();
    }
    bool Critical=>(game?.Cry!=null && game.Cry.Reserved) || (narrative!=null && narrative.Locked) || house.steam.penalty.Active ||
        (house.sound.ProtectProgramme && (house.sound.radio.Inspecting ||
         ListenerPerception.Room(Eye.position)==ListenerRoom.Office));
    bool Allowed(ListenerActionRule rule)
    {
        var act=rule.action;
        if(!ListenerNarrative.Permit(Critical,house.sound.radio.Inspecting,frame.listening,act))return false;
        if(act==ListenerAct.Receiver)return frame.staticNoise && brain.StaticRun>=tuning.staticTolerance;

        if(act==ListenerAct.Glass)return frame.room==ListenerRoom.Bath && frame.target==1 && frame.focus>1 &&
            (house.steam.glass.bounds.center-Eye.position).sqrMagnitude<=rule.range*rule.range;
        if(act==ListenerAct.Lure)
        {
            var delta=LureDoor.knob.bounds.center-Eye.position;
            return frame.confidence>=tuning.detectionFloor && !LureDoor.locked &&
                delta.sqrMagnitude<=rule.range*rule.range && delta.sqrMagnitude>1 &&
                Vector3.Dot(delta.normalized,Eye.forward)<.7f;
        }
        if(act==ListenerAct.Power)return !frame.acousticOnly && frame.room!=ListenerRoom.Bath && frame.room!=ListenerRoom.Unknown;
        if(frame.acousticOnly && (act==ListenerAct.Breath || act==ListenerAct.Silhouette))return false;
        return frame.confidence>=tuning.detectionFloor;
    }
    void CancelAction()
    {
        if(brain==null || brain.active==0)return;
        world.End();
        brain.Finish(frame,ListenerResponse.Interrupt);
        game.ChangedListener();
    }
    partial void Interrupt()
    {
        CancelAction();
        world?.End();
        anomalyTime=0;
    }
    partial void Shutdown()
    {
        Interrupt();
        if(house){house.Ear=null;house.Narrative=null;}
        narrative=null;puzzleInProgress=false;
        world?.Dispose();
        brain=null;world=null;senses=null;space=null;radioMemory=null;
        frame=default;previousEar=-1;checkpoint=accumulator=relocate=waterPulse=0;
    }
}
