using UnityEngine;

[CreateAssetMenu(menuName="Some Signal/The Cry Behind the Door")]
public sealed class BehindDoorSettings : ScriptableObject
{
    public CryTiming timing=new CryTiming();
    [Header("Diegetic audio")]
    public AudioClip sob,grout,infant,carrier;
    [Tooltip("Optional English whisper behind the tiles. Leave empty to reserve time.")]
    public AudioClip wallLine;
    [Tooltip("Optional one-time response at the entry.")]
    public AudioClip doorLine;
    [Range(0,1)] public float sobGain=.43f, scratchGain=.27f, wallGain=.58f, replyGain=.54f;
    [Range(0,1)] public float infantGain=.36f, speakerGain=.64f, staticGain=.39f, carrierGain=.28f;
    [Min(1)] public float doorRange=19, wallRange=9;
    [Header("Mains voltage")]
    [Range(.35f,.85f)] public float minimum=.35f, average=.625f, maximum=.85f;
    [Range(.4f,3)] public float fast=.67f, slow=2.72f;
    [Header("Entry floor")]
    [Range(.4f,1.4f)] public float amount=1;
    [Range(.8f,1.56f)] public float poolWidth=1.48f;
    [Range(.85f,1.95f)] public float poolDepth=1.72f;
    [Range(.12f,.45f)] public float roughness=.205f;
    [Range(0,.22f)] public float normalScale=.098f;
    [Range(.4f,2)] public float flowSpeed=1;
    public bool Valid => timing!=null && timing.tuneSeconds>=1 && timing.poolSeconds>=1 &&
        timing.restoreSeconds>=1 && timing.writingSeconds>=.1f && timing.eraseSeconds>=.1f &&
        timing.missingWall>0 && timing.missingDoor>0 && timing.wallDelay>=0 && timing.scratchDelay>=0 &&
        timing.speechDelay>=0 && timing.replyDelay>=0 && timing.fade>.01f &&
        minimum>=.35f && minimum<=average && average<=maximum && maximum<=.85f &&
        fast>=.4f && fast<=slow && slow<=3 && doorRange>0 && wallRange>0 &&
        poolWidth>=.8f && poolWidth<=1.56f && poolDepth>=.85f && poolDepth<=1.95f;
#if UNITY_EDITOR
    void OnValidate()
    {
        if(!Valid)Debug.LogError("Invalid timing, voltage bounds or pool dimensions",this);
    }
#endif
}
