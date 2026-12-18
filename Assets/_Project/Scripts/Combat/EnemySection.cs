using KineticRush.Physics;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class EnemySection : MonoBehaviour
{
    [SerializeField] private ArmorSlots _region;
    [SerializeField] private BoxCollider _aim;
    [SerializeField] private BoxCollider _damage;

    public ArmorSlots Region => _region;
    public BoxCollider Aim => _aim;
    public BoxCollider Damage => _damage;
    public EnemyCombat Owner { get; private set; }
    public bool Protected { get; private set; }
    public bool Magnetic { get; private set; }

    internal void Bind(EnemyCombat owner, ArmorSlots protectedSlots, ArmorSlots metal)
    {
        Owner = owner;
        Protected = (protectedSlots & _region) != 0;
        Magnetic = (metal & _region) != 0;
    }
}
