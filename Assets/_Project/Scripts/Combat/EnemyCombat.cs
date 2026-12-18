using UnityEngine;
using KineticRush.Physics;

[RequireComponent(typeof(EnemyMotor), typeof(PushPullTarget), typeof(AudioSource))]
[DefaultExecutionOrder(-50)]
public sealed class EnemyCombat : MonoBehaviour, IDeathReceiver, IResettable
{
    [Tooltip("Optional replacement for the nested EnemyModel. The pivot should be at the feet.")]
    [SerializeField] private EnemyModel _modelOverride;
    [Header("Protection")]
    [SerializeField] private ArmorSlots _armor;
    private EnemySection[] _sections;
    [Header("Loadout")]
    [SerializeField] private CombatItem _weapon;
    [SerializeField] private Transform _muzzle;
    [Tooltip("First eligible entry wins. Put close attacks first.")]
    [SerializeField] private EnemyAttackSO[] _attacks = System.Array.Empty<EnemyAttackSO>();
    [SerializeField, Min(1)] private int _shotsPerAttack = 6;
    [SerializeField, Min(0)] private float _initialDelay = 2;
    [SerializeField] private PlayerCombat _player;
    [SerializeField] private KillReward _reward;
    [SerializeField, Min(0)] private float _energy = 20;

    private EnemyMotor _motor;
    private EnemyPose _pose;
    private Transform _grip;
    private CapsuleCollider _shape;
    private PushPullTarget _metal;
    private ArmorMount[] _mounts = System.Array.Empty<ArmorMount>();
    private PushPullTargetVisuals _highlight;
    internal float ArmorMass { get; private set; }
    private CombatItem _held;
    private CombatItem[][] _ammo;
    private AudioSource _sound;
    private EnemyAttackSO _pending;
    private float _ready;
    private Vector3 _aim;
    private int _attackIndex;
    private KillReward _soul;

    public bool IsDead { get; private set; }
    public bool Armed => _held && _held.Held;
    public PushPullTarget ArmorTarget => _metal;

    private void OnDrawGizmosSelected()
    {
        var previous = Gizmos.matrix;
        foreach (var section in GetComponentsInChildren<EnemySection>())
        {
            var box = section.Damage;
            if (!box) continue;
            Gizmos.color = (_armor & section.Region) != 0 ? Color.yellow : Color.red;
            Gizmos.matrix = box.transform.localToWorldMatrix;
            Gizmos.DrawWireCube(box.center, box.size);
        }
        Gizmos.matrix = previous;
    }

    private void Awake()
    {
        _motor = GetComponent<EnemyMotor>();
        _shape = GetComponent<CapsuleCollider>();
        _metal = GetComponent<PushPullTarget>();
        _sound = GetComponent<AudioSource>();
        TryGetComponent(out _highlight);
        var model = GetComponentInChildren<EnemyModel>();
        if (_modelOverride)
        {
            if (model) model.gameObject.SetActive(false);
            model = Instantiate(_modelOverride, transform);
            model.transform.localPosition = _shape.center - Vector3.up * (_shape.height * .5f);
        }
        if (model)
        {
            model.Fit(_armor);
            _mounts = model.GetComponentsInChildren<ArmorMount>(true);
            _pose = model.Pose;
            _grip = model.Grip;
        }
        ArmorSlots magnetic = ArmorSlots.None;
        foreach (var mount in _mounts)
        {
            mount.Fit(_armor);
            if (!mount.Surface || !mount.Surface.enabled || !mount.gameObject.activeInHierarchy) continue;
            ArmorMass += mount.Armor.InteractionMass;
            if (mount.Armor.Metal) magnetic |= mount.Armor.Section;
        }
        _sections = GetComponentsInChildren<EnemySection>();
        foreach (var section in _sections) section.Bind(this, _armor, magnetic);
        _metal.enabled = magnetic != ArmorSlots.None;
        gameObject.layer = _metal.enabled ? 7 : 0;
        if (_weapon) _held = Instantiate(_weapon);
        if (_reward) _soul = Instantiate(_reward);
        _ammo = new CombatItem[_attacks.Length][];
        for (int i = 0; i < _attacks.Length; i++)
        {
            if (!_attacks[i] || !_attacks[i].Projectile) continue;
            _ammo[i] = new CombatItem[_shotsPerAttack];
            for (int j = 0; j < _shotsPerAttack; j++)
            {
                var item = Instantiate(_attacks[i].Projectile);
                item.gameObject.SetActive(false);
                _ammo[i][j] = item;
            }
        }
        ResetAttacks();
    }

    private void Start() => ResolvePlayer();

    private void ResolvePlayer()
    {
        if (!_player && PlayerPushPull.Instance) _player = PlayerPushPull.Instance.Combat;
    }

