using System;
using UnityEngine;

[DefaultExecutionOrder(100)]
public class PushPullTarget : MonoBehaviour, IResettable
{
    public enum TargetKind
    {
        GenericAlwaysAnchored,
        GenericLoose,
        Coin,
        Suspended
    }

    [Header("Push/Pull Settings")]
    [SerializeField] private TargetKind kind = TargetKind.GenericAlwaysAnchored;
    [SerializeField] private float impulseCooldown = 0.25f;
    // "Interaction mass" used for how much this influences vs is influenced by the player.
    // If zero/negative, we fall back to Rigidbody.mass.
    [SerializeField] private float interactionMass = 50f;
    // When anchored, we treat this as effectively infinite mass (world-attached).
    [SerializeField] private float pullForceMultiplier = 1f;
    public float PullForceMultiplier { get { return pullForceMultiplier; } }

    [Header("Push/Pull Aim Point")]
    [Tooltip("Use a local point instead of the Aim Hitbox center. The hitbox still controls selection.")]
    [SerializeField] private bool _overrideAimPoint;
    [Tooltip("Position relative to this target's pivot, in its local axes. Select the target to preview it.")]
    [SerializeField] private Vector3 _localAimPoint;

    private float _nextPushImpulseTime;
    private float _nextPullImpulseTime;
    private Collider _targetCollider;
    private BoxCollider _aimHitbox;
    private MeshRenderer _targetRenderer;
    private Coin _coin;
    private float _speedSquared;
    internal CombatItem Item { get; private set; }
    internal EnemyMotor Motor { get; private set; }
    internal EnemyCombat Enemy { get; private set; }
    internal float SpeedSquared => Body ? Mathf.Max(_speedSquared, Body.linearVelocity.sqrMagnitude) : 0;

    private void FixedUpdate()
    {
        if (!Body || Body.isKinematic || Body.IsSleeping())
        {
            _speedSquared = 0;
            return;
        }
        Vector3 velocity = Body.linearVelocity + Body.GetAccumulatedForce() * (Time.fixedDeltaTime / Body.mass);
        _speedSquared = velocity.sqrMagnitude;
        // Layers excluded from player physics still need swept lethal contact on the return trip.
        if (!_targetCollider || (gameObject.layer != 8 && gameObject.layer != 9) || _speedSquared < .001f) return;
        Vector3 extent = _targetCollider.bounds.extents;
        float radius = Mathf.Min(extent.x, Mathf.Min(extent.y, extent.z));
        if (Physics.SphereCast(ColliderCenter, radius, velocity, out var hit,
                velocity.magnitude * Time.fixedDeltaTime, 1 << 6 | 1 << 3 | 1 << 11, QueryTriggerInteraction.Ignore)
            && hit.collider.TryGetComponent(out PlayerCombat player))
            player.HitByMetal(this, _speedSquared);
    }

    public TargetKind Kind => kind;
    // A suspended body's joint owns its motion, including when it meets a wall.
    internal bool CanAnchorToSurface => kind == TargetKind.GenericLoose || kind == TargetKind.Coin;
    public bool IsAnchored { get; private set; }
    internal bool IsPushReactionSuppressed { get; private set; }
    internal bool IsCoinTouchingSolidSurface => _coin != null && _coin.IsTouchingSolidSurface;

    internal void SuppressPushReaction() => IsPushReactionSuppressed = true;
    internal void BeginPush() => IsPushReactionSuppressed = false;

    public Rigidbody Body { get; private set; }
    public Vector3 ColliderCenter => _targetCollider != null ? _targetCollider.bounds.center : transform.position;
    public Vector3 WorldCenterOfMass => Body != null ? Body.worldCenterOfMass : ColliderCenter;

    // TransformPoint follows the physics pose in FixedUpdate and the interpolated pose during rendering.
    public Vector3 AimPoint
    {
        get
        {
            if (Enemy) return WorldCenterOfMass;
            if (_overrideAimPoint)
                return transform.TransformPoint(_localAimPoint);

            return _aimHitbox != null ? _aimHitbox.transform.TransformPoint(_aimHitbox.center) : ColliderCenter;
        }
    }

    internal Vector3 RenderedAimPoint => _overrideAimPoint || _aimHitbox != null ? AimPoint : RenderedCenterOfMass;

