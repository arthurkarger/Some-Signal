using System;
using UnityEngine;

static class StudyReview
{
    static void Run(StudyDoor door)
    {
        for(int i=0;i<90;i++) door.Advance(1f/60);
        Physics.SyncTransforms();
    }

    static void Use(StudyDoor door,Vector3 from)
    {
        var aim=door.transform.TransformPoint(door.slab.center);
        if(!door.Interact(new Ray(from,aim-from))) throw new InvalidOperationException("Study ray from "+from);
        Run(door);
    }

    static readonly Vector3 Outside = new Vector3(5.61f,1.54f,8.36f);
    static readonly Vector3 Inside = new Vector3(7.89f,1.54f,8.29f);

    public static void Close(StudyDoor door)
    {
        Use(door,Inside);
        if (door.portal.open || door.Aperture!=0) throw new InvalidOperationException("Latch");
    }

    public static void Check(StudyDoor door)
    {
        if (door.Interact(new Ray(Outside-Vector3.right*2,Vector3.right)))
            throw new InvalidOperationException("Reach");
        Use(door,Outside);
        if (door.Aperture<1 || !door.portal.open) throw new InvalidOperationException("Study failed to open");
        var original=door.player;
        var rig=new GameObject("Door sweep test");
        try
        {
            rig.transform.position=new Vector3(5.7f,.04f,8.36f);
            var body=rig.AddComponent<CharacterController>();
            body.center=original.center;
            body.height=original.height;
            body.radius=original.radius;
            body.skinWidth=original.skinWidth;
            door.player=body;
            Physics.SyncTransforms();
            void Walk(float sign,int steps)
            {
                for(int i=0;i<steps;i++) body.Move(new Vector3(sign*.02f,-.024f,0));
            }
            Walk(1,70);
            if(rig.transform.position.x<7.03f) throw new InvalidOperationException("Threshold blocked");
            Use(door,Outside);
            if(door.Aperture<=0 || door.Aperture>=1) throw new InvalidOperationException("Swing missed player");
            Walk(-1,70);
            Run(door);
            if(door.portal.open) throw new InvalidOperationException("Swing did not resume");
            Walk(1,70);
            if(rig.transform.position.x>6.35f) throw new InvalidOperationException("Closed door penetration");
            Debug.Log("Study tests OK: range, walk through, obstructed close, retreat and solid latch");
        }
        finally
        {
            door.player=original;
            UnityEngine.Object.DestroyImmediate(rig);
            Physics.SyncTransforms();
        }
        Use(door,Outside);
    }
}