    private void ResetAttacks()
    {
        _ready = Time.time + _initialDelay;
        _pending = null;
        _aim = transform.forward;
        if (_held) _held.Equip(_grip ? _grip : transform, _shape);
    }

    private void FixedUpdate()
    {
        if (!_player) ResolvePlayer();
        bool active = _player && !_player.Dead;
        Vector3 goal = active ? _player.Center : transform.position;
        Vector3 origin = _muzzle ? _muzzle.position : transform.position;
        Vector3 delta = goal - origin;
        int choice = -1;
        if (active && !Physics.Linecast(origin, goal, _motor.Obstacles, QueryTriggerInteraction.Ignore))
        {
            for (int i = 0; i < _attacks.Length; i++)
                if (_attacks[i] && _attacks[i].Available(delta.sqrMagnitude, Armed)) { choice = i; break; }
        }
        if (!_motor.Step(goal, choice >= 0))
        {
            Die();
            return;
        }
        if (_pose) _pose.SetDown(_motor.Down);
        if (_motor.Down || choice < 0 || (_pending && _attackIndex != choice))
        {
            _pending = null;
            return;
        }

        EnemyAttackSO attack = _attacks[choice];
        if (!_pending && Time.time >= _ready)
        {
            _attackIndex = choice;
            _pending = attack;
            _ready = Time.time + attack.Windup;
            if (_pose) _pose.Attack(attack);
        }
        bool release = _pending && Time.time >= _ready;
        _aim = attack.Aim(_aim, delta, _player.Velocity, release);
        if (!release) return;

        _pending = null;
        _ready = Time.time + attack.Cooldown;
        if (attack.Mode == AttackMode.Melee)
        {
            if (attack.InArc(transform.forward, delta)) _player.Strike(this);
        }
        else
        {
            CombatItem item = attack.Mode == AttackMode.ThrowWeapon ? _held : GetShot(choice);
            if (!item) return;
            item.Fire(_shape, origin, _aim * attack.Speed);
        }
        if (attack.Sound) _sound.PlayOneShot(attack.Sound);
    }

    private CombatItem GetShot(int index)
    {
        foreach (var item in _ammo[index])
            if (item.Available) return item;
        return null;
    }

    internal void SelectArmor(EnemySection section)
    {
        if (_highlight) _highlight.SelectArmor(section, _mounts);
    }

    internal EnemySection AimArmor(Collider hit)
    {
        foreach (var section in _sections)
            if (section.Aim == hit && section.Magnetic) return section;
        return null;
    }

    internal void IgnoreShot(Collider shot, bool ignore)
    {
        foreach (var section in _sections)
            Physics.IgnoreCollision(shot, section.Damage, ignore);
    }

    // CCD may report only one collider when adjacent boxes share the impact plane.
    internal EnemySection BlockingArmor(Collider shot, Vector3 point)
    {
        foreach (var section in _sections)
        {
            var box = section.Damage;
            if (!section.Protected || !box.enabled) continue;
            if ((box.ClosestPoint(point) - point).sqrMagnitude <= .000001f ||
                Physics.ComputePenetration(shot, shot.transform.position, shot.transform.rotation,
                    box, box.transform.position, box.transform.rotation, out _, out _))
                return section;
        }
        return null;
    }

    public bool Protected(Vector3 point)
    {
        foreach (var section in _sections)
            if (section.Damage.ClosestPoint(point) == point) return section.Protected;
        return false;
    }

    private void OnCollisionEnter(Collision hit)
    {
        if (!hit.collider.TryGetComponent(out PlayerCombat player)) return;
        if (player.Burning) Die();
        else player.Strike(this);
    }

    public void Kill(in KillInfo info) => Die();

    public void Die()
    {
        if (IsDead) return;
        IsDead = true;
        ResolvePlayer();
        if (_player) _player.RefreshCoin();
        if (_soul) _soul.Play(transform.position, _player, _energy);
        else if (_player) _player.Absorb(_energy);
        if (Armed) _held.Recycle();
        gameObject.SetActive(false);
    }

    public void CaptureInitialState() { }

    public void RestoreInitialState()
    {
        if (!_motor) return;
        IsDead = false;
        gameObject.SetActive(true);
        _motor.ResetMotion();
        if (_pose) _pose.SetDown(false);
        if (_soul) _soul.Cancel();
        foreach (var pool in _ammo)
            if (pool != null)
                foreach (var item in pool) item.Recycle();
        ResetAttacks();
    }

    private void OnDestroy()
    {
        if (_held) Destroy(_held.gameObject);
        if (_soul) Destroy(_soul.gameObject);
        if (_ammo == null) return;
        foreach (var pool in _ammo)
            if (pool != null)
                foreach (var item in pool) if (item) Destroy(item.gameObject);
    }
}
