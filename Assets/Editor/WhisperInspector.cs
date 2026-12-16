using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(BathroomTransmissionVariant))]
sealed class WhisperInspector : Editor
{
    string warning;
    void OnEnable() => ValidateVariant();
    void ValidateVariant()
    {
        var v=(BathroomTransmissionVariant)target;
        warning=v.Issue;
        if(!AssetDatabase.GetAssetPath(v).Contains("/Resources/BathroomWhispers/"))
            warning+=" Salve em Assets/Resources/BathroomWhispers/.";
        foreach(string id in AssetDatabase.FindAssets("t:BathroomTransmissionVariant"))
        {
            var other=AssetDatabase.LoadAssetAtPath<BathroomTransmissionVariant>(AssetDatabase.GUIDToAssetPath(id));
            if(other && other!=v && other.identifier==v.identifier) { warning+=" ID duplicado."; break; }
        }
    }
    public override void OnInspectorGUI()
    {
        if(DrawDefaultInspector()) ValidateVariant();
        if(!string.IsNullOrEmpty(warning)) EditorGUILayout.HelpBox(warning,MessageType.Error);
    }
}

[CustomEditor(typeof(BathroomPuzzleController))]
sealed class SteamInspector : Editor
{
    float fog=.84f;
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        if(!Application.isPlaying) return;
        var p=(BathroomPuzzleController)target;
        EditorGUILayout.HelpBox(p.Diagnostics,MessageType.Info);
        EditorGUILayout.LabelField(p.Sandbox?"Simulação isolada":"Campanha atual");
        fog=EditorGUILayout.Slider("Condensação inicial",fog,0,1);
        using(new EditorGUI.DisabledScope(p.State==BathroomPuzzleController.Stage.Locked))
        {
            if(GUILayout.Button("Vapor e escrita")) p.Preview("Mist",fog);
            if(GUILayout.Button("Simular sintonia")) p.Preview("Test",fog);
            if(GUILayout.Button("Falha e reflexo")) p.Preview("Fail",fog);
            if(GUILayout.Button("Concluir após sintonia")) p.Preview("Solve",fog);
            if(GUILayout.Button("Reiniciar enigma de teste")) p.Preview("Reset",fog);
            if(GUILayout.Button("Voltar ao save")) p.Preview("Live",fog);
        }
    }
    public override bool RequiresConstantRepaint()=>Application.isPlaying;
}
