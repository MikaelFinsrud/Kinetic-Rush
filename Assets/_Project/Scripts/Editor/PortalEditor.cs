using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(Portal))]
public sealed class PortalEditor : Editor
{
    [DrawGizmo(GizmoType.Selected | GizmoType.Active)]
    private static void DrawHitbox(Portal portal, GizmoType _)
    {
        using (new Handles.DrawingScope(Color.green, portal.transform.localToWorldMatrix))
            Handles.DrawWireDisc(Vector3.zero, Vector3.forward, portal.HitboxRadius, 2f);
    }

    public override void OnInspectorGUI()
    {
        var portal = (Portal)target;
        serializedObject.Update();
        EditorGUI.BeginChangeCheck();
        EditorGUILayout.PropertyField(serializedObject.FindProperty("color"));
        bool colorChanged = EditorGUI.EndChangeCheck();
        EditorGUILayout.PropertyField(serializedObject.FindProperty("hitboxRadius"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("objectLayers"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("liveView"));
        if (serializedObject.ApplyModifiedProperties() && colorChanged)
        {
            Undo.RegisterFullObjectHierarchyUndo(portal.gameObject, "Set portal color");
            portal.RefreshColor();
            foreach (Transform child in portal.transform)
                PrefabUtility.RecordPrefabInstancePropertyModifications(child.gameObject);
        }

        var old = portal.Partner;
        var next = (Portal)EditorGUILayout.ObjectField("Partner", old, typeof(Portal), true);
        if (next != old)
        {
            if (next && (next == portal || next.gameObject.scene != portal.gameObject.scene ||
                         (next.Partner && next.Partner != portal)))
            {
                EditorUtility.DisplayDialog("Portal pairing", "Choose a free portal in this scene.", "OK");
                return;
            }
            if (old && old.Partner == portal) Link(old, null);
            Link(portal, next);
            if (next) Link(next, portal);
        }
        if (!portal.Partner || portal.Partner.Partner != portal)
            EditorGUILayout.HelpBox("Assign a partner to enable travel in both directions.", MessageType.Info);
    }

    private static void Link(Portal end, Portal other)
    {
        var data = new SerializedObject(end);
        data.FindProperty("partner").objectReferenceValue = other;
        data.ApplyModifiedProperties();
    }
}
