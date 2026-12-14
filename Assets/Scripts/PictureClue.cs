using System;
using System.Collections.Generic;
using System.IO;

// Shares a checkpoint with the FM map. Only completed steps survive a reload.
// Listening exposure and the receiver's hysteresis are deliberately independent.
public sealed partial class RadioCampaign
{
    public const string PictureStation="canvas";
    public enum Step { Listening, Released, Fallen, Collected, Unlocked }
    static readonly string[] Candidates={"Marsh","Coast","Woods","Pier","Trees"};
    public static IReadOnlyList<string> Pictures => Candidates;

    [Serializable]
    public sealed class Clue
    {
        public string picture;
        public Step step;
        public bool officeOpen,bathOpen;
        public bool breathHeard,stepsHeard;
        public int spiritSightings;
        public bool confirmedSpiritSightings;
    }

    static Clue SelectPicture(Guid seed)
    {
        // A separate stream keeps the picture independent of catalog order and size.
        var stream=new Sequence(seed,0x70696374757265UL);
        return new Clue{picture=Candidates[stream.Next(Candidates.Length)],confirmedSpiritSightings=true};
    }

    readonly Clue clue;
    double consecutive;
    public Step Progress => clue.step;
    public string Picture => clue.picture;
    public bool OfficeOpen => clue.officeOpen;
    public bool BathOpen => clue.bathOpen;

    public int SpiritSightings => clue.spiritSightings;
    public bool CanSeeSpirit => Progress>=Step.Released &&
        SpiritSightings<(Progress==Step.Unlocked?5:2);

    public bool RecordSpiritSighting()
    {
        if (!CanSeeSpirit) return false;
        clue.spiritSightings++;
        Dirty=true;
        return true;
    }

    public bool BreathHeard => clue.breathHeard;
    public bool StepsHeard => clue.stepsHeard;

    public bool MarkBreathHeard()
    {
        if (clue.breathHeard || Progress!=Step.Unlocked) return false;
        clue.breathHeard=true;
        Dirty=true;
        return true;
    }

    public bool MarkStepsHeard()
    {
        if (clue.stepsHeard) return false;
        clue.stepsHeard=true;
        Dirty=true;
        return true;
    }

    bool Listen(float dial,float seconds)
    {
        if (Progress!=Step.Listening) return false;
        int i=Receiving;
        if (i<0 || catalog[i].id!=PictureStation || !(seconds>0) || float.IsInfinity(seconds) ||
            Math.Abs(dial-Center(i))>catalog[i].tolerance+.00001f)
        {
            consecutive=0;
            return false;
        }
        consecutive+=seconds;
        if (consecutive<3.0-1e-6) return false;
        clue.step=Step.Released;
        Dirty=true;
        return true;
    }

    public bool Detach(string picture)
    {
        if (Progress!=Step.Released || picture!=Picture) return false;
        clue.step=Step.Fallen;
        Dirty=true;
        return true;
    }

    public bool Collect()
    {
        if (Progress!=Step.Fallen) return false;
        clue.step=Step.Collected;
        Dirty=true;
        return true;
    }

    public bool RecordDoors(bool office,bool bath)
    {
        if (bath && Progress<Step.Collected) return false;
        if (bath) clue.step=Step.Unlocked;
        clue.officeOpen=office;
        clue.bathOpen=bath;
        Dirty=true;
        return true;
    }

    // A v1 campaign already has four known channels. Insert only the new one
    // in a free 100 kHz slot. Validate every original row in Restore as usual.
    static Snapshot Upgrade(FmBand.Station[] catalog,Snapshot old,Guid seed)
    {
        int extra=Array.FindIndex(catalog,s=>s.id==PictureStation);
        if (extra<0 || old.stations.Length!=catalog.Length-1)
            throw new InvalidDataException("Unexpected v1 FM plan");
        int radius=Radius(catalog[extra]);
        var free=new List<int>();
        for (int center=First+radius;center<=Last-radius;center++)
        {
            bool fits=true;
            foreach (var row in old.stations)
            {
                if (row==null || row.id==PictureStation || row.hundredKHz<First || row.hundredKHz>Last)
                    throw new InvalidDataException("Invalid legacy FM row");
                int index=Array.FindIndex(catalog,s=>s.id==row.id);
                if (index<0) throw new InvalidDataException("Unknown legacy FM row");
                if (Math.Abs(center-row.hundredKHz)<radius+Radius(catalog[index])+Guard) { fits=false; break; }
            }
            if (fits) free.Add(center);
        }
        if (free.Count==0) throw new InvalidDataException("No free FM channel");
        var rows=new Assignment[catalog.Length];
        old.stations.CopyTo(rows,0);
        rows[rows.Length-1]=new Assignment{id=PictureStation,hundredKHz=free[new Sequence(seed).Next(free.Count)]};
        return new Snapshot{version=Version,seed=old.seed,stations=rows,clue=SelectPicture(seed)};
    }
}
