using System;
using UnityEngine;

public enum CryStage { Locked, BathroomCompleted, Wall, AwaitingTuning, Exposure, Corridor, DoorFound, Reply, Completed }

[Serializable]
public sealed class CryTiming
{
    [Min(0)] public float wallDelay=2, scratchDelay=3.2f, speechDelay=2.65f, fade=.95f;
    [Min(.1f)] public float missingWall=3.1f, missingDoor=2.6f, replyDelay=.64f;
    [Min(1)] public float tuneSeconds=10, poolSeconds=66, restoreSeconds=3.8f;
    [Min(.1f)] public float writingSeconds=3.25f, eraseSeconds=1.4f;
    public float Scratch => wallDelay+scratchDelay;
    public float Speech => Scratch+speechDelay;
    public float WallDuration(float clip) => Speech+(clip>0?clip:missingWall)+fade;
    public float ReplyDuration(float clip) => replyDelay+(clip>0?clip:missingDoor)+fade;
}

[Serializable]
public sealed class CrySave
{
    public int version=1;
    public CryStage stage;
    public RadioCampaign.Assignment channel;
    public float pool;
    public double elapsed;
    // Completed is the unlock. A separate clock distinguishes an old unlocked
    // save, an interrupted reveal and a permanently open passage.
    public double nurserySeconds;
    public bool Unlocked => stage==CryStage.Completed;
    public bool Open => Unlocked && nurserySeconds>=EntryMotion.Duration;
    public bool Opening => Unlocked && nurserySeconds>0 && !Open;
    public bool Hushed => Unlocked && nurserySeconds>=EntryMotion.FirstGap;
    public bool BeginOpening()
    {
        if(!Unlocked || nurserySeconds!=0)return false;
        nurserySeconds=.000001;
        return true;
    }
    public void AdvanceOpening(double dt)
    {
        if(Opening && dt>0 && !double.IsInfinity(dt))
            nurserySeconds=Math.Min(EntryMotion.Duration,nurserySeconds+dt);
    }
    public bool Revealed => stage>=CryStage.AwaitingTuning;
    public bool Physical => stage>=CryStage.Corridor;
    public bool Reserved => stage>CryStage.Locked && stage<CryStage.Completed;
    public float MHz => channel.hundredKHz/10f;
}

// Seconds on the same active game clock as the third puzzle.
public static class EntryMotion
{
    public const double Approach=1.95, FirstGap=3.95, Duration=10.8;
    public static float Ease(double time,double start,double end)
    {
        double u=Math.Min(1,Math.Max(0,(time-start)/(end-start)));
        return (float)(u*u*u*(10+u*(6*u-15)));
    }
    public static float Angle(double t) =>
        9*Ease(t,FirstGap,5.32)+29*Ease(t,5.79,7.54)+56*Ease(t,7.88,10.19);
}

