using UnityEditor;
using UnityEngine;

public sealed class ListenerDebugWindow : EditorWindow
{
    ListenerActivationGate gate;
    [MenuItem("Some Signal/Listener • Diagnostics")]
    static void Open()=>GetWindow<ListenerDebugWindow>("Listener");
    void OnInspectorUpdate()=>Repaint();
    void OnGUI()
    {
        if(!Application.isPlaying){GUILayout.Label("Start Play Mode in the house.");return;}
        if(!gate)gate=Object.FindFirstObjectByType<ListenerActivationGate>();
        if(gate)gate.DrawListenerPanel();
        else GUILayout.Label("Waiting for the house.");
    }
}
