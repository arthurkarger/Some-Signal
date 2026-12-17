#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine;

// Preview only owns a detached record. No synthetic Press, FM event or completion message.
public sealed partial class BehindDoorDirector
{
    CrySequence preview;
    bool testTuned;
    float testVoltage=-1;
    Vector2 scroll;
    void Simulate(CryStage stage,float seconds=0)
    {
        if(campaign==null || Opening || house.transform.position.z<.3f)return;
        Release();
        testVoltage=-1;
        testTuned=stage==CryStage.Exposure;
        preview=new CrySequence(new CrySave{stage=stage,elapsed=seconds,
            channel=new RadioCampaign.Assignment{id=RadioCampaign.CryId,hundredKHz=campaign.BallerinaHundredKHz}},settings.timing);
        Enter(preview);
    }
    void ReturnToStory()
    {
        Release();preview=null;
        if(live!=null)Enter(live);
    }
    public void DrawPreview()
    {
        if(campaign==null || !settings)return;
        scroll=GUILayout.BeginScrollView(scroll);
        GUILayout.Label("Save • "+Stage+"   /   "+(campaign.Cry==null?"locked":JsonUtility.ToJson(campaign.Cry)));
        GUILayout.Label("Priority • "+Reserved+"   /   "+(preview!=null?"SANDBOX":"LIVE"));
        GUILayout.Label("Pending • "+(!settings.wallLine?"Wall line   ":"")+(!settings.doorLine?"Door line   ":"")+
            (!settings.sob?"Sob   ":"")+(!settings.grout?"Grout   ":"")+(!settings.infant?"Infant   ":"")+(!settings.carrier?"Carrier":""));
        if(GUILayout.Button("Preview fourth tile / wall"))Simulate(CryStage.BathroomCompleted);
        if(GUILayout.Button("Reveal FM"))Simulate(CryStage.AwaitingTuning);
        GUILayout.BeginHorizontal();
        for(int i=0;i<4;i++)
            if(GUILayout.Button("RF "+(i+1)))Simulate(CryStage.Exposure,settings.timing.tuneSeconds*i*.25f);
        GUILayout.EndHorizontal();
        if(GUILayout.Button("Trail / spatial cry"))Simulate(CryStage.Corridor);
        if(GUILayout.Button("First handle response"))Simulate(CryStage.Reply);
        if(preview!=null)
        {
            GUILayout.Label($"{preview.Stage}  {preview.data.MHz:F1} MHz   {preview.Exposure:F2}s");
            testTuned=GUILayout.Toggle(testTuned,"Continuous lock");
            if(preview.data.Physical)
            {
                GUILayout.Label("Pool");
                preview.data.pool=GUILayout.HorizontalSlider(preview.data.pool,0,1);
            }
            GUILayout.Label("Voltage modulation (left edge = automatic)");
            testVoltage=GUILayout.HorizontalSlider(testVoltage,-.01f,1);
            if(GUILayout.Button("End preview"))ReturnToStory();
        }
        GUILayout.EndScrollView();
    }
#if !UNITY_EDITOR
    bool show;
    void Update(){if(Input.GetKeyDown(KeyCode.F10))show=!show;}
    public void ToggleDebug()=>show=!show;
    void OnGUI()
    {
        if(!show)return;
        var previous=GUI.matrix;
        var safe=Screen.safeArea;
        float scale=Mathf.Clamp(safe.height/490,1,3);
        GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
        GUILayout.BeginArea(new Rect(safe.x/scale,(Screen.height-safe.yMax)/scale,Mathf.Min(500,safe.width/scale),safe.height/scale),GUI.skin.box);
        if(GUILayout.Button("Close • F10")){show=false;if(preview!=null)ReturnToStory();}
        DrawPreview();
        GUILayout.EndArea();
        GUI.matrix=previous;
    }
#endif
}
#endif
