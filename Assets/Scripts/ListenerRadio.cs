using System;

// Deliberately no access to the FM catalog, unlocked clues or saved combination.
internal sealed class ListenerRadio
{
    readonly float[] frequented=new float[8];
    int next;
    bool engaged,hadSignal;
    float last,held,sweep;
    internal void Read(ref ListenerFrame frame,float dt,bool powered,float volume,float mhz,float strength,
        bool special,bool nearby,bool usingDial,ListenerTuning tuning)
    {
        bool audible=powered && volume>tuning.audibleVolume && nearby;
        frame.abandoned=engaged && hadSignal && (!audible || strength<.15f);
        if(!audible){engaged=hadSignal=false;held=sweep=0;return;}
        frame.radioOn=true;
        frame.frequency=mhz;
        frame.volume=volume;
        frame.strength=strength;
        frame.listening=usingDial || nearby;
        frame.unusual=special && strength>.35f;
        if(usingDial && frame.acousticOnly)
        {
            frame.room=ListenerRoom.Office;
            frame.confidence=Math.Max(frame.confidence,.57f);
        }
        frame.staticNoise=!special && strength<=0 && usingDial;
        if(!engaged)last=mhz;
        sweep=Math.Max(0,sweep-dt);
        if(Math.Abs(mhz-last)>=.09f)
        {
            frame.tuning=sweep<=0;
            if(frame.tuning)sweep=.5f;
            held=0;
            last=mhz;
        }
        if(held<tuning.tuneDwell && held+dt>=tuning.tuneDwell)
        {
            for(int i=0;i<frequented.Length;i++)
                if(Math.Abs(mhz-frequented[i])<.09f)frame.revisit=true;
            frequented[next]=mhz;
            next=(next+1)%frequented.Length;
        }
        held+=dt;
        engaged=true;
        hadSignal=strength>.55f;
    }
}
