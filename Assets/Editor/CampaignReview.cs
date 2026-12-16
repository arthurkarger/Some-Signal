using System;
using System.IO;
using UnityEngine;

// CI and the editor exercise the production sampler and disk store without
// opening the player's campaign. No test code or synthetic saves ship.
static class CampaignReview
{
    static void Require(bool ok,string what)
    {
        if (!ok) throw new InvalidDataException("FM check failed: "+what);
    }

    public static void Run(FmBand.Station[] catalog)
    {
        const int trials=10000;
        var reversed=(FmBand.Station[])catalog.Clone();
        Array.Reverse(reversed);
        float smallestGap=FmBand.High-FmBand.Low;
        for (int trial=1;trial<=trials;trial++)
        {
            var seed=new Guid(trial,0,0,0,0,0,0,0,0,0,1);
            var a=RadioCampaign.Create(catalog,seed);
            var b=RadioCampaign.Create(reversed,seed);
            Require(a.WhisperMHz==b.WhisperMHz && a.WhisperMHz>=87.9f && a.WhisperMHz<=107.6f,"whisper plan");
            for (int i=0;i<a.Count;i++)
            {
                float mhz=a.Center(i);
                var station=a.Station(i);
                Require(Math.Abs(mhz-a.WhisperMHz)-station.halfWidth>=.4999f,"whisper overlap");
                Require(mhz==b.Center(a.Count-1-i),"seed depends on input order");
                Require(mhz-station.halfWidth>=FmBand.Low-.0001f &&
                        mhz+station.halfWidth<=FmBand.High+.0001f,"band edge");
                for(int j=0;j<i;j++)
                {
                    float gap=Math.Abs(mhz-a.Center(j))-station.halfWidth-a.Station(j).halfWidth;
                    Require(gap>=.0999f,"overlap");
                    smallestGap=Math.Min(smallestGap,gap);
                }
            }
        }
        CheckClue(catalog);
        var impossible=(FmBand.Station[])catalog.Clone();
        impossible[0].halfWidth=12;
        bool refused=false;
        try { RadioCampaign.Create(impossible,Guid.NewGuid()); }
        catch(InvalidDataException) { refused=true; }
        Require(refused,"infeasible catalog");

        var gated=(FmBand.Station[])catalog.Clone();
        gated[0].condition="test";
        var test=RadioCampaign.Create(gated,Guid.NewGuid());
        float center=test.Center(0);
        test.Sample(center,true,1);
        Require(test.Strength==0 && test.Exposure(0)==0,"condition ignored");
        test.ConditionMet=key=>key=="test";
        int locks=0,losses=0;
        test.LockChanged+=(id,on)=>{if(on) locks++; else losses++;};
        test.Sample(center,true,1);
        test.Sample(center+gated[0].tolerance*.9f,true,1);
        Require(test.Strength==1 && test.Locked==0 && locks==1,"lock tolerance");
        float mid=center+(gated[0].halfWidth+gated[0].tolerance)*.5f;
        test.Sample(mid,true,2);
        Require(Math.Abs(test.Strength-.5f)<.001f && losses==1,"fade or lost lock");
        test.Sample(center,false,5);
        Require(test.Receiving<0 && Math.Abs(test.Exposure(0)-3)<.001,"weighted exposure");
        test.Sample(center,true,0);
        Require(locks==2 && Math.Abs(test.Exposure(0)-3)<.001,"pause");

        string dir=Path.Combine(Application.temporaryCachePath,"fm-check-"+Guid.NewGuid().ToString("N"));
        try
        {
            var store=new RadioCampaignStore(dir);
            Require(!store.HasSave,"empty slot");
            var original=store.Open(catalog);
            Require(store.HasSave,"created slot");
            original.ConditionMet=_=>true;
            for (int i=0;i<catalog.Length;i++) original.Sample(original.Center(i),true,i+1);
            store.Save(original);
            var reloaded=new RadioCampaignStore(dir).Open(reversed);
            Require(original.Seed==reloaded.Seed,"recreated campaign");
            for(int i=0;i<original.Count;i++)
            {
                int j=original.Count-1-i;
                Require(original.Center(i)==reloaded.Center(j) && reloaded.Exposure(j)==(original.Station(i).id==RadioCampaign.BallerinaStation ? 0 : i+1),"save by station ID");
            }
            string file=Path.Combine(dir,"radio-campaign.json");
            File.WriteAllText(file,"{}");
            var recovered=store.Open(catalog);
            Require(store.Recovered && recovered.Seed==original.Seed && recovered.Exposure(0)==1,"backup");
            store.Save(recovered);
            var next=store.NewCampaign(catalog);
            Require(next.Seed!=original.Seed && next.Exposure(0)==0 && store.Open(catalog).Seed==next.Seed,"new campaign");
            File.WriteAllText(file,"{}");
            var resetBackup=store.Open(catalog);
            Require(store.Recovered && resetBackup.Seed==next.Seed && resetBackup.Exposure(0)==0,"new campaign replaces backup too");
        }
        finally
        {
            if(Directory.Exists(dir)) Directory.Delete(dir,true);
        }
        Debug.Log($"FM check OK: {trials} seeds, min gap {smallestGap:F3} MHz, order, gates, lock, exposure, reload, backup, reset");
    }

