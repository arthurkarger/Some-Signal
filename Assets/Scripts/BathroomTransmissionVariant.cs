using System;
using UnityEngine;

[CreateAssetMenu(menuName="Some Signal/Bathroom transmission")]
public sealed class BathroomTransmissionVariant : ScriptableObject
{
    public string identifier;
    public bool available=true;
    public AudioClip voice,humming;
    // A complete solo take can run without a separate humming track.
    public bool allowSoloVoice;
    public int[] tiles=new int[4];
    [Range(.01f,1)] public float gain=.84f;
    [Min(0)] public float leadIn=1.8f;
    [Min(.25f)] public float repeatPause=3;
    [Range(2200,8500)] public float bandwidth=5600;
    [Range(0,.16f)] public float distortion=.035f;
    public int Code
    {
        get
        {
            if(tiles==null || tiles.Length!=4) return 0;
            int code=0;
            foreach(int n in tiles) { if(n<1 || n>4) return 0; code=code*10+n; }
            return code;
        }
    }
    public string Issue
    {
        get
        {
            if(string.IsNullOrWhiteSpace(identifier) || identifier.StartsWith("__")) return "Informe um ID permanente.";
            if(!RadioCampaign.Permutation(Code)) return "Use quatro valores de 1 a 4, sem repetição.";
            if(!voice || voice.samples==0) return "Falta a gravação dos números.";
            if(humming ? humming.samples==0 : !allowSoloVoice) return "Falta o cantarolar.";
            return null;
        }
    }

    internal static BathroomTransmissionVariant Resolve(RadioCampaign game)
    {
        var items=Resources.LoadAll<BathroomTransmissionVariant>("BathroomWhispers");
        Array.Sort(items,(a,b)=>string.CompareOrdinal(a.identifier,b.identifier));
        int count=0;
        for(int i=0;i<items.Length;i++)
        {
            var v=items[i];
            if(!v.available || v.Issue!=null || (i>0 && items[i-1].identifier==v.identifier) ||
                (i+1<items.Length && items[i+1].identifier==v.identifier)) continue;
            if(game.Combination!=0)
            {
                if(game.Variant==v.identifier && game.BindWhisper(v.identifier,v.Code)) return v;
            }
            else items[count++]=v;
        }
        if(count==0) return null;
        var selected=items[game.PickWhisper(count)];
        return game.BindWhisper(selected.identifier,selected.Code)?selected:null;
    }
}
