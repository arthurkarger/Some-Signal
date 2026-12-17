using System;
using UnityEngine;

// Linear superposition of the independently baked sources. No timers or game
// events are installed. Only explicit calls to SetLevel can start a transition.
[ExecuteAlways, DefaultExecutionOrder(90), DisallowMultipleComponent]
public sealed class RelayCircuit : MonoBehaviour
{
    public enum Lamp { Entry, Desk, End, Pendant, Reading, Night }
    [Serializable] public struct Source
    {
        public string name;
        public float lumens, kelvin, radius, halfHeight, radiance;
        public Vector3 position, color;
    }
    [Serializable] public struct Basis
    {
        public Vector3 dc, x, y, z;
        public Vector3 Evaluate(Vector3 dir)
        {
            return Vector3.Max(Vector3.zero,dc+x*dir.x+y*dir.y+z*dir.z);
        }
    }
    [Serializable] public struct Probe
    {
        public Vector3 position, dc, x, y, z;
        public float validity;
        public Basis[] basis;
    }
    [Serializable] public sealed class Field { public Probe[] samples; public Source[] sources; }

    public Probe[] nurserySamples;
    public TextAsset transport;
    public Texture2DArray reflections;
    [Range(0,1)] public float direct = 1;
    [Range(0,1)] public float indirect = 1;
    public Field Data { get; private set; }
    public int Revision { get; private set; }
    // The study and bath have independent, single-bake irradiance and HDR probes.
    // Their supply is separate from the six corridor sources.
    [Range(0,1)] public float roomPower = 1;
    float lastRoomPower;
    float spiritDim;
    readonly float[] supply={1,1,1,1,1,1};
    float roomSupply=1,lastSupply;
    // Modulate the baked basis instead of editing lamp goals or rebuilding illumination.
    internal void StorySupply(float mix,BehindDoorSettings cfg,bool force)
    {
        float time=Time.time;
        if(!force && mix>0 && time-lastSupply<1f/24)return;
        lastSupply=time;
        for(int i=0;i<=Count;i++)
        {
            float v=1;
            if(mix>0 && i!=(int)Lamp.Night)
            {
                float x=13.31f*i+1.7f;
                float slow=Mathf.PerlinNoise(x,time/cfg.slow);
                float fast=Mathf.PerlinNoise(x+7.9f,time/cfg.fast);
                float drift=(slow-.5f)*.53f+(fast-.5f)*.24f;
                v=Mathf.Lerp(1,Mathf.Clamp(cfg.average+drift,cfg.minimum,cfg.maximum),mix);
            }
            if(i==Count)roomSupply=v;
            else supply[i]=v;
        }
        dirty=true;
        Apply();
    }
    internal float SpiritDim => spiritDim;

    // Transient supernatural dimming: never overwrite the ordinary lamp levels.
    public void SetSpiritDim(float amount)
    {
        amount=Mathf.Clamp01(amount);
        if (spiritDim==amount) return;
        spiritDim=amount;
        dirty=true;
        Apply();
    }
    public bool FullPower { get; private set; }

    const int Count = 6;
    readonly float[] levels = {1,1,1,1,1,1};
    readonly float[] goals = {1,1,1,1,1,1};
    readonly float[] rate = new float[Count];
    readonly Vector4[] positions = new Vector4[Count];
    readonly Vector4[] spectra = new Vector4[Count];
    readonly Vector4[] gains = new Vector4[Count];
    float lastDirect, lastIndirect;
    bool dirty;

    void OnEnable() { if (transport && reflections) Bind(); }
    public void Bind()
    {
        Data = JsonUtility.FromJson<Field>(transport.text);
        if (Data == null || Data.sources.Length != Count || Data.samples.Length != 192 || !reflections)
            throw new InvalidOperationException("Incomplete lighting basis");
        for (int k=0;k<Count;k++)
        {
            var s = Data.sources[k];
            if (s.name != ((Lamp)k).ToString()) throw new InvalidOperationException("Unexpected source order");
            positions[k] = new Vector4(s.position.x,s.position.y,s.position.z,s.radius);
            spectra[k] = new Vector4(s.color.x,s.color.y,s.color.z,s.radiance);
        }
        foreach (var p in Data.samples)
            if (p.basis.Length != Count || p.validity < .9f) throw new InvalidOperationException("Invalid probe");
        Shader.SetGlobalTexture("_RelayEnvironment",reflections);
        Shader.SetGlobalVectorArray("_RelayPositions",positions);
        Shader.SetGlobalVectorArray("_RelaySpectra",spectra);
        dirty = true;
        Apply();
    }

