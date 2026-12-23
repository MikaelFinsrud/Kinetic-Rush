using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(BlackHole)), CanEditMultipleObjects]
public sealed class BlackHoleEditor : Editor
{
    public override void OnInspectorGUI()
    {
        if (!DrawDefaultInspector() || Application.isPlaying) return;
        foreach (BlackHole hole in targets)
            hole.PreviewRadii();
    }
}
