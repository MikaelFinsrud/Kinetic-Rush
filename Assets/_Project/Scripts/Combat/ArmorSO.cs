using KineticRush.Physics;
using UnityEngine;

[CreateAssetMenu(menuName = "Combat/Armor")]
public sealed class ArmorSO : ScriptableObject
{
    [SerializeField] private ArmorSlots _section = ArmorSlots.Body;
    [SerializeField] private Mesh _mesh;
    [SerializeField] private Material _material;
    [SerializeField] private bool _metal = true;
    [SerializeField, Min(0)] private float _interactionMass;

    public ArmorSlots Section => _section;
    public Mesh Mesh => _mesh;
    public Material Material => _material;
    public bool Metal => _metal;
    public float InteractionMass => _interactionMass;
}