    public float GetLevel(Lamp lamp) => levels[(int)lamp];
    public void SetLevel(Lamp lamp, float value, float seconds=0)
    {
        int k=(int)lamp;
        goals[k]=Mathf.Clamp01(value);
        if (seconds>0)
            rate[k]=Mathf.Abs(levels[k]-goals[k])/seconds;
        else
        {
            levels[k]=goals[k];
            dirty=true;
            Apply();
        }
    }

    void Update()
    {
        for (int k=0;k<Count;k++)
        {
            if (levels[k]==goals[k]) continue;
            levels[k]=Mathf.MoveTowards(levels[k],goals[k],rate[k]*Time.unscaledDeltaTime);
            dirty=true;
        }
        Apply();
    }

    public void Apply()
    {
        if (Data==null || (!dirty && lastDirect==direct && lastIndirect==indirect && lastRoomPower==roomPower)) return;
        lastRoomPower=roomPower;
        Shader.SetGlobalFloat("_RelayRoomPower",Mathf.Clamp01(roomPower*roomSupply));
        Shader.SetGlobalFloat("_RelaySpiritDim",spiritDim);
        FullPower=spiritDim==0;
        for (int k=0;k<Count;k++)
        {
            float power=levels[k]*supply[k]*(k==(int)Lamp.Night?1f:1f-spiritDim);
            gains[k]=new Vector4(power*direct,power*indirect,0,0);
            FullPower &= supply[k]==1 && levels[k]==1 && direct==1 && indirect==1;
        }
        Shader.SetGlobalVectorArray("_RelayGain",gains);
        Shader.SetGlobalFloat("_RelayFull",FullPower?1:0);
        lastDirect=direct;
        lastIndirect=indirect;
        dirty=false;
        Revision++;
    }

    // L-shaped floor plan. Reject samples whose segment crosses the inside
    // corner. Smooth distance weights keep both sets active inside the bend.
    static bool ThroughWall(Vector3 a,Vector3 b)
    {
        if (a.x > b.x) { var tmp=a; a=b; b=tmp; }
        if (b.x<=.96f || a.x>=.96f) return false;
        return Mathf.Lerp(a.z,b.z,(.96f-a.x)/(b.x-a.x)) < 7.4f;
    }

    // Directional irradiance / pi in scene units. This is also the CPU fallback
    // for future movable receivers. The current static meshes sample UV2.
    public Vector3 NurseryLight(Vector3 p)
    {
        if(nurserySamples==null)return Vector3.zero;
        float total=0;
        Vector3 light=Vector3.zero;
        foreach(var probe in nurserySamples)
        {
            float weight=1/(.16f+(p-probe.position).sqrMagnitude);
            total+=weight*weight;
            light+=probe.dc*(weight*weight);
        }
        return light/Mathf.Max(.00001f,total);
    }

    public Vector3 SampleIndirect(Vector3 p,Vector3 dir)
    {
        if (Data==null) return Vector3.zero;
        if(p.z<=-.45f)return NurseryLight(p)*(roomPower*roomSupply);
        float weights=0;
        Vector3 sum=Vector3.zero;
        foreach (var s in Data.samples)
        {
            float d2=(p-s.position).sqrMagnitude;
            if (d2>=2.56f || ThroughWall(p,s.position)) continue;
            float t=(1-d2/2.56f)/(.16f+d2);
            float w=s.validity*t*t;
            Vector3 e=Vector3.zero;
            if (FullPower) e=Vector3.Max(Vector3.zero,s.dc+s.x*dir.x+s.y*dir.y+s.z*dir.z);
            else
                for (int k=0;k<Count;k++) e+=s.basis[k].Evaluate(dir)*gains[k].y;
            sum+=e*w;
            weights+=w;
        }
        Vector3 corridor=sum/Mathf.Max(.00001f,weights);
        return p.z>=0?corridor:Vector3.Lerp(corridor,NurseryLight(p)*(roomPower*roomSupply),-p.z/.45f);
    }
}
