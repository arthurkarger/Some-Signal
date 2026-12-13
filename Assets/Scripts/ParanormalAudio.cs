using UnityEngine;

// Two restrained, independent spatial one-shots. No scene regeneration is needed.
internal sealed class ParanormalAudio
{
    readonly HousePuzzle house;
    readonly AudioSource breath, steps;
    readonly AudioLowPassFilter stepsFilter;
    readonly AudioClip[] breaths, footsteps;
    float listeningTime;

    public ParanormalAudio(HousePuzzle house)
    {
        this.house=house;
        breaths=LoadPair("ParanormalBreath");
        footsteps=LoadPair("ParanormalSteps");
        breath=Source("Bathroom presence",.16f,.8f,5f);
        steps=Source("Hallway presence",.32f,1.3f,8f);
        stepsFilter=steps.gameObject.AddComponent<AudioLowPassFilter>();
        stepsFilter.lowpassResonanceQ=1;
        // Corridor just outside the office; never attached to the player or the radio.
        steps.transform.position=new Vector3(5.75f,.16f,8.36f);
    }

    static AudioClip[] LoadPair(string name) => new[]{
        Resources.Load<AudioClip>("Audio/"+name+"1"),
        Resources.Load<AudioClip>("Audio/"+name+"2")
    };

    AudioSource Source(string name,float volume,float near,float far)
    {
        var obj=new GameObject(name);
        obj.transform.SetParent(house.circuit.transform,false);
        var source=obj.AddComponent<AudioSource>();
        source.playOnAwake=false;
        source.loop=false;
        source.spatialBlend=1;
        source.dopplerLevel=0;
        source.rolloffMode=AudioRolloffMode.Linear;
        source.minDistance=near;
        source.maxDistance=far;
        source.volume=volume;
        return source;
    }

    static AudioClip Pick(AudioClip[] pair)
    {
        if (!pair[0]) return pair[1];
        if (!pair[1]) return pair[0];
        return pair[Random.Range(0,2)];
    }

    internal static bool InsideBathroom(Vector3 p) =>
        p.x>1.32f && p.x<4.03f && p.z>3.48f && p.z<5.92f;

    public void Tick(RadioCampaign game)
    {
        if (game==null || !Application.isFocused || AudioListener.pause || Time.deltaTime<=0)
        {
            listeningTime=0;
            return;
        }

        var player=house.bath.player.transform;
        var p=player.position;
        stepsFilter.cutoffFrequency=Mathf.Lerp(1700f,8000f,house.office.Aperture);
        if (!game.BreathHeard && game.Progress==RadioCampaign.Step.Unlocked && InsideBathroom(p))
        {
            var clip=Pick(breaths);
            if (clip && game.MarkBreathHeard())
            {
                var direction=player.forward;
                direction.y=0;
                var behind=p-direction.normalized*.8f;
                breath.transform.position=new Vector3(Mathf.Clamp(behind.x,1.42f,3.9f),
                    p.y+1.48f,Mathf.Clamp(behind.z,3.55f,5.85f));
                breath.PlayOneShot(clip);
                house.sound.Checkpoint();
            }
        }

        if (game.StepsHeard) return;
        bool listening=house.sound.NarrativePlaying &&
            p.x>6.65f && (p-house.sound.transform.position).sqrMagnitude<16f;
        if (!listening) { listeningTime=0; return; }
        listeningTime+=Time.deltaTime;
        if (listeningTime<1.8f) return;
        var footClip=Pick(footsteps);
        if (footClip && game.MarkStepsHeard())
        {
            steps.PlayOneShot(footClip);
            house.sound.Checkpoint();
        }
    }

    public void Reset()
    {
        listeningTime=0;
        if (breath) breath.Stop();
        if (steps) steps.Stop();
    }

    public void Dispose()
    {
        if (breath) Object.Destroy(breath.gameObject);
        if (steps) Object.Destroy(steps.gameObject);
    }
}
