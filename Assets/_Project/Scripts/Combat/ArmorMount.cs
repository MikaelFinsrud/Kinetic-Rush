using KineticRush.Physics;
using UnityEngine;

// The transform stores this rig's fit. Existing skinned pieces can keep their mesh.
[DisallowMultipleComponent]
public sealed class ArmorMount : MonoBehaviour
{
    [SerializeField] private ArmorSO _armor;
    public Renderer Surface { get; private set; }
    public ArmorSO Armor => _armor;

    public void Fit(ArmorSlots enabledSlots)
    {
        TryGetComponent(out Renderer surface);
        Surface = surface;
        if (!Surface) return;
        Surface.enabled = _armor && (_armor.Section & enabledSlots) != 0;
        if (!Surface.enabled) return;
        if (_armor.Mesh && TryGetComponent(out MeshFilter filter)) filter.sharedMesh = _armor.Mesh;
        if (_armor.Material) Surface.sharedMaterial = _armor.Material;
    }
}
