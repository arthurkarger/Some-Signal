#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine;

// Lives independently of the disabled gate. No execution in player release builds.
#if !UNITY_EDITOR
public sealed class ListenerDebugPanel : MonoBehaviour
{
    internal ListenerActivationGate gate;
    bool open;
    void Update()
    {
        if(Input.GetKeyDown(KeyCode.F9) || (Input.touchCount==5 && Input.GetTouch(4).phase==TouchPhase.Began))
            open=!open;
    }
    void OnGUI()
    {
        if(!open || !gate)return;
        Rect safe=Screen.safeArea;
        float scale=Mathf.Clamp(safe.height/520,1,3);
        var original=GUI.matrix;
        GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
        GUILayout.BeginArea(new Rect(safe.x/scale,(Screen.height-safe.yMax)/scale,
            Mathf.Min(510,safe.width/scale),safe.height/scale),GUI.skin.box);
        if(GUILayout.Button("Close Listener • F9"))open=false;
        gate.DrawListenerPanel();
        GUILayout.EndArea();
        GUI.matrix=original;
    }
}

#endif
// The sandbox owns its own record, PRNG, buffers and clocks. It cannot emit live effects.
public sealed partial class ListenerActivationGate
{
    double lastMs,peakMs;
    Vector2 scroll;
    ListenerBrain lab;
    string note="";
    void Inspect(ListenerBrain b)
    {
        var p=b.profile;
        var m=b.Mood;
        GUILayout.Label($"{b.Goal} • {b.stage} • {ListenerBrain.Tactic(b.active)} / {b.active}   t {b.data.clock:F1}s   pressure {b.data.pressure:F2}   quiet {b.data.quiet:F1}s");
        GUILayout.Label($"Attention {m.attention:F2}  Curiosity {m.curiosity:F2}  Patience {m.patience:F2}  Anxiety {m.anxiety:F2}\n"+
            $"Hostility {m.hostility:F2}  Irritation {m.irritation:F2}  Possessiveness {m.possessive:F2}");
        GUILayout.Label($"Certainty {p.certainty:F2}  Curious {p.curious:F2}  Cautious {p.cautious:F2}  Persistent {p.persistent:F2}\n"+
            $"Impatient {p.impatient:F2}  Explorer {p.exploratory:F2}  Avoidant {p.avoidant:F2}\n"+
            $"Observant {p.observant:F2}  Repetitive {p.repetitive:F2}  Reckless {p.reckless:F2}");
        for(int i=0;i<b.scores.Length;i++)
            GUILayout.Label($"{(ListenerAct)i}   score {b.scores[i]:F3}   cooldown {Mathf.Max(0,b.Plan.availableAt[i]-b.data.clock):F1}s   evidence {b.Memory.evidence[i]:F2}");
        int count=0;
        foreach(var item in b.Memory.memories)if(item.id>0)count++;
        GUILayout.Label($"Episodes {count}/24 • recorded {b.Memory.serial} • recent");
        for(int i=1;i<=b.recent.Length;i++)
        {
            var e=b.recent[(b.next-i+b.recent.Length)%b.recent.Length];
            if(e.id>0)GUILayout.Label($"{e.at:F1} {e.room} {e.category} {e.action} {e.outcome} ({e.confidence:F2})");
        }
    }
    void Simulate(ListenerFrame f,int samples,bool locked=false)
    {
        for(int i=0;i<samples;i++)
        {
            lab.data.clock+=.25f;
            lab.Profile(f,.25f);lab.Feel(f,.25f);lab.Recall(.25f);
            if(lab.Entered || f.cue!=0 || i==samples-1)lab.Remember(f,lab.Mood.irritation);
        }
        lab.Think(f,locked);
        int allowed=0;
        foreach(var rule in tuning.actions)
            if(ListenerNarrative.Permit(locked,f.listening,f.listening,rule.action))allowed|=1<<(int)rule.action;
        note="Dry run • "+lab.Choose(f,allowed,3);
    }
    public void DrawListenerPanel()
    {
        if(tuning==null)return;
        scroll=GUILayout.BeginScrollView(scroll);
        GUILayout.Label($"LIVE • read only • {Phase} • last/peak observation {lastMs:F3}/{peakMs:F3} ms");
        if(brain!=null)
        {
            GUILayout.Label($"{frame.room} • {frame.sight} • {frame.distance:F1}m • confidence {frame.confidence:F2} • protected {Critical}\n"+
                $"FM {frame.frequency:F1} • strength {frame.strength:F2} • static {brain.StaticRun:F1}s • effect {world.Playing}");
            Inspect(brain);
        }
        GUILayout.Label("SANDBOX • isolated / no campaign writes");
        if(GUILayout.Button("Simulate awakening / reset sandbox"))
        {
            var record=new ListenerRecord{campaign="sandbox",phase=ListenerPhase.Quiet};
            record.Advance(tuning.initialSilence,tuning);
            record.Advance(tuning.afterAnomaly,tuning);
            lab=new ListenerBrain(record,tuning);
            note="Quiet → Anomaly → "+record.phase;
        }
        if(lab!=null)
        {
            GUILayout.Label("Irritation / curiosity");
            lab.Mood.irritation=GUILayout.HorizontalSlider(lab.Mood.irritation,0,1);
            lab.Mood.curiosity=GUILayout.HorizontalSlider(lab.Mood.curiosity,0,1);
            var f=new ListenerFrame{confidence=1,room=ListenerRoom.Hall};
            if(GUILayout.Button("Repeated camera checks"))Simulate(new ListenerFrame{confidence=1,room=f.room,turn=80},96);
            if(GUILayout.Button("Study mirror"))Simulate(new ListenerFrame{confidence=1,room=ListenerRoom.Bath,target=1,focus=4},100);
            if(GUILayout.Button("Radio static • 60s"))Simulate(new ListenerFrame{room=ListenerRoom.Office,confidence=1,listening=true,staticNoise=true},240);
            if(GUILayout.Button("Repeated puzzle mistakes"))Simulate(new ListenerFrame{room=f.room,confidence=1,cue=ListenerCue.PuzzleMiss},4);
            if(GUILayout.Button("Protect story"))Simulate(f,1,true);
            if(GUILayout.Button("Reset working memory"))lab=new ListenerBrain(lab.data,tuning);
            if(GUILayout.Button("Round trip isolated memory"))
            {
                string json=JsonUtility.ToJson(lab.data);
                var copy=JsonUtility.FromJson<ListenerRecord>(json);
                if(copy!=null && copy.SoundData("sandbox")){lab=new ListenerBrain(copy,tuning);note="Reloaded "+json.Length+" characters";}
                else note="Rejected";
            }
            if(GUILayout.Button("Check safe silhouette anchor • geometry only"))
            {
                int i=new ListenerSpace(house,tuning).Find(-1,tuning.sightRange,true,false);
                note=i<0?"No valid anchor":"Anchor "+i+" "+ListenerSpace.Foot(i);
            }
            GUILayout.Label(note);
            Inspect(lab);
        }
        GUILayout.EndScrollView();
    }
}
#endif
