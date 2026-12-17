using System;
using System.Collections.Generic;
using System.IO;

// One instance per campaign, independent of the player, receiver pose and Unity RNG.
public sealed partial class RadioCampaign
{
    public const int Version=2;
    public const string BallerinaStation="ballerina";
    public const string BathroomCondition="bathroom-unlocked";
    const int First=(int)(FmBand.Low*10), Last=(int)(FmBand.High*10);
    const int Guard=1; // Leave at least 100 kHz of silence between reception skirts.

    [Serializable]
    public sealed class Assignment
    {
        public string id;
        public int hundredKHz;
        public double exposureSeconds;
    }

    [Serializable]
    public sealed class Snapshot
    {
        public int version;
        public string seed;
        public Assignment[] stations;
        public Clue clue;
        public SteamSave steam;
        public string listener;
        public CrySave cry;
    }

    // Fixed integer operations keep releases, Mono and IL2CPP in agreement.
    // Use all 128 bits, without platform-dependent string hashes.
    struct Sequence
    {
        ulong state;
        public Sequence(Guid seed,ulong salt=0)
        {
            state=14695981039346656037UL ^ salt;
            foreach (byte b in seed.ToByteArray())
                state=unchecked((state^b)*1099511628211UL);
        }
        public int Next(int count)
        {
            unchecked
            {
                ulong x=state+=0x9E3779B97F4A7C15UL;
                x=(x^(x>>30))*0xBF58476D1CE4E5B9UL;
                x=(x^(x>>27))*0x94D049BB133111EBUL;
                return (int)((x^(x>>31))%(ulong)count);
            }
        }
    }

    static int Radius(FmBand.Station station) => (int)Math.Ceiling(10f*station.halfWidth);

    public static int Validate(FmBand.Station[] stations)
    {
        if (stations==null || stations.Length==0) throw new InvalidDataException("Empty FM band");
        var ids=new HashSet<string>(StringComparer.Ordinal);
        int spare=Last-First-(stations.Length-1)*Guard;
        foreach (var station in stations)
        {
            if (string.IsNullOrWhiteSpace(station.id) || station.id==WhisperId || station.id==CryId || !ids.Add(station.id) ||
                !(station.tolerance>=0 && station.tolerance<station.halfWidth &&
                  station.halfWidth>=.05f && station.halfWidth<=FmBand.High-FmBand.Low))
                throw new InvalidDataException("Invalid FM station "+station.id);
            spare-=2*Radius(station);
        }
        if (spare<0) throw new InvalidDataException("FM reception windows exceed the band");
        return spare;
    }

    public static RadioCampaign Create(FmBand.Station[] stations,Guid seed)
    {
        int spare=Validate(stations);
        if (seed==Guid.Empty) throw new ArgumentException("Empty campaign seed");
        var rng=new Sequence(seed);
        var order=(FmBand.Station[])stations.Clone();
        Array.Sort(order,(a,b)=>string.CompareOrdinal(a.id,b.id));
        for (int i=order.Length-1;i>0;i--)
        {
            int j=rng.Next(i+1);
            var temp=order[i]; order[i]=order[j]; order[j]=temp;
        }

        // Split the unused spectrum between stations and both ends. Packing
        // once avoids retry loops and always succeeds if the widths fit.
        var cuts=new int[order.Length];
        for(int i=0;i<cuts.Length;i++) cuts[i]=rng.Next(spare+1);
        Array.Sort(cuts);
        var rows=new Assignment[order.Length];
        int edge=First;
        for(int i=0;i<rows.Length;i++)
        {
            int radius=Radius(order[i]);
            rows[i]=new Assignment{id=order[i].id,hundredKHz=edge+radius+cuts[i]};
            edge+=2*radius+Guard;
        }
        return Restore(stations,new Snapshot{version=Version,seed=seed.ToString("N"),stations=rows,clue=SelectPicture(seed)});
    }

    readonly FmBand.Station[] catalog;
    readonly Assignment[] channels;
    public string Seed { get; }
    public int Count => channels.Length+(Cry!=null && Cry.Revealed?2:whisperReady && Revealed?1:0);
    public int Receiving { get; private set; }=-1;
    public int Locked { get; private set; }=-1;
    public float Strength { get; private set; }
    public bool Dirty { get; private set; }
    // An empty key means available. Category alone never gates or triggers anything.
    public Func<string,bool> ConditionMet { get; set; }
    public event Action<string,bool> LockChanged;

    RadioCampaign(FmBand.Station[] catalog, Assignment[] channels,string seed,Clue clue)
    {
        this.catalog=catalog;
        this.channels=channels;
        Seed=seed;
        this.clue=new Clue{picture=clue.picture,step=clue.step,officeOpen=clue.officeOpen,bathOpen=clue.bathOpen,breathHeard=clue.breathHeard,stepsHeard=clue.stepsHeard,spiritSightings=clue.confirmedSpiritSightings?Math.Max(0,Math.Min(5,clue.spiritSightings)):0,confirmedSpiritSightings=true};
    }

