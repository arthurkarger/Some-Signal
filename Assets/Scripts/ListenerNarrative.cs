using System;

// Reference-counted permits. A cutscene releasing its own lock cannot clear a puzzle's lock.
internal sealed class ListenerNarrative
{
    sealed class Lease : IDisposable
    {
        ListenerNarrative owner;
        public Lease(ListenerNarrative owner){this.owner=owner;owner.locks++;}
        public void Dispose(){if(owner!=null){owner.locks--;owner=null;}}
    }
    int locks;
    float grace;
    internal bool Locked=>locks>0 || grace>0;
    internal IDisposable Reserve()=>new Lease(this);
    internal void Protect(float seconds){grace=Math.Max(grace,seconds);}
    internal void Tick(float dt){grace=Math.Max(0,grace-dt);}
    internal static bool Permit(bool story,bool inspecting,bool listening,ListenerAct act)
    {
        if(story)return false;
        if(act==ListenerAct.Receiver)return inspecting && listening;
        return !inspecting;
    }
}
