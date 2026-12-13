using System;
using System.Collections.Generic;
using System.IO;

// One instance per campaign, independent of the player, receiver pose and Unity RNG.
public sealed class RadioCampaign
{
    public const int Version=1;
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
    }

    // Fixed integer operations keep releases, Mono and IL2CPP in agreement.
    // Use all 128 bits, without platform-dependent string hashes.
    struct Sequence
    {
        ulong state;
        public Sequence(Guid seed)
        {
            state=14695981039346656037UL;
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
            if (string.IsNullOrWhiteSpace(station.id) || !ids.Add(station.id) ||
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
        return Restore(stations,new Snapshot{version=Version,seed=seed.ToString("N"),stations=rows});
    }

    readonly FmBand.Station[] catalog;
    readonly Assignment[] channels;
    public string Seed { get; }
    public int Count => channels.Length;
    public int Receiving { get; private set; }=-1;
    public int Locked { get; private set; }=-1;
    public float Strength { get; private set; }
    public bool Dirty { get; private set; }
    // An empty key means available. Category alone never gates or triggers anything.
    public Func<string,bool> ConditionMet { get; set; }
    public event Action<string,bool> LockChanged;

    RadioCampaign(FmBand.Station[] catalog, Assignment[] channels,string seed)
    {
        this.catalog=catalog;
        this.channels=channels;
        Seed=seed;
    }

    public static RadioCampaign Restore(FmBand.Station[] stations,Snapshot saved)
    {
        Validate(stations);
        if (saved==null || saved.version!=Version || !Guid.TryParseExact(saved.seed,"N",out var seed) ||
            seed==Guid.Empty || saved.stations==null || saved.stations.Length!=stations.Length)
            throw new InvalidDataException("Invalid FM campaign header or catalog");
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
        return new RadioCampaign(stations,ordered,saved.seed);
    }

    internal Snapshot Data => new Snapshot{version=Version,seed=Seed,stations=channels};
    internal void Saved() => Dirty=false;
    public float Center(int i) => channels[i].hundredKHz/10f;
    public double Exposure(int i) => channels[i].exposureSeconds;
    public FmBand.Station Station(int i) => catalog[i];

    public bool Available(int i)
    {
        string key=catalog[i].condition;
        return string.IsNullOrEmpty(key) || (ConditionMet!=null && ConditionMet(key));
    }

    // dt is active listening time. The analogue strength drives audio directly.
    // Only lock notifications use hysteresis, so small retunes don't chatter.
    public void Sample(float dial,bool listening,float dt)
    {
        Receiving=-1;
        Strength=0;
        if (listening)
        {
            for(int i=0;i<channels.Length;i++)
            {
                float strength=catalog[i].Reception(dial,Center(i));
                if (!(strength>0) || !Available(i)) continue;
                Receiving=i;
                Strength=strength;
                if (dt>0 && !float.IsInfinity(dt))
                {
                    channels[i].exposureSeconds+=(double)dt*strength;
                    Dirty=true;
                }
                break;
            }
        }
        int next=Strength>=(Receiving==Locked ? .54f : .78f) ? Receiving : -1;
        if (next==Locked) return;
        int old=Locked;
        Locked=next;
        if (old>=0) LockChanged?.Invoke(channels[old].id,false);
        if (next>=0) LockChanged?.Invoke(channels[next].id,true);
    }
}