    static void CheckClue(FmBand.Station[] catalog)
    {
        int index=Array.FindIndex(catalog,s=>s.id==RadioCampaign.PictureStation);
        Require(index>=0 && catalog[index].kind==FmBand.Kind.Narrative,"picture programme");
        int ballerina=Array.FindIndex(catalog,s=>s.id==RadioCampaign.BallerinaStation);
        var v1=Array.FindAll(catalog,s=>s.id!=RadioCampaign.PictureStation && s.id!=RadioCampaign.BallerinaStation);
        var v2=Array.FindAll(catalog,s=>s.id!=RadioCampaign.BallerinaStation);
        var frames=new System.Collections.Generic.HashSet<string>();
        for (int n=1;n<=512;n++)
        {
            var seed=new Guid(n,1,2,0,0,0,0,0,0,0,1);
            var old=RadioCampaign.Create(v1,seed);
            var rows=new RadioCampaign.Assignment[v1.Length];
            for(int j=0;j<rows.Length;j++)
                rows[j]=new RadioCampaign.Assignment{id=old.Station(j).id,
                    hundredKHz=(int)Math.Round(old.Center(j)*10),exposureSeconds=j+.5};
            var loaded=RadioCampaign.Restore(catalog,new RadioCampaign.Snapshot{version=1,seed=old.Seed,stations=rows});
            for(int j=0;j<rows.Length;j++)
            {
                int k=Array.FindIndex(catalog,s=>s.id==rows[j].id);
                Require(loaded.Center(k)==old.Center(j) && loaded.Exposure(k)==j+.5,"v1 remapped");
            }
            Require(loaded.Picture==RadioCampaign.Create(catalog,seed).Picture && loaded.Dirty,"v1 picture");
            frames.Add(loaded.Picture);
            if (ballerina>=0)
            {
                // Recreate actual five-channel saves, not merely six-channel saves with a row removed.
                var previous=RadioCampaign.Create(v2,seed);
                int picture=Array.FindIndex(v2,s=>s.id==RadioCampaign.PictureStation);
                if (n%2==0)
                {
                    Require(previous.Sample(previous.Center(picture),true,3),"legacy clue release");
                    Require(previous.Detach(previous.Picture) && previous.Collect() &&
                        previous.RecordDoors(false,true) && previous.RecordDoors(false,false),"legacy unlock");
                }
                var assignments=new RadioCampaign.Assignment[v2.Length];
                for(int j=0;j<assignments.Length;j++)
                    assignments[j]=new RadioCampaign.Assignment{id=v2[j].id,
                        hundredKHz=(int)Math.Round(previous.Center(j)*10),exposureSeconds=j+.25};
                var snapshot=new RadioCampaign.Snapshot{version=RadioCampaign.Version,seed=previous.Seed,
                    stations=assignments,clue=new RadioCampaign.Clue{picture=previous.Picture,step=previous.Progress,
                        confirmedSpiritSightings=true}};
                var upgraded=RadioCampaign.Restore(catalog,snapshot);
                Require(upgraded.Dirty && upgraded.Seed==previous.Seed && upgraded.Picture==previous.Picture &&
                    upgraded.Progress==previous.Progress && upgraded.Available(ballerina)==(n%2==0),
                    "legacy five-channel progress");
                for(int j=0;j<assignments.Length;j++)
                {
                    int k=Array.FindIndex(catalog,s=>s.id==assignments[j].id);
                    Require(upgraded.Center(k)==previous.Center(j) && upgraded.Exposure(k)==j+.25,
                        "legacy five-channel assignment");
                }
            }
        }
        Require(frames.Count==RadioCampaign.Pictures.Count,"unreachable frames");

        string dir=Path.Combine(Application.temporaryCachePath,"clue-"+Guid.NewGuid().ToString("N"));
        try
        {
            var store=new RadioCampaignStore(dir);
            var game=store.NewCampaign(catalog);
            var id=game.Picture;
            float mhz=game.Center(index);
            Action<RadioCampaign.Step> Reload=expected=>
            {
                store.Save(game);
                game=store.Open(catalog);
                Require(game.Progress==expected && game.Picture==id && game.Center(index)==mhz,"checkpoint "+expected);
            };
            if (ballerina>=0)
            {
                game.Sample(game.Center(ballerina),true,1);
                Require(!game.Available(ballerina) && game.Strength==0 && game.Exposure(ballerina)==0,"ballerina locked before puzzle");
            }
            Require(!game.Detach(id) && !game.Collect() && !game.RecordDoors(false,true),"early use");
            Require(!game.BreathHeard && !game.StepsHeard && !game.MarkBreathHeard(),"early bathroom manifestation");
            Require(game.MarkStepsHeard() && !game.MarkStepsHeard(),"steps once");
            Require(!game.RecordSpiritSighting(),"spirit before narrative");
            // The clue now accepts clear off-center reception. Use a genuinely weak
            // signal to verify interruption, rather than the old exact-lock offset.
            float weak=mhz+catalog[index].tolerance+(catalog[index].halfWidth-catalog[index].tolerance)*.9f;
            Require(catalog[index].Reception(weak,mhz)<.85f,"weak interruption fixture");
            game.Sample(mhz,true,2.95f);
            Require(!game.Sample(weak,true,.5f) && game.Progress==RadioCampaign.Step.Listening,"weak signal interrupts listening");
            game.Sample(mhz,true,2.95f);
            game.Sample(mhz,false,.1f);
            game.Sample(mhz,true,2.95f);
            game.Sample(mhz,true,0);
            game.Sample(mhz,true,2.95f);
            Reload(RadioCampaign.Step.Listening);
            for (int i=0;i<180;i++)
                Require(game.Sample(mhz-.07f,true,1f/60)==(i==179),"continuous time "+i);
            Require(!game.Sample(mhz,true,3),"double release");
            Reload(RadioCampaign.Step.Released);
            Require(game.RecordSpiritSighting() && game.RecordSpiritSighting() && !game.RecordSpiritSighting(),"early spirit budget");
            Require(!game.Detach("other") && game.Detach(id) && !game.Detach(id),"frame");
            Reload(RadioCampaign.Step.Fallen);
            Require(!game.RecordDoors(true,true) && game.Collect() && !game.Collect(),"collect");
            Reload(RadioCampaign.Step.Collected);
            if (ballerina>=0) Require(!game.Available(ballerina),"key alone does not unlock music");
            Require(game.RecordDoors(true,true),"unlock");
            Reload(RadioCampaign.Step.Unlocked);
            Require(game.OfficeOpen && game.BathOpen,"open states");
            Require(game.SpiritSightings==2 && game.RecordSpiritSighting(),"spirit saved and later budget");
            Require(game.StepsHeard && !game.MarkStepsHeard(),"steps persist");
            Require(game.MarkBreathHeard() && !game.MarkBreathHeard(),"breath once");
            game.RecordDoors(false,false);
            Reload(RadioCampaign.Step.Unlocked);
            Require(!game.OfficeOpen && !game.BathOpen,"closed states");
            if (ballerina>=0)
            {
                game.Sample(game.Center(ballerina),true,1);
                Require(game.Available(ballerina) && game.Receiving==ballerina && game.Strength==1,
                    "ballerina available after unlock and door close");
                var rows=new System.Collections.Generic.List<RadioCampaign.Assignment>();
                for(int i=0;i<game.Count;i++)
                    if(i!=ballerina) rows.Add(new RadioCampaign.Assignment{id=game.Station(i).id,
                        hundredKHz=(int)Math.Round(game.Center(i)*10),exposureSeconds=game.Exposure(i)});
                var previous=new RadioCampaign.Snapshot{version=RadioCampaign.Version,seed=game.Seed,stations=rows.ToArray(),
                    clue=new RadioCampaign.Clue{picture=game.Picture,step=game.Progress,officeOpen=game.OfficeOpen,
                    bathOpen=game.BathOpen,breathHeard=game.BreathHeard,stepsHeard=game.StepsHeard,
                    spiritSightings=game.SpiritSightings,confirmedSpiritSightings=true}};
                var restored=RadioCampaign.Restore(catalog,previous);
                Require(restored.Dirty && restored.Progress==RadioCampaign.Step.Unlocked &&
                    restored.Available(ballerina) && restored.Seed==game.Seed,"ballerina migration retains unlock");
                for(int i=0;i<game.Count;i++)
                    if(i!=ballerina) Require(restored.Center(i)==game.Center(i) &&
                        restored.Exposure(i)==game.Exposure(i),"ballerina migration retains old channels");
            }
            Require(game.BreathHeard && game.StepsHeard && !game.MarkBreathHeard(),"manifestations persist");
            var next=store.NewCampaign(catalog);
            Require(next.Progress==RadioCampaign.Step.Listening && !next.BathOpen && !next.OfficeOpen,"fresh puzzle");
            if (ballerina>=0) Require(!next.Available(ballerina),"new campaign locks ballerina");
            Require(!next.BreathHeard && !next.StepsHeard,"new campaign resets manifestations");
            Require(game.SpiritSightings==3 && next.SpiritSightings==0,"spirit persistence and reset");
            Require(PeripheralSpiritRules.Behind(Vector3.forward,Vector3.back*2) &&
                PeripheralSpiritRules.Behind(new Vector3(0,1,1),new Vector3(1,-1,-2)) &&
                !PeripheralSpiritRules.Behind(Vector3.forward,Vector3.right*2) &&
                !PeripheralSpiritRules.Behind(Vector3.forward,Vector3.forward*2) &&
                !PeripheralSpiritRules.Behind(Vector3.forward,Vector3.back),"behind player only");
            // A Unity projection matrix looks down negative Z in view space.
            var planes=GeometryUtility.CalculateFrustumPlanes(Matrix4x4.Perspective(90f,1f,.05f,10f));
            Require(!PeripheralSpiritRules.EntersView(planes,new Bounds(Vector3.forward*2,Vector3.one)) &&
                PeripheralSpiritRules.EntersView(planes,new Bounds(Vector3.back*2,Vector3.one)) &&
                PeripheralSpiritRules.EntersView(planes,new Bounds(new Vector3(2.2f,0,-2),Vector3.one)),
                "detect even partial entry");
            Require(!PeripheralSpiritRules.ReadableView(new Vector3(.02f,.5f,2f)) &&
                !PeripheralSpiritRules.ReadableView(new Vector3(.5f,.5f,-2f)) &&
                PeripheralSpiritRules.ReadableView(new Vector3(.5f,.5f,2f)),"start timer only on readable view");
            Require(!PeripheralSpiritRules.ShouldVanish(false,18f) &&
                !PeripheralSpiritRules.ShouldVanish(true,0f) &&
                !PeripheralSpiritRules.ShouldVanish(true,.999f) &&
                PeripheralSpiritRules.ShouldVanish(true,1f) &&
                PeripheralSpiritRules.ShouldVanish(true,1.1f),"one second after first readable view");
            var oldRows=new RadioCampaign.Assignment[game.Count];
            for(int i=0;i<game.Count;i++)
                oldRows[i]=new RadioCampaign.Assignment{id=game.Station(i).id,
                    hundredKHz=(int)Math.Round(game.Center(i)*10),exposureSeconds=game.Exposure(i)};
            var oldSightings=new RadioCampaign.Snapshot{version=RadioCampaign.Version,seed=game.Seed,stations=oldRows,
                clue=new RadioCampaign.Clue{picture=game.Picture,step=game.Progress,officeOpen=game.OfficeOpen,
                    bathOpen=game.BathOpen,breathHeard=game.BreathHeard,stepsHeard=game.StepsHeard,spiritSightings=5}};
            var migrated=RadioCampaign.Restore(catalog,oldSightings);
            Require(migrated.SpiritSightings==0 && migrated.CanSeeSpirit && migrated.Dirty &&
                migrated.Progress==game.Progress && migrated.BathOpen==game.BathOpen &&
                migrated.BreathHeard && migrated.StepsHeard,"recover invisible encounters without resetting campaign");
            Debug.Log("Puzzle check OK: 512 old saves, five pictures, uninterrupted time, wrong channel, power, pause, reload, key, doors and manifestation persistence");
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir,true); }
    }
}
