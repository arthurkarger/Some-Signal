using System;
using System.IO;
using UnityEngine;

// The current game has a single active campaign. A slot manager can provide
// a different directory without changing the radio or its generated catalog.
public sealed class RadioCampaignStore
{
    readonly string path;
    readonly string backup;
    public bool Recovered { get; private set; }
    public bool HasSave => File.Exists(path) || File.Exists(backup);

    public RadioCampaignStore(string folder)
    {
        path=Path.Combine(folder,"radio-campaign.json");
        backup=path+".bak";
    }

    RadioCampaign Read(string file,FmBand.Station[] stations)
    {
        var snapshot=JsonUtility.FromJson<RadioCampaign.Snapshot>(File.ReadAllText(file));
        var game=RadioCampaign.Restore(stations,snapshot);
        game.LoadWhisper();
        return game;
    }

    public RadioCampaign Open(FmBand.Station[] stations)
    {
        if (!HasSave)
            return NewCampaign(stations);

        Recovered=false;
        try { return Read(path,stations); }
        catch (Exception e) when (e is IOException || e is InvalidDataException || e is ArgumentException)
        {
            // Never regenerate an existing save just because validation failed.
            var restored=Read(backup,stations);
            Recovered=true;
            return restored;
        }
    }

    public RadioCampaign NewCampaign(FmBand.Station[] stations)
    {
        var next=RadioCampaign.Create(stations,Guid.NewGuid());
        next.LoadWhisper();
        Save(next);
        return next;
    }

    static void Commit(string file,string json)
    {
        // Same-directory renames work on desktop and Android. The other
        // complete copy stays readable throughout each replacement.
        string temp=file+".tmp";
        File.WriteAllText(temp,json);
        if (File.Exists(file)) File.Delete(file);
        File.Move(temp,file);
    }

    public void Save(RadioCampaign campaign)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string json=JsonUtility.ToJson(campaign.Data);
        Commit(path,json);
        Commit(backup,json);
        Recovered=false;
        campaign.Saved();
    }
}
