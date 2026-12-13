using System;
using UnityEngine;

// Authoring data only. Campaign frequencies and exposure never modify this asset.
[CreateAssetMenu(menuName = "Some Signal/FM band")]
public sealed class FmBand : ScriptableObject
{
    public const float Low = 87.5f, High = 108f;

    public enum Kind { Common, Narrative, Secret, Cursed }

    [Serializable]
    public struct Station
    {
        public string id;
        public Kind kind;
        public string condition;
        [Min(0)] public float tolerance;
        [Min(.05f)] public float halfWidth;
        [Range(0,1)] public float gain;
        public AudioClip program;

        public float Reception(float dial,float center)
        {
            float distance=Mathf.Abs(dial-center);
            return 1f-Mathf.SmoothStep(0,1,Mathf.InverseLerp(tolerance,halfWidth,distance));
        }
    }

    public Station[] stations;

    public static float Position(float mhz) => Mathf.InverseLerp(Low,High,mhz);

    public static void Noise(float lockStrength, out float staticGain, out float flutterGain)
    {
        float loss = 1 - lockStrength;
        staticGain = .39f * Mathf.Sqrt(loss);
        flutterGain = 1.08f * loss * lockStrength;
    }
}