    public static RadioCampaign Restore(FmBand.Station[] stations,Snapshot saved)
    {
        Validate(stations);
        if (saved==null || !Guid.TryParseExact(saved.seed,"N",out var seed) ||
            seed==Guid.Empty || saved.stations==null)
            throw new InvalidDataException("Invalid FM campaign header or catalog");
        bool legacy=saved.version==1;
        int ballerina=Array.FindIndex(stations,s=>s.id==BallerinaStation);
        if (legacy) saved=Upgrade(ballerina<0 ? stations : Array.FindAll(stations,s=>s.id!=BallerinaStation),saved,seed);
        bool added=ballerina>=0 && saved.version==Version &&
            saved.stations.Length==stations.Length-1 &&
            !Array.Exists(saved.stations,row=>row!=null && row.id==BallerinaStation);
        if (added) saved=AddBallerina(stations,saved,seed,ballerina);
        if (saved.version!=Version || saved.stations.Length!=stations.Length || saved.clue==null ||
            Array.IndexOf(Candidates,saved.clue.picture)<0 || saved.clue.step<Step.Listening ||
            saved.clue.step>Step.Unlocked || (saved.clue.bathOpen && saved.clue.step!=Step.Unlocked))
            throw new InvalidDataException("Invalid campaign progress");
        var ordered=new Assignment[stations.Length];
        for(int i=0;i<stations.Length;i++)
        {
            var def=stations[i];
            var row=Array.Find(saved.stations,x=>x!=null && x.id==def.id);
            int radius=Radius(def);
            if (row==null || row.hundredKHz<First+radius || row.hundredKHz>Last-radius ||
                !(row.exposureSeconds>=0 && row.exposureSeconds<double.PositiveInfinity))
                throw new InvalidDataException("Missing or invalid FM assignment "+def.id);
            for(int j=0;j<i;j++)
                if (Math.Abs(row.hundredKHz-ordered[j].hundredKHz)<radius+Radius(stations[j])+Guard)
                    throw new InvalidDataException("Overlapping FM assignments");
            ordered[i]=new Assignment{id=def.id,hundredKHz=row.hundredKHz,exposureSeconds=row.exposureSeconds};
        }
        var result=new RadioCampaign(stations,ordered,saved.seed,saved.clue){Dirty=legacy || added || !saved.clue.confirmedSpiritSightings};
        result.RestoreSteam(saved.steam,seed);
        result.RestoreListener(saved.listener);
        result.RestoreCry(saved.cry);
        return result;
    }

    // Keep every existing frequency and all progress when adding the new programme.
    static Snapshot AddBallerina(FmBand.Station[] stations,Snapshot saved,Guid seed,int index)
    {
        int radius=Radius(stations[index]);
        var free=new List<int>();
        foreach(var row in saved.stations)
        {
            if (row==null || Array.FindIndex(stations,s=>s.id==row.id)<0)
                throw new InvalidDataException("Invalid existing FM assignment");
        }
        for (int center=First+radius;center<=Last-radius;center++)
        {
            bool fits=true;
            foreach (var row in saved.stations)
            {
                int other=Array.FindIndex(stations,s=>s.id==row.id);
                if (Math.Abs((long)center-row.hundredKHz)<radius+Radius(stations[other])+Guard)
                { fits=false; break; }
            }
            if (fits) free.Add(center);
        }
        if (free.Count==0) throw new InvalidDataException("No free FM slot for ballerina");
        var rows=new Assignment[stations.Length];
        saved.stations.CopyTo(rows,0);
        rows[rows.Length-1]=new Assignment{id=BallerinaStation,
            hundredKHz=free[new Sequence(seed,0x62616c6c6572696eUL).Next(free.Count)]};
        return new Snapshot{version=Version,seed=saved.seed,stations=rows,clue=saved.clue,steam=saved.steam,listener=saved.listener,cry=saved.cry};
    }

    internal Snapshot Data => new Snapshot{version=Version,seed=Seed,stations=channels,clue=clue,steam=steam,cry=Cry,
        listener=Listener==null?null:UnityEngine.JsonUtility.ToJson(Listener)};
    internal void Saved() => Dirty=false;
    Assignment Row(int i) => i==channels.Length+1?Cry.channel:i==channels.Length?steam.channel:channels[i];
    public float Center(int i) => Row(i).hundredKHz/10f;
    public double Exposure(int i) => Row(i).exposureSeconds;
    public FmBand.Station Station(int i) => i==channels.Length+1?CryStation:i==channels.Length?WhisperStation:catalog[i];

    public bool Available(int i)
    {
        if(i==channels.Length+1)return Cry!=null && Cry.Revealed;
        if(i==channels.Length) return whisperReady && Revealed;
        string key=catalog[i].condition;
        if (catalog[i].id==BallerinaStation || key==BathroomCondition)
            return Progress==Step.Unlocked;
        return string.IsNullOrEmpty(key) || (ConditionMet!=null && ConditionMet(key));
    }

    // dt is active listening time. The analogue strength drives audio directly.
    // Only lock notifications use hysteresis, so small retunes don't chatter.
    public bool Sample(float dial,bool listening,float dt)
    {
        Receiving=-1;
        Strength=0;
        if (listening)
        {
            for(int i=0;i<Count;i++)
            {
                float strength=Station(i).Reception(dial,Center(i));
                if (!(strength>0) || !Available(i)) continue;
                Receiving=i;
                Strength=strength;
                if (dt>0 && !float.IsInfinity(dt))
                {
                    Row(i).exposureSeconds+=(double)dt*strength;
                    Dirty=true;
                }
                break;
            }
        }
        int next=Strength>=(Receiving==Locked ? .54f : .78f) ? Receiving : -1;
        bool released=Listen(dial,dt);
        if (next==Locked) return released;
        int old=Locked;
        Locked=next;
        if (old>=0) LockChanged?.Invoke(Row(old).id,false);
        if (next>=0) LockChanged?.Invoke(Row(next).id,true);
        return released;
    }
}
