using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(MEClothes))]
public class MEClothesEditor : Editor
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        var loader = serializedObject.FindProperty("isScriptLoader");
        EditorGUILayout.PropertyField(loader);
        if (loader.boolValue)
        {
            serializedObject.ApplyModifiedProperties();
            return;
        }

        var clothes = (MEClothes)target;
        var menu = clothes.GetComponent<MEClothesMenu>();
        bool standard = menu && menu.enabled;
        EditorGUI.BeginChangeCheck();
        bool requested = GUILayout.Toolbar(standard ? 0 : 1, new[] { "Standard", "Legacy" }) == 0;
        if (EditorGUI.EndChangeCheck() && standard != requested)
        {
            if (!menu) menu = Undo.AddComponent<MEClothesMenu>(clothes.gameObject);
            Undo.RecordObject(menu, "Change outfit menu");
            menu.enabled = requested;
            PrefabUtility.RecordPrefabInstancePropertyModifications(menu);
            standard = requested;
        }

        EditorGUILayout.HelpBox(standard
            ? "Use a slash in a name to create a folder, for example Accessories/Glasses. Long lists get additional pages. Entries sharing a Tag are mutually exclusive."
            : "The first eight entries appear in a single menu. Entries sharing a Tag are mutually exclusive.", MessageType.Info);
        var entries = serializedObject.FindProperty("entries");
        EditorGUILayout.PropertyField(entries, true);
        if (!standard && entries.arraySize > 8)
            EditorGUILayout.HelpBox("The remaining entries are preserved. Select Standard to access them in the menu.", MessageType.Warning);
        serializedObject.ApplyModifiedProperties();
    }
}

[CustomEditor(typeof(MEClothesMenu))]
public class MEClothesMenuEditor : Editor
{
    public override void OnInspectorGUI()
    {
        if (!((MEClothesMenu)target).enabled)
        {
            EditorGUILayout.HelpBox("Select Standard in ME Clothes to use these rules.", MessageType.Info);
            return;
        }

        EditorGUILayout.HelpBox("Choose a target object from an outfit entry. Separate tags with commas. Turning this entry on hides entries whose Tags match its Exclusive Tags. Shape weights follow the target state.", MessageType.Info);
        DrawDefaultInspector();
    }
}
