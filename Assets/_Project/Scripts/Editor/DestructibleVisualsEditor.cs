using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(DestructibleVisualConfig))]
public sealed class DestructibleVisualConfigEditor : Editor
{
    public override void OnInspectorGUI() => DrawSettings(serializedObject);

    internal static void DrawSettings(SerializedObject inspector)
    {
        inspector.Update();
        foreach (SerializedProperty field in inspector.FindProperty("look"))
            EditorGUILayout.PropertyField(field);
        inspector.ApplyModifiedProperties();
    }
}

[CustomEditor(typeof(DestructibleVisuals)), CanEditMultipleObjects]
public sealed class DestructibleVisualsEditor : Editor
{
    public override void OnInspectorGUI()
    {
        var config = DestructibleVisualConfig.Global;
        if (!config)
        {
            EditorGUILayout.HelpBox("Missing global DestructibleVisualConfig in Resources.", MessageType.Error);
            return;
        }

        if (GUILayout.Button("Edit global fracture settings")) Selection.activeObject = config;
        EditorGUILayout.HelpBox("Check a setting to override it here. Unchecked settings follow the global config.", MessageType.None);

        serializedObject.Update();
        using var global = new SerializedObject(config);
        var switches = serializedObject.FindProperty("overrides");
        var defaults = global.FindProperty("look");
        foreach (SerializedProperty local in serializedObject.FindProperty("look"))
        {
            var toggle = switches.FindPropertyRelative(local.name);
            var inherited = defaults.FindPropertyRelative(local.name);
            var rect = EditorGUILayout.GetControlRect(true, EditorGUI.GetPropertyHeight(local));
            // Align checkboxes with the field below any Header attribute.
            var check = new Rect(rect.x, rect.yMax - EditorGUIUtility.singleLineHeight, 17, EditorGUIUtility.singleLineHeight);
            rect.xMin += 19;
            bool previous = toggle.boolValue;
            bool mixed = toggle.hasMultipleDifferentValues;
            EditorGUI.PropertyField(check, toggle, GUIContent.none);
            if (!mixed && !previous && toggle.boolValue)
                local.boxedValue = inherited.boxedValue;

            bool enabled = toggle.boolValue && !toggle.hasMultipleDifferentValues;
            using (new EditorGUI.DisabledScope(!enabled))
                EditorGUI.PropertyField(rect, enabled ? local : inherited);
        }

        if (GUILayout.Button("Use global settings for all fields"))
            foreach (SerializedProperty field in switches) field.boolValue = false;
        serializedObject.ApplyModifiedProperties();
    }
}
