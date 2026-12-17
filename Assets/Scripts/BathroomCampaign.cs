using System;
using System.Collections.Generic;
using System.IO;

public sealed partial class RadioCampaign
{
    public const string WhisperId="BathroomWhisperTransmission";
    static readonly FmBand.Station WhisperStation=new FmBand.Station {
        id=WhisperId,kind=FmBand.Kind.Narrative,tolerance=.065f,halfWidth=.4f,gain=.74f
    };

    [Serializable]
    public sealed class SteamSave
    {
        public string variant;
        public int code,errors;
        public bool revealed,heard,complete;
        public Assignment channel;
    }

    SteamSave steam;
    bool whisperReady;
    internal BathroomTransmissionVariant Recording { get; private set; }
    internal void LoadWhisper() => Recording=BathroomTransmissionVariant.Resolve(this);
    public bool InWhisper => Receiving==channels.Length;
    public bool HasWhisper => whisperReady;
    public bool Revealed => steam.revealed;
    public bool Heard => steam.heard;
    public bool Complete => steam.complete;
    public int Errors => steam.errors;
    public string Variant => steam.variant;
    public int Combination => steam.code;
    public float WhisperMHz => steam.channel.hundredKHz/10f;

    public static bool Permutation(int code)
    {
        int bits=0;
        for(int j=0;j<4;j++)
        {
            int digit=code%10;
            if(digit<1 || digit>4) return false;
            bits|=1<<digit;
            code/=10;
        }
        return code==0 && bits==30;
    }

    bool Free(int center)
    {
        int radius=Radius(WhisperStation);
        if(center<First+radius || center>Last-radius) return false;
        for(int j=0;j<channels.Length;j++)
            if(Math.Abs(center-channels[j].hundredKHz)<radius+Radius(catalog[j])+Guard) return false;
        return true;
    }

    void RestoreSteam(SteamSave saved,Guid seed)
    {
        // Legacy station rows are immutable. This extension never participates in their shuffle.
        if(saved==null || ((saved.channel==null || (string.IsNullOrEmpty(saved.channel.id) && saved.channel.hundredKHz==0))
            && saved.code==0 && string.IsNullOrEmpty(saved.variant) && !saved.revealed && !saved.heard && !saved.complete && saved.errors==0))
        {
            var choices=new List<int>();
            for(int f=First;f<=Last;f++) if(Free(f)) choices.Add(f);
            if(choices.Count==0) throw new InvalidDataException("No room for the whisper");
            var stream=new Sequence(seed,0x737465616d464dUL);
            steam=new SteamSave{channel=new Assignment{id=WhisperId,hundredKHz=choices[stream.Next(choices.Count)]}};
            Dirty=true;
            return;
        }
        var row=saved.channel;
        if(row==null || row.id!=WhisperId || !Free(row.hundredKHz) || !(row.exposureSeconds>=0 && row.exposureSeconds<double.PositiveInfinity)
            || saved.errors<0 || (saved.complete&&!saved.heard) || (saved.heard&&!saved.revealed)
            || (saved.revealed && (Progress!=Step.Unlocked || saved.code==0))
            || (string.IsNullOrEmpty(saved.variant) ? saved.code!=0 : !Permutation(saved.code)))
            throw new InvalidDataException("Inconsistent bathroom transmission");
        steam=new SteamSave {variant=saved.variant,code=saved.code,errors=saved.errors,
            revealed=saved.revealed,heard=saved.heard,complete=saved.complete,
            channel=new Assignment{id=WhisperId,hundredKHz=row.hundredKHz,exposureSeconds=row.exposureSeconds}};
    }

    // The caller supplies a sorted, unique catalog. Never replace a removed recording.
    internal int PickWhisper(int count) => new Sequence(Guid.ParseExact(Seed,"N"),0x77686973706572UL).Next(count);

    internal bool BindWhisper(string id,int code)
    {
        if(string.IsNullOrWhiteSpace(id) || !Permutation(code)) return false;
        if(steam.code==0)
        {
            steam.variant=id;
            steam.code=code;
            Dirty=true;
        }
        whisperReady=steam.variant==id && steam.code==code;
        return whisperReady;
    }

    internal bool RevealWhisper()
    {
        if(Progress!=Step.Unlocked || !whisperReady || Revealed) return false;
        steam.revealed=Dirty=true;
        return true;
    }

    internal bool DiscoverWhisper()
    {
        if(!Revealed || Heard || !whisperReady || !InWhisper || Strength<1f) return false;
        steam.heard=Dirty=true;
        return true;
    }

    public enum TileResult { Ignored, Progress, Error, Solved }
    int cursor;
    internal void ForgetAttempt() => cursor=0;

    internal TileResult Press(int tile)
    {
        if(!whisperReady || !Heard || Complete || tile<1 || tile>4) return TileResult.Ignored;
        int divisor=cursor==0?1000:cursor==1?100:cursor==2?10:1;
        if(tile!=steam.code/divisor%10)
        {
            cursor=0;
            if(steam.errors<int.MaxValue) steam.errors++;
            Dirty=true;
            return TileResult.Error;
        }
        if(++cursor<4) return TileResult.Progress;
        steam.complete=Dirty=true;
        BeginListener(false);
        RestoreCry(null);
        cursor=0;
        return TileResult.Solved;
    }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    internal void ResetWhisper()
    {
        steam.complete=steam.revealed=steam.heard=false;
        cursor=steam.errors=0;
        Dirty=true;
    }
#endif
}
