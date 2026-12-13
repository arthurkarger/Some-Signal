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
            for (int i=0;i<a.Count;i++)
            {
                float mhz=a.Center(i);
                var station=a.Station(i);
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
            var original=store.Open(catalog);
            original.ConditionMet=_=>true;
            for (int i=0;i<catalog.Length;i++) original.Sample(original.Center(i),true,i+1);
            store.Save(original);
            var reloaded=new RadioCampaignStore(dir).Open(reversed);
            Require(original.Seed==reloaded.Seed,"recreated campaign");
            for(int i=0;i<original.Count;i++)
            {
                int j=original.Count-1-i;
                Require(original.Center(i)==reloaded.Center(j) && reloaded.Exposure(j)==i+1,"save by station ID");
            }
            string file=Path.Combine(dir,"radio-campaign.json");
            File.WriteAllText(file,"{}");
            var recovered=store.Open(catalog);
            Require(store.Recovered && recovered.Seed==original.Seed && recovered.Exposure(0)==1,"backup");
            store.Save(recovered);
            var next=store.NewCampaign(catalog);
            Require(next.Seed!=original.Seed && next.Exposure(0)==0 && store.Open(catalog).Seed==next.Seed,"new campaign");
        }
        finally
        {
            if(Directory.Exists(dir)) Directory.Delete(dir,true);
        }
        Debug.Log($"FM check OK: {trials} seeds, min gap {smallestGap:F3} MHz, order, gates, lock, exposure, reload, backup, reset");
    }
}
