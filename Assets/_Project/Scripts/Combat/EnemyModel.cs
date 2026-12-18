using KineticRush.Physics;
using UnityEngine;

// Rig-specific references stay with the visual prefab, never the behaviour or attack assets.
public sealed class EnemyModel : MonoBehaviour
{
    [SerializeField] private Transform _grip;
    [SerializeField] private GameObject _headArmor;
    [SerializeField] private GameObject _bodyArmor;
    [SerializeField] private GameObject _legArmor;
    [SerializeField] private EnemyPose _pose;

    public Transform Grip => _grip ? _grip : transform;
    public EnemyPose Pose => _pose;

    public void Fit(ArmorSlots armor)
    {
        if (_headArmor) _headArmor.SetActive((armor & ArmorSlots.Head) != 0);
        if (_bodyArmor) _bodyArmor.SetActive((armor & ArmorSlots.Body) != 0);
        if (_legArmor) _legArmor.SetActive((armor & ArmorSlots.Legs) != 0);
    }
}
