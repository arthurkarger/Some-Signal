// Standalone production-logic checks, outside Assets. Run with check_steam.sh.
// Minimal substitutes only for Unity serialization, clip metadata, attributes and FM math.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Runtime.Serialization.Json;
using UnityEngine;
using Game=RadioCampaign;
using Result=RadioCampaign.TileResult;
using Variant=BathroomTransmissionVariant;

namespace UnityEngine
{
    public class MinAttribute:Attribute {public MinAttribute(float a){}}
    public class RangeAttribute:Attribute {public RangeAttribute(float a,float b){}}
    public class CreateAssetMenuAttribute:Attribute {public string menuName;}
    public class ScriptableObject {}
    public class AudioClip {public int samples=1;public static implicit operator bool(AudioClip a)=>a!=null;}
    public static class Mathf
    {
        public static float Sqrt(float x)=>(float)Math.Sqrt(x);
        public static float Abs(float x)=>Math.Abs(x);
        public static float SmoothStep(float a,float b,float x)=>a+(b-a)*x*x*(3-2*x);
        public static float InverseLerp(float a,float b,float x)=>Math.Max(0,Math.Min(1,(x-a)/(b-a)));
    }
    public static class Resources
    {
        public static Variant[] items=new Variant[0];
        public static T[] LoadAll<T>(string path)=>(T[])items.Clone();
    }
    public static class JsonUtility
    {
        public static T FromJson<T>(string text)
        {
            using(var s=new MemoryStream(Encoding.UTF8.GetBytes(text)))
                return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(s);
        }
        public static string ToJson(object value)
        {
            using(var s=new MemoryStream())
            {
                new DataContractJsonSerializer(value.GetType()).WriteObject(s,value);
                return Encoding.UTF8.GetString(s.ToArray());
            }
        }
    }
}
static class SteamChecks
{
    [System.Runtime.Serialization.DataContract] public class Catalog {[System.Runtime.Serialization.DataMember] public Row[] stations=null;}
    [System.Runtime.Serialization.DataContract] public class Row {
        [System.Runtime.Serialization.DataMember] public string id=null,condition=null;
        [System.Runtime.Serialization.DataMember] public float halfWidth=0,tolerance=0,gain=0;
        [System.Runtime.Serialization.DataMember] public FmBand.Kind kind=0;
    }
    static FmBand.Station[] band;
    static int tests;
    static void Check(bool ok,string reason)
    {
        if(!ok) throw new Exception(reason);
        tests++;
    }
    static Variant Make(string id,int code) => new Variant {identifier=id,voice=new AudioClip(),humming=new AudioClip(),
        tiles=new[]{code/1000,code/100%10,code/10%10,code%10}};
    static void OpenDoor(Game g)
    {
        Check(g.Listener==null,"dormant on creation");
        int i=Array.FindIndex(band,s=>s.id==Game.PictureStation);
        Check(!g.RevealWhisper() && g.Sample(g.Center(i),true,3) && g.Listener==null &&
            g.Detach(g.Picture) && g.Collect() && g.Listener==null &&
            !g.RevealWhisper() && g.RecordDoors(true,true),"first puzzle");
        Check(g.Listener==null,"bathroom unlocked");
    }
    static void Climate()
    {
        foreach(int rate in new[]{30,60,90,120,144})
        {
            var c=new BathroomHumidityController();
            for(int j=0;j<4;j++)
            {
                c.Toggle();
                for(int i=1;i<rate*10;i++) c.Tick(1d/rate,0);
                c.Toggle();
                Check(c.Seconds==0 && c.Fog==0 && c.Steam==0 && c.Writing==0,"short cycling");
            }
            c.Toggle();
            c.Tick(10,0);
            Check(!c.Finished && c.Steam==0 && c.Wet>0,"ten seconds");
            c.Tick(1d/rate,0);
            Check(c.Steam>0 && c.Fog>0 && c.Writing==0,"steam");
            float previous=0;
            for(int i=0;i<rate*16;i++)
            {
                c.Tick(1d/rate,0);
                Check(c.Writing>=previous && (c.Fog>=.52f || c.Writing==0),"stroke order");
                previous=c.Writing;
            }
            Check(c.Finished,"finished frequency");
            c.Toggle();
            c.Tick(10,1);
            Check(c.Steam<c.Fog && c.Fog>0,"slow clearing");
            c.Tick(60,1);
            Check(c.Writing==0 && !c.Running,"rearm");
            c.Toggle();c.Tick(24,0);
            Check(!c.Finished,"interrupted reveal");
            c.Clear();
            Check(c.Writing==0 && !c.Running && c.Fog==0,"reload");
        }
        var p=new BathroomFailureController();
        float prior=0;
        for(int n=1;n<=6;n++)
        {
            p.Begin(n);p.Begin(22);
            float peak=0;
            bool hidden=false;
            for(int i=0;i<650 && p.Active;i++)
            {
                p.Tick(1f/60);
                peak=Math.Max(peak,p.Dimming);
                if(p.Hidden) { hidden=true;Check(p.Breath>0 && p.Near>0,"breath envelope"); }
            }
            Check(hidden && peak>=prior && peak<=.65f && (n<=3 || peak==prior),"tier cap");
            Check(!p.Active && !p.Hidden && p.Breath==0 && p.Dimming==0,"restore");
            prior=peak;
        }
    }
    static void Campaigns(string dir)
    {
        var catalog=new List<Variant>();
        for(int c=0;c<10000;c++) if(Game.Permutation(c)) catalog.Add(Make("take"+c,c));
        Check(catalog.Count==24,"permutations");
        var invalid=Make("bad",3142);
        foreach(var t in new[]{null,new int[0],new[]{1,2,3},new[]{1,1,2,3},new[]{5,3,2,1},new[]{0,2,3,4}})
        { invalid.tiles=t;Check(invalid.Issue!=null,"invalid sequence"); }
        var missing=Make("missing",3142);missing.voice=null;
        var solo=Make("whisper-en-3142",3142);solo.humming=null;
        Check(solo.Issue!=null,"missing required humming");
        solo.allowSoloVoice=true;
        Check(solo.Issue==null,"valid solo voice");
        solo.voice=null;
        Check(solo.Issue!=null,"no empty solo voice");
        foreach(var take in catalog){take.humming=null;take.allowSoloVoice=true;}
        Resources.items=new[]{invalid,missing,Make("dup",3142),Make("dup",1432)};
        var store=new RadioCampaignStore(dir);
        Game g=store.NewCampaign(band);
        OpenDoor(g);
        Check(!g.HasWhisper && !g.RevealWhisper(),"no complete take");
        var old=g.Data;old.steam=null;
        old.listener=JsonUtility.ToJson(new ListenerRecord{campaign=old.seed,phase=ListenerPhase.Observing});
        var migrated=Game.Restore(band,old);
        Check(migrated.Listener==null,"forged premature activation");
        Check(migrated.Seed==g.Seed && migrated.BathOpen && migrated.OfficeOpen &&
              migrated.WhisperMHz==g.WhisperMHz && migrated.Picture==g.Picture,"v2 save");
        var v1=new Game.Snapshot{seed=old.seed,version=1,stations=Array.FindAll(old.stations,
            r=>r.id!=Game.BallerinaStation && r.id!=Game.PictureStation)};
        var legacy=Game.Restore(band,v1);
        foreach(var row in v1.stations)
            Check(legacy.Center(Array.FindIndex(band,s=>s.id==row.id))==row.hundredKHz/10f,"v1 map");
        Resources.items=catalog.ToArray();
        var chosen=new HashSet<int>();
        var channels=new HashSet<float>();
        var reverse=(FmBand.Station[])band.Clone();Array.Reverse(reverse);
        float minGap=999;
        for(int n=1;n<=10000;n++)
        {
            var seed=new Guid(n,0,0,0,0,0,0,0,0,0,1);
            var a=Game.Create(band,seed);a.LoadWhisper();
            Array.Reverse(Resources.items);
            var b=Game.Create(reverse,seed);b.LoadWhisper();
            CryChecks.Seed(a,b,Check);
            chosen.Add(a.Combination);channels.Add(a.WhisperMHz);
            Check(a.HasWhisper && a.Combination==b.Combination && a.WhisperMHz==b.WhisperMHz &&
                a.WhisperMHz>=87.9f && a.WhisperMHz<=107.6f,"determinism");
            for(int i=0;i<band.Length;i++)
            {
                float gap=Math.Abs(a.WhisperMHz-a.Center(i))-band[i].halfWidth-.4f;
                minGap=Math.Min(gap,minGap);
                Check(a.Center(i)==b.Center(band.Length-i-1) && gap>=.0999f,"band margins");
            }
            a.Sample(a.WhisperMHz,true,.01f);
            Check(!a.InWhisper && !a.DiscoverWhisper() && a.Press(3)==Result.Ignored,"locked");
        }
        Check(chosen.Count==24,"coverage");
        Console.WriteLine("10000 seeds, "+channels.Count+" centers, min gap "+minGap+" MHz, "+chosen.Count+" codes");
        foreach(var v in catalog)
        {
            Resources.items=new[]{v};
            g=store.NewCampaign(band);OpenDoor(g);
            var heat=new BathroomHumidityController();
            heat.Toggle();
            Check(heat.Running && g.Listener==null,"shower isolated");
            string seed=g.Seed;
            float f=g.WhisperMHz;
            g.Sample(f,true,5);
            Check(!g.InWhisper && g.RevealWhisper() && !g.RevealWhisper() && g.Listener==null,"no early reception");
            store.Save(g);
            Resources.items=catalog.ToArray();
            g=store.Open(band);
            Check(g.RecordDoors(false,false) && g.Recording==v && g.Combination==v.Code && g.WhisperMHz==f,"catalog addition");
            g.Sample(f+.2f,true,.01f);
            Check(g.InWhisper && g.Strength>0 && g.Strength<1 && !g.DiscoverWhisper(),"skirt");
            g.Sample(f,true,.01f);
            Check(g.Center(g.Receiving)==f && g.DiscoverWhisper() && !g.DiscoverWhisper() && g.Listener==null,"exact tuning");
            for(int j=0;j<4;j++)
            {
                for(int k=0;k<j;k++) Check(g.Press(v.tiles[k])==Result.Progress,"partial");
                Check(g.Press(v.tiles[j]%4+1)==Result.Error && g.Errors==j+1 && g.Listener==null,"error");
                store.Save(g);
                g=store.Open(band);
                Check(!g.Complete && g.Heard && g.Errors==j+1 && g.Seed==seed && !g.BathOpen &&
                    g.Progress==Game.Step.Unlocked && g.Combination==v.Code,"failure reload");
            }
            Check(g.Listener==null,"no profile before completion");
            g.Sample(g.BallerinaHundredKHz/10f,true,25);
            Check(g.Receiving>=0 && g.Station(g.Receiving).id==Game.BallerinaStation &&
                !g.CryTuned(true) && g.Cry==null,"music before tile solution gives no puzzle credit");
            var mock=Game.Restore(band,g.Data);
            mock.IsolateRehearsal();mock.LoadWhisper();
            foreach(int digit in v.tiles) mock.Press(digit);
            Check(mock.Complete && !mock.OwnsListener(g) && mock.Cry==null && g.Cry==null && mock.Listener==null && g.Listener==null,"sandbox");
            Check(g.Press(v.tiles[0])==Result.Progress,"abandoned");
            store.Save(g);
            Resources.items=new[]{Make(v.identifier,v.Code==1234?4321:1234)};
            g=store.Open(band);
            Check(!g.HasWhisper && g.Combination==v.Code && g.Press(1)==Result.Ignored,"mismatched recording");
            Resources.items=catalog.ToArray();g=store.Open(band);
            for(int i=0;i<4;i++)
            {
                Check(g.Press(v.tiles[i])==(i==3?Result.Solved:Result.Progress),"solve");
                Check((g.Cry!=null)==(i==3) && g.OwnsListener(g)==(i==3),"only fourth tile");
            }
            var tuning=new ListenerTuning();
            Check(g.Listener.phase==ListenerPhase.Quiet && !g.Listener.Advance(9,tuning),"silence");
            store.Save(g);g=store.Open(band);
            Check(g.Listener.Advance(4,tuning) && g.Listener.phase==ListenerPhase.Anomaly,"once");
            Check(g.Listener.Advance(7,tuning) && !g.Listener.Advance(100,tuning),"idempotent");
            var listener=new ListenerBrain(g.Listener,tuning);
            listener.Profile(new ListenerFrame{room=ListenerRoom.Hall,confidence=.9f},.25f);
            listener.Remember(new ListenerFrame{room=ListenerRoom.Hall,confidence=.8f},.2f,ListenerAct.Steps,ListenerResponse.Turn);
            store.Save(g);g=store.Open(band);
            Check(g.Listener.initialized && g.Listener.history.memories[0].action==ListenerAct.Steps &&
                g.Listener.profile.visits[1]==1 && g.Listener.traits.radio==listener.Traits.radio,"active memory disk roundtrip");
            var ancient=g.Data;ancient.listener="{broken";
            var recovered=Game.Restore(band,ancient);
            Check(recovered.Complete && recovered.Listener!=null && recovered.Seed==seed && recovered.WhisperMHz==f &&
                recovered.Combination==v.Code && recovered.Progress==Game.Step.Unlocked,"isolated memory corruption");
            var damaged=JsonUtility.FromJson<ListenerRecord>(g.Data.listener);
            damaged.history.response=new float[1];
            ancient.listener=JsonUtility.ToJson(damaged);
            Check(!Game.Restore(band,ancient).Listener.initialized,"reject damaged vectors");
            ancient.listener=null;
            Check(Game.Restore(band,ancient).Listener.phase==ListenerPhase.Observing,"legacy completion");
            store.Save(g);g=store.Open(band);
            Check(g.Complete && g.Press(1)==Result.Ignored && g.Errors==4 && g.Seed==seed,"single completion");
            CryChecks.Completed(g,store,band,Check);
            Check(store.NewCampaign(band).Seed!=seed && !store.Open(band).Complete && store.Open(band).Cry==null,"new campaign");
        }
    }
    public static void Main()
    {
        var json=File.ReadAllText("Assets/FM/Stations.json");
        foreach(var name in Enum.GetNames(typeof(FmBand.Kind)))
            json=json.Replace("\""+name+"\"",((int)Enum.Parse(typeof(FmBand.Kind),name)).ToString());
        band=Array.ConvertAll(JsonUtility.FromJson<Catalog>(json).stations,r=>new FmBand.Station{
            id=r.id,condition=r.condition,halfWidth=r.halfWidth,tolerance=r.tolerance,kind=r.kind,gain=r.gain});
        string dir=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
        Check(ListenerEvidence.Heard(1,5,4,false,0,800)==0 && ListenerEvidence.Heard(1,2,8,true,0,5000)<.2f,"occlusion");
        Check(ListenerEvidence.View(true,.05f,.12f,.14f)==ListenerSight.Glance && ListenerEvidence.View(true,.05f,.7f,.14f)==ListenerSight.Direct,"brief versus sustained gaze");
        Check(ListenerEvidence.View(false,0,1,.12f)==ListenerSight.Hidden && ListenerEvidence.View(true,.4f,1,.12f)==ListenerSight.Peripheral,"visibility");
        ListenerChecks.Run(Check);
        try { Climate();Campaigns(dir);CryChecks.Rates(Check);Console.WriteLine("PASS: "+tests+" checks"); }
        finally { if(Directory.Exists(dir)) Directory.Delete(dir,true); }
    }
}
