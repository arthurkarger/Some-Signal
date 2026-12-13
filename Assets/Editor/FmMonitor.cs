using System;
using UnityEditor;
using UnityEngine;

// Editor-only. Simulated seeds never enter the active campaign's save folder.
public sealed class FmMonitor : EditorWindow
{
    RadioCampaign preview;
    ReceiverSound receiver;
    string seed="";
    float dial=AnalogRadio.StartMHz;
    Vector2 scroll;
    bool simulate;
    bool unlocked;

    [MenuItem("Some Signal/Monitor FM")]
    static void Open() => GetWindow<FmMonitor>("Monitor FM");

    void OnInspectorUpdate() => Repaint();

    void OnGUI()
    {
        if (!receiver) receiver=UnityEngine.Object.FindFirstObjectByType<ReceiverSound>();
        if (!receiver || !receiver.band)
        {
            EditorGUILayout.HelpBox("Gere e abra a cena Corridor.",MessageType.Info);
            return;
        }
        var catalog=receiver.band.stations;
        var live=Application.isPlaying ? receiver.Campaign : null;
        if (live!=null) simulate=EditorGUILayout.Toggle("Simular outra campanha",simulate);
        bool sandbox=simulate || live==null;
        if (sandbox)
        {
            if (preview==null) { seed=Guid.NewGuid().ToString("N"); preview=RadioCampaign.Create(catalog,Guid.Parse(seed)); }
            EditorGUILayout.HelpBox("Simulação isolada. O save e o rádio do jogo permanecem intactos.",MessageType.Info);
            seed=EditorGUILayout.TextField("Seed de teste",seed);
            EditorGUILayout.BeginHorizontal();
            if(GUILayout.Button("Sortear")) seed=Guid.NewGuid().ToString("N");
            using(new EditorGUI.DisabledScope(!Guid.TryParse(seed,out var parsed) || parsed==Guid.Empty))
            {
                if(GUILayout.Button("Gerar mapa")) preview=RadioCampaign.Create(catalog,parsed);
            }
            EditorGUILayout.EndHorizontal();
            unlocked=EditorGUILayout.Toggle("Liberar condições",unlocked);
            preview.ConditionMet=Allow;
            dial=EditorGUILayout.Slider("Sintonia (MHz)",dial,FmBand.Low,FmBand.High);
            preview.Sample(dial,true,0);
        }
        else EditorGUILayout.LabelField("Rádio em execução",receiver.radio.Powered?"Ligado":"Desligado");

        var campaign=sandbox ? preview : live;
        EditorGUILayout.LabelField("Seed em uso");
        EditorGUILayout.SelectableLabel(campaign.Seed,GUILayout.Height(18));
        float current=sandbox?dial:receiver.radio.Frequency;
        var area=EditorGUILayout.GetControlRect(false,22);
        EditorGUI.ProgressBar(area,campaign.Strength,$"{current:F2} MHz   ·   {campaign.Strength:P0}");
        scroll=EditorGUILayout.BeginScrollView(scroll);
        for(int i=0;i<campaign.Count;i++)
        {
            var station=campaign.Station(i);
            float center=campaign.Center(i);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField($"{station.id}   ·   {station.kind}   ·   {center:F1} MHz",EditorStyles.boldLabel);
            EditorGUILayout.LabelField($"{center-station.halfWidth:F2} – {center+station.halfWidth:F2} MHz     ±{station.tolerance:F2} MHz");
            string status=!campaign.Available(i)?"Bloqueada":campaign.Locked==i?"Sintonizada":"Disponível";
            EditorGUILayout.LabelField($"{status}    ·    Exposição {campaign.Exposure(i):F2} s");
            if (GUILayout.Button("Sintonizar"))
            {
                if (sandbox) dial=center;
                else receiver.radio.Preview(true,center,receiver.radio.Volume);
            }
            EditorGUILayout.EndVertical();
        }
        EditorGUILayout.EndScrollView();
        if (GUILayout.Button("Verificar 10.000 seeds e salvamento")) CampaignReview.Run(catalog);
    }

    bool Allow(string key)=>unlocked;
}
