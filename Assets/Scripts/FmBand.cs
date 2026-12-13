using System;
using UnityEngine;

// Frequency assignment is independent of listening, interaction and playback.
// A future save can supply its own station array using the same stable IDs.
[CreateAssetMenu(menuName = "Some Signal/FM band")]
public sealed class FmBand : ScriptableObject
{
    public const float Low = 87.5f, High = 108f;

    [Serializable]
    public struct Station
    {
        public string id;
        [Range(Low, High)] public float mhz;
        [Min(.05f)] public float halfWidth;
        [Range(0,1)] public float gain;
        public AudioClip program;

        public float Reception(float dial)
        {
            float x = Mathf.Abs(dial - mhz) / Mathf.Max(.05f, halfWidth);
            return 1f - Mathf.SmoothStep(0,1,Mathf.InverseLerp(.06f,1f,x));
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
