using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
internal static class PortalScenePreview
{
    private static StageHandle stage;
    private static Portal[] portals;

    static PortalScenePreview()
    {
        EditorApplication.hierarchyChanged += () => portals = null;
        EditorApplication.playModeStateChanged += _ => portals = null;
        SceneView.beforeSceneGui += Preview;
    }

    private static void Preview(SceneView sceneView)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || Event.current.type != EventType.Repaint)
            return;

        var current = StageUtility.GetCurrentStageHandle();
        if (portals == null || stage != current)
        {
            stage = current;
            portals = stage.FindComponentsOfType<Portal>();
        }

        foreach (var portal in portals)
        {
            if (!portal || !portal.isActiveAndEnabled) continue;
            var effect = portal.GetComponentInChildren<ParticleSystem>();
            // Restore a populated frame after Unity clears a deselected particle preview.
            // Leave active playback alone and avoid forcing continuous Scene view repaints.
            if (effect && !effect.isPlaying && effect.particleCount == 0)
                effect.Simulate(1f, withChildren: true, restart: true);
        }
    }
}
