using UnityEngine;

// A single Resources asset also covers components added at runtime or in a new scene.
public sealed class DestructibleVisualConfig : ScriptableObject
{
    private static DestructibleVisualConfig instance;
    public static DestructibleVisualConfig Global
    {
        get
        {
            if (!instance) instance = Resources.Load<DestructibleVisualConfig>("DestructibleVisualConfig");
            return instance;
        }
    }

    public DestructibleVisuals.Settings look = new DestructibleVisuals.Settings();

    internal static int Revision { get; private set; }
    private void OnEnable() => Revision++;
    private void OnValidate() => NotifyChanged();
    public void NotifyChanged() => Revision++;
}
