using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(FireballCannon))]
public sealed class FireballCannonEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var gun = (FireballCannon)target;
        var barrel = gun.transform.Find("Barrel");
        if (!barrel) return;

        EditorGUILayout.Space();
        float elevation = Mathf.DeltaAngle(barrel.localEulerAngles.x, 0f);
        EditorGUI.BeginChangeCheck();
        elevation = EditorGUILayout.Slider("Barrel Elevation (°)", elevation, -10f, 45f);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(barrel, "Aim cannon barrel");
            barrel.localRotation = Quaternion.Euler(-elevation, 0, 0);
            if (PrefabUtility.IsPartOfPrefabInstance(barrel))
                PrefabUtility.RecordPrefabInstancePropertyModifications(barrel);
            SceneView.RepaintAll();
        }
    }
}