    internal Vector3 GetSparkPosition(Vector3 eye)
    {
        Vector3 center = RenderedAimPoint;
        Vector3 direction = center - eye;
        // The acquisition trigger extends well beyond the metal. Intersect in
        // local space so rotated plates use their thin face and rendered pose.
        if (_targetRenderer != null && _targetCollider != null && _targetCollider.isTrigger)
        {
            Transform visual = _targetRenderer.transform;
            Bounds bounds = _targetRenderer.localBounds;
            Vector3 origin = visual.InverseTransformPoint(eye);
            Ray ray = new Ray(origin, bounds.center - origin);
            if (bounds.IntersectRay(ray, out float distance))
            {
                Vector3 surface = visual.TransformPoint(ray.GetPoint(distance));
                return surface + (eye - surface).normalized * 0.04f;
            }
        }

        if (_targetCollider == null || !_targetCollider.Raycast(new Ray(eye, direction), out RaycastHit hit, direction.magnitude))
            return center;

        // Match the interpolated rigidbody pose and lift the flare clear of the face.
        Vector3 point = hit.point - direction.normalized * 0.04f;
        if (Body == null)
            return point;

        return Body.transform.position + Body.transform.rotation * (Quaternion.Inverse(Body.rotation) * (point - Body.position));
    }

    internal Vector3 RenderedCenterOfMass
    {
        get
        {
            if (Body == null)
                return ColliderCenter;

            Body.transform.GetPositionAndRotation(out Vector3 position, out Quaternion rotation);
            return position + rotation * Body.centerOfMass;
        }
    }

    public event Action OnHighlighted;
    public event Action OnUnHighlighted;
    public event Action OnPushed;
    public event Action OnPulled;


    public float InteractionMass
    {
        get
        {
            if (IsAnchored)
                return float.PositiveInfinity;

            if (Enemy) return (interactionMass > 0 ? interactionMass : Body.mass) + Enemy.ArmorMass;
            if (interactionMass > 0f)
                return interactionMass;

            if (Body != null)
                return Body.mass;

            return 50f;
        }
    }

    public bool CanReceivePushImpulse => Time.time >= _nextPushImpulseTime;
    public bool CanReceivePullImpulse => Time.time >= _nextPullImpulseTime;

    public void RegisterImpulse(bool isPush)
    {
        if (isPush)
        {
            _nextPushImpulseTime = Time.time + impulseCooldown;

            OnPushed?.Invoke();
        }
        else
        {
            _nextPullImpulseTime = Time.time + impulseCooldown;

            OnPulled?.Invoke();
        }
    }

    public void Target()
    {
        OnHighlighted?.Invoke();
    }

    public void Untarget()
    {
        OnUnHighlighted?.Invoke();
        SetAnchored(false);
    }

    private void Awake()
    {
        Body = GetComponentInParent<Rigidbody>();
        TryGetComponent(out CombatItem item);
        Item = item;
        TryGetComponent(out EnemyMotor motor);
        Motor = motor;
        TryGetComponent(out EnemyCombat enemy);
        Enemy = enemy;
        _targetCollider = GetComponentInChildren<Collider>();
        CacheAimHitbox();
        TryGetComponent(out _targetRenderer);
        if (kind == TargetKind.Coin)
            TryGetComponent(out _coin);
        IsAnchored = kind == TargetKind.GenericAlwaysAnchored;
        // Pooled ammunition can be deactivated before Start and still receive a level reset.
        if (Item) CaptureInitialState();
    }

    private void Start()
    {
        CaptureInitialState();
    }

    /// <summary>
    /// Call this from your coin logic when it hits / sticks to a surface.
    /// </summary>
    public void SetAnchored(bool value)
    {
        if (!CanAnchorToSurface || (Item && Item.Held)) return;

        IsAnchored = value;

        if (value && Body != null)
        {
            Body.linearVelocity = Vector3.zero;
            Body.angularVelocity = Vector3.zero;
            Body.constraints = RigidbodyConstraints.FreezePosition;

        }
        else if (!value && Body != null)
        {
            Body.constraints = RigidbodyConstraints.None;
        }
    }

    private void CacheAimHitbox()
    {
        Transform aim = transform.Find("Aim Hitbox");
        if (aim != null)
            aim.TryGetComponent(out _aimHitbox);
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        if (!Application.isPlaying)
            CacheAimHitbox();
        Gizmos.color = IsAnchored ? Color.red : Color.cyan;
        Gizmos.DrawWireSphere(AimPoint, 0.25f);
    }
#endif

    private State _initial;

    [System.Serializable]
    private struct State
    {
        public float interactionMass;
        public float _nextPushImpulseTime;
        public float _nextPullImpulseTime;
        public TargetKind Kind;
        public bool IsAnchored;
    }

    public void CaptureInitialState()
    {
        _initial = new State
        {
            interactionMass = interactionMass,
            _nextPushImpulseTime = 0f,
            _nextPullImpulseTime = 0f,
            Kind = kind,
            IsAnchored = IsAnchored,
        };
    }

    public void RestoreInitialState()
    {
        IsPushReactionSuppressed = false;
        interactionMass = _initial.interactionMass;
        _nextPushImpulseTime = _initial._nextPushImpulseTime;
        _nextPullImpulseTime = _initial._nextPullImpulseTime;
        kind = _initial.Kind;
        IsAnchored = _initial.IsAnchored;
    }
}
