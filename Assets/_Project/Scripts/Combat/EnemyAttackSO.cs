using UnityEngine;

public enum EnemyAim { Tracking, Predictive, Scatter }
public enum AttackMode { Melee, Projectile, ThrowWeapon }

[CreateAssetMenu(menuName = "Combat/Enemy Attack")]
public sealed class EnemyAttackSO : ScriptableObject
{
    [SerializeField] private AttackMode _mode;
    [SerializeField] private bool _requiresWeapon;
    [SerializeField, Min(0)] private float _minimumRange;
    [SerializeField, Min(0)] private float _range = 2;
    [SerializeField, Min(0)] private float _windup = 0.45f;
    [SerializeField, Min(0.05f)] private float _cooldown = 1.5f;
    [SerializeField, Range(0,180)] private float _meleeHalfAngle = 65;
    [Header("Ranged")]
    [SerializeField] private CombatItem _projectile;
    [SerializeField, Min(0.1f)] private float _speed = 16;
    [SerializeField] private EnemyAim _aim;
    [SerializeField, Min(0)] private float _degreesPerSecond = 90;
    [SerializeField, Range(0,90)] private float _missDegrees = 6;
    [Header("Presentation")]
    [SerializeField] private AudioClip _sound;
    [SerializeField] private string _animationTrigger;
    private int _trigger;

    public AttackMode Mode => _mode;
    public CombatItem Projectile => _projectile;
    public float Speed => _speed;
    public float Windup => _windup;
    public float Cooldown => _cooldown;
    public AudioClip Sound => _sound;
    public int Trigger => _trigger;

    private void OnEnable() => OnValidate();
    private void OnValidate() => _trigger = string.IsNullOrEmpty(_animationTrigger) ? 0 : Animator.StringToHash(_animationTrigger);

    public bool Available(float distanceSquared, bool armed) =>
        (armed || (!_requiresWeapon && _mode != AttackMode.ThrowWeapon)) &&
        (_mode != AttackMode.Projectile || _projectile) &&
        distanceSquared >= _minimumRange * _minimumRange && distanceSquared <= _range * _range;

    public bool InArc(Vector3 forward, Vector3 delta) =>
        Vector3.Dot(forward, delta.normalized) >= Mathf.Cos(_meleeHalfAngle * Mathf.Deg2Rad);

    public Vector3 Aim(Vector3 previous, Vector3 offset, Vector3 velocity, bool release)
    {
        if (_aim == EnemyAim.Predictive)
            return KineticRush.Physics.CombatMath.Intercept(offset, velocity, _speed).normalized;
        if (_aim == EnemyAim.Tracking)
            return Vector3.RotateTowards(previous, offset.normalized, _degreesPerSecond * Mathf.Deg2Rad * Time.fixedDeltaTime, 0f);
        if (!release) return offset.normalized;

        Vector2 miss = Random.insideUnitCircle * _missDegrees;
        return Quaternion.LookRotation(offset) * Quaternion.Euler(miss.x, miss.y, 0) * Vector3.forward;
    }
}
