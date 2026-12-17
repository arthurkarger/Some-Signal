using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(BehindDoorDirector))]
sealed class BehindDoorInspector : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        if(Application.isPlaying)((BehindDoorDirector)target).DrawPreview();
    }
    public override bool RequiresConstantRepaint()=>Application.isPlaying;
}

[CustomEditor(typeof(BehindDoorSettings))]
sealed class BehindDoorSettingsInspector : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var cfg=(BehindDoorSettings)target;
        if(!cfg.Valid)EditorGUILayout.HelpBox("Check elapsed times and min / mean / max voltage.",MessageType.Error);
        if(!cfg.sob || !cfg.grout || !cfg.infant || !cfg.carrier)
            EditorGUILayout.HelpBox("Missing a nonverbal sound. Progression remains available.",MessageType.Info);
        if(!cfg.wallLine || !cfg.doorLine)
            EditorGUILayout.HelpBox("Optional dialogue slots use the configured pauses until a clip is assigned.",MessageType.Info);
    }
}
