using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(ArmorMount))]
public sealed class ArmorMountEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var mount = (ArmorMount)target;
        EditorGUILayout.HelpBox("Use the local Transform handles to fit this piece. Edit the rig prefab to share the fit across enemies.", MessageType.Info);
        if (!mount.Armor || !mount.Armor.Mesh || !GUILayout.Button("Apply mesh and material")) return;
        if (!mount.TryGetComponent(out MeshFilter filter)) filter = Undo.AddComponent<MeshFilter>(mount.gameObject);
        if (!mount.TryGetComponent(out MeshRenderer surface)) surface = Undo.AddComponent<MeshRenderer>(mount.gameObject);
        Undo.RecordObjects(new Object[] { filter, surface }, "Fit armor");
        filter.sharedMesh = mount.Armor.Mesh;
        surface.sharedMaterial = mount.Armor.Material;
        PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
        PrefabUtility.RecordPrefabInstancePropertyModifications(surface);
    }
}
