using UnityEngine;

[RequireComponent(typeof(PlayerDeathController), typeof(Rigidbody), typeof(CapsuleCollider))]
public sealed class PlayerCombat : MonoBehaviour, IResettable
{
    [SerializeField, Min(0)] private float _fireSpeed = 23;
    [SerializeField, Min(0)] private float _fireGrace = .45f;
    [SerializeField, Min(0)] private float _metalKillSpeed = 14;
    [SerializeField] private GameObject _flames;
    private Rigidbody _body;
    private CapsuleCollider _capsule;
    private PlayerDeathController _death;
    private CoinShooter _shooter;
    private PlayerEnergy _energy;
    private float _burnUntil;
    private readonly Collider[] _contacts = new Collider[48];

    public Vector3 Center => _body.worldCenterOfMass;
    public Vector3 Velocity => _body.linearVelocity;
    public bool Burning => Time.time < _burnUntil;
    public bool Dead => _death.IsDead;

    private void Awake()
    {
        _body = GetComponent<Rigidbody>();
        _capsule = GetComponent<CapsuleCollider>();
        _death = GetComponent<PlayerDeathController>();
        TryGetComponent(out _shooter);
        TryGetComponent(out _energy);
    }

    private void FixedUpdate()
    {
        if (Dead) return;
        if (Velocity.sqrMagnitude >= _fireSpeed * _fireSpeed)
            _burnUntil = Time.time + _fireGrace + Time.fixedDeltaTime;
        if (_flames && _flames.activeSelf != Burning) _flames.SetActive(Burning);

        // PushPullNoGround intentionally ignores the player in the collision matrix.
        Vector3 center = transform.TransformPoint(_capsule.center);
        Vector3 offset = transform.up * Mathf.Max(0, _capsule.height * .5f - _capsule.radius);
        int count = Physics.OverlapCapsuleNonAlloc(center - offset, center + offset, _capsule.radius,
            _contacts, 1 << 8 | 1 << 7, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++) CheckMetal(_contacts[i]);
    }

    private void OnCollisionEnter(Collision hit) => CheckMetal(hit.collider);
    private void OnCollisionStay(Collision hit) => CheckMetal(hit.collider);

    private void CheckMetal(Collider other)
    {
        if (!other.attachedRigidbody) return;
        var target = other.GetComponentInParent<PushPullTarget>();
        if (!target || !target.enabled || target.Motor || (target.Item && target.Item.Held)) return;
        HitByMetal(target, target.SpeedSquared);
    }

    internal void HitByMetal(PushPullTarget source, float speedSquared)
    {
        if (speedSquared >= _metalKillSpeed * _metalKillSpeed) Strike(source);
    }

    public void Strike(Component source) =>
        _death.Kill(new KillInfo(DeathCause.Combat, Center, Vector3.zero, source));

    public void RefreshCoin()
    {
        if (_shooter) _shooter.RefreshOnKill();
    }

    public void Absorb(float energy)
    {
        if (!Dead && _energy) _energy.Add(energy);
    }

    public void CaptureInitialState() { }
    public void RestoreInitialState()
    {
        _burnUntil = 0;
        if (_flames) _flames.SetActive(false);
    }
}