// No scene references. All times are in active game seconds. A broken lock always
// discards the dwell, even while the sound and voltage are still recovering.
public sealed class CrySequence
{
    public readonly CrySave data;
    readonly CryTiming timing;
    public CryStage Stage=>data.stage;
    public float Exposure => Stage==CryStage.Exposure?(float)data.elapsed:0;
    public float Progress => data.Physical?1:Exposure/timing.tuneSeconds;
    public float VoltageLoss {get;private set;}
    public float Wail => data.Hushed?0:Stage==CryStage.Reply?
        1-.65f*Ramp((float)data.elapsed,0,timing.replyDelay+.7f):Ramp(Progress,.75f,1);
    public float RadioCry => data.Physical?0:Ramp(Progress,.5f,.76f)*(1-Ramp(Progress,.79f,1));
    public float StaticSurge => data.Physical?0:Ramp(Progress,.25f,.5f)*(1-Ramp(Progress,.72f,1));
    public float Erase => data.Revealed?Ramp((float)sinceReveal,0,timing.eraseSeconds):0;
    double sinceReveal;
    public float Ink {get;private set;}
    public bool Writing {get;private set;}
    public CrySequence(CrySave record,CryTiming config)
    {
        data=record;timing=config;
        if(data.Revealed)sinceReveal=timing.eraseSeconds;
        if(data.Physical && data.Reserved)VoltageLoss=1;
    }
    static float Ramp(float x,float a,float b)
    {
        float t=Math.Max(0,Math.Min(1,(x-a)/Math.Max(.001f,b-a)));
        return t*t*(3-2*t);
    }
    void Enter(CryStage stage){data.stage=stage;data.elapsed=0;}
    public bool Touch()
    {
        if(Stage!=CryStage.Corridor && Stage!=CryStage.DoorFound)return false;
        Enter(CryStage.Reply);
        return true;
    }
    public bool Tick(double dt,bool locked,bool atDoor,float fog,float wallLength,float doorLength)
    {
        if(!(dt>0) || double.IsInfinity(dt) || Stage==CryStage.Locked)return false;
        var before=Stage;
        float delta=(float)dt;
        Writing=false;
        if(data.Revealed)
        {
            sinceReveal+=dt;
            if(fog<.08f)Ink=0;
            if(Erase>=1 && fog>=.34f && Ink<1)
            {
                Ink=Math.Min(1,Ink+delta/timing.writingSeconds);
                Writing=true;
            }
        }
        if(data.Physical)data.pool=Math.Min(1,data.pool+delta/timing.poolSeconds);
        switch(Stage)
        {
            case CryStage.BathroomCompleted:
                Enter(CryStage.Wall);
                break;
            case CryStage.Wall:
                data.elapsed+=dt;
                if(data.elapsed>=timing.WallDuration(wallLength))Enter(CryStage.AwaitingTuning);
                break;
            case CryStage.AwaitingTuning:
            case CryStage.Exposure:
                if(!locked){if(Stage==CryStage.Exposure)Enter(CryStage.AwaitingTuning);break;}
                data.stage=CryStage.Exposure;
                data.elapsed+=dt;
                if(data.elapsed>=timing.tuneSeconds-1e-6)Enter(CryStage.Corridor);
                break;
            case CryStage.Corridor:
                if(atDoor)Enter(CryStage.DoorFound);
                break;
            case CryStage.Reply:
                data.elapsed+=dt;
                if(data.elapsed>=timing.ReplyDuration(doorLength))Enter(CryStage.Completed);
                break;
        }
        float target=data.Reserved?Ramp(Progress,.5f,.75f):0;
        VoltageLoss=Math.Max(target,VoltageLoss-delta/timing.restoreSeconds);
        return Stage!=before;
    }
}

public sealed partial class RadioCampaign
{
    // Legacy save identifier only. The broadcast itself belongs to the music station.
    public const string CryId="BehindTheDoor";
    internal int BallerinaHundredKHz => ballerinaIndex>=0 ? channels[ballerinaIndex].hundredKHz :
        throw new System.IO.InvalidDataException("Missing ballerina station for the door sequence");
    internal CrySave Cry {get;private set;}
    internal bool OwnsCry(RadioCampaign active) => !rehearsal && ReferenceEquals(this,active) &&
        Complete && Heard && Revealed && Progress==Step.Unlocked && Cry!=null;
    public bool InCry => Cry!=null && Cry.Revealed && Cry.Reserved &&
        Receiving>=0 && Receiving==ballerinaIndex;
    internal void MarkCry() { if(!rehearsal && Cry!=null)Dirty=true; }
    internal bool CryTuned(bool audible) => audible && InCry && Strength>=.99999f;

    void RestoreCry(CrySave saved)
    {
        if(rehearsal || !Complete || !Revealed || !Heard || Progress!=Step.Unlocked)return;
        int center=BallerinaHundredKHz;
        bool assigned=saved?.channel!=null && saved.channel.id==CryId;
        bool valid=saved!=null && saved.version==1 && saved.stage>=CryStage.BathroomCompleted && saved.stage<=CryStage.Completed;
        var stage=valid?saved.stage:CryStage.BathroomCompleted;
        // Keep the remaining reply time. Quitting on the first rattle cannot skip it.
        if(stage==CryStage.Exposure)stage=CryStage.AwaitingTuning;
        double nursery=stage==CryStage.Completed && saved.nurserySeconds>0 &&
            saved.nurserySeconds<=EntryMotion.Duration?saved.nurserySeconds:0;
        Cry=new CrySave{stage=stage,channel=new Assignment{id=CryId,
            hundredKHz=center,
            exposureSeconds=assigned && saved.channel.exposureSeconds>=0 && saved.channel.exposureSeconds<double.PositiveInfinity?
                saved.channel.exposureSeconds:0},
            nurserySeconds=nursery,
            elapsed=(stage==CryStage.Wall || stage==CryStage.Reply) && saved.elapsed>=0 && saved.elapsed<86400?saved.elapsed:0,
            pool=stage>=CryStage.Corridor && saved.pool>=0 && saved.pool<=1?saved.pool:0};
        Dirty|=!valid || !assigned || saved.channel.hundredKHz!=center || saved.stage!=stage || nursery!=saved.nurserySeconds;
    }
}
