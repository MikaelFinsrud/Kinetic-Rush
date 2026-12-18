using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Serialization;

[RequireComponent(typeof(Rigidbody))]
public class PlayerPushPull : MonoBehaviour, IResettable
{
    public static PlayerPushPull Instance { get; private set; }

    [Header("References")]
    [SerializeField] private Rigidbody playerRb;
    [SerializeField] private PlayerEnergy energy;
    [SerializeField] private LayerMask interactableMask;
    [SerializeField] private LayerMask environmentMask;   // ground, walls, etc.

    [Header("General")]
    [SerializeField] private float maxRange = 30f;
    [SerializeField] private float anchorCheckDistance = 0.1f;

    [Header("Aim Line")]
    [Min(0f)][SerializeField] private float _aimLineWidth = 0.025f;

    [Header("Impulse (on button down)")]
    [SerializeField] private float baseImpulseStrength = 25f;
    [Min(0f)][SerializeField] private float _bigImpulseCost = 20f;

    [Header("Continuous Force (while holding)")]
    [SerializeField] private float continuousAccelStrength = 20f;
    [Min(0f)][SerializeField] private float _continuousCostPerSecond = 12f;

    [Header("Push/Pull Tuning")]
    [Range(0f, 1f)]
    [Tooltip("Fraction of the allowed turn applied to horizontal momentum when a push or pull starts.")]
    [FormerlySerializedAs("_directionChangeControl")]
    [SerializeField] private float _horizontalDirectionChangeControl = 0.65f;

    [Range(0f, 1f)]
    [Tooltip("Fraction of the pitch change applied when a push or pull starts, preserving total speed before the force is added.")]
    [SerializeField] private float _verticalDirectionChangeControl = 0.85f;

    [Range(0f, 360f)]
    [Tooltip("Total redirect arc centered on travel. 180 allows 90 degrees to either side. Starting a pull outside the arc clears player velocity.")]
    [SerializeField] private float _momentumRedirectArc = 180f;

    [SerializeField] private float pushPullSoftCapSpeed = 20f;      // speed along the force dir where we start heavily diminishing
    [SerializeField] private float minPushPullMultiplier = 0.15f;   // never scale below this


    private Camera _playerCamera;
    private KineticPlayerMotor _motor;
    private CoinShooter _coinShooter;
    private PushPullAimLine _aimLine;

    // Input buffer flags (Update -> FixedUpdate).
    private bool _pushHeld;
    private bool _pullHeld;
    private bool _pushPressedThisFrame;
    private bool _pullPressedThisFrame;
    private bool _isPushing;
    private bool _isPulling;

    private enum LockInput { None, Push, Pull, Coin }

    // Cached hit target each physics step.
    private PushPullTarget _currentTarget;
    internal PushPullTarget CurrentTarget => _currentTarget;
    internal PlayerCombat Combat { get; private set; }
    private LockInput _lockInput;

    // Metal targets can return both a physical hit and an aim trigger hit.
    private const int k_MaxHits = 64;
    private readonly RaycastHit[] _hits = new RaycastHit[k_MaxHits];
    private Vector3 _acquiredAimDirection;


    public event Action<bool> OnPush;
    public event Action<bool> OnPull;
    public event Action OnStopPush;
    public event Action OnStopPull;
    public event Action OnPlayerForceApplied;


    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogError("PlayerPushPull already exists!.");
            Destroy(this.gameObject);
            return;
        }

        Instance = this;
        TryGetComponent(out PlayerCombat combat);
        Combat = combat;
        TryGetComponent(out _motor);
        TryGetComponent(out _coinShooter);

        if (_playerCamera == null)
        {
            _playerCamera = Camera.main;
        }

        if (energy == null) energy = GetComponentInParent<PlayerEnergy>();
        if (energy == null) Debug.LogError("Missing PlayerEnergy reference.", this);

        _aimLine = PushPullAimLine.Create(transform, _aimLineWidth);
    }

    private void Reset()
    {
        playerRb = GetComponentInParent<Rigidbody>();
        if (_playerCamera == null)
        {
            _playerCamera = Camera.main;
        }
    }

    private void Start()
    {
        CaptureInitialState();
    }

    private void Update()
    {
        // A coin shot clears held input until the next mouse press.
        bool pushDown = Input.GetMouseButtonDown(1);
        bool pullDown = Input.GetMouseButtonDown(0);
        _pushHeld = (_pushHeld || pushDown) && Input.GetMouseButton(1);
        _pullHeld = (_pullHeld || pullDown) && Input.GetMouseButton(0);
        _pushPressedThisFrame |= pushDown;
        _pullPressedThisFrame |= pullDown;
    }

    private void FixedUpdate()
    {
        if (_coinShooter != null && _coinShooter.ConsumeShotRequest() && energy.TrySpendInstant(_bigImpulseCost))
        {
            _pushHeld = _pullHeld = false;
            Coin coin = _coinShooter.SpawnCoin();
            ChangeTarget(coin.PushTarget);
            _acquiredAimDirection = _playerCamera != null ? _playerCamera.transform.forward : coin.transform.forward;
            PushImpulse(CalculateTargetDir(_currentTarget));
            _lockInput = LockInput.Coin;
        }
        else if (_lockInput == LockInput.Coin && _coinShooter != null && _coinShooter.ShotHeld
            && !_pushPressedThisFrame && !_pullPressedThisFrame && IsTargetInRange(_currentTarget))
        {
            // Keep E bound to this coin only, even when the crosshair moves.
            ApplyContinuousForce(CalculateTargetDir(_currentTarget), isPull: false);
        }
        else
        {
            UpdateTarget();
            HandleStopPushPulling();
            HandlePushPull();
        }

        // Clear one-frame input flags.
        _pushPressedThisFrame = false;
        _pullPressedThisFrame = false;
    }

    private void OnEnable()
    {
        if (_aimLine != null)
            RenderPipelineManager.beginCameraRendering += RenderAimLine;
    }

    private void RenderAimLine(ScriptableRenderContext context, Camera camera)
    {
        if (camera != _playerCamera)
            return;

        if (!IsTargetInRange(_currentTarget))
        {
            _aimLine.Hide();
            return;
        }

        // Cinemachine has applied the camera pose for this frame by the time rendering begins.
        Color color = _isPushing ? Color.red : _isPulling ? Color.blue : Color.white;
        _aimLine.Show(camera, _currentTarget.RenderedAimPoint, color);
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= RenderAimLine;
        _lockInput = LockInput.None;
        _aimLine?.Hide();
    }

    private void OnDestroy()
    {
        _aimLine?.Dispose();
    }

    private void HandleStopPushPulling()
    {
        if (_isPulling && !_pullHeld && !_pullPressedThisFrame)
        {
            StopPulling();
        }

        if (_isPushing && !_pushHeld && !_pushPressedThisFrame)
        {
            StopPushing();
        }
    }

    private void StopPulling()
    {
        _isPulling = false;
        OnStopPull?.Invoke();

        if (_currentTarget != null)
        {
            _currentTarget.SetAnchored(false);
        }
    }

    private void StopPushing()
    {
        _isPushing = false;
        OnStopPush?.Invoke();

        if (_currentTarget != null)
        {
            _currentTarget.SetAnchored(false);
        }
    }

    public bool TryGetBestTarget(out PushPullTarget best)
    {
        best = null;
        if (_playerCamera == null)
            return false;

        Ray ray = new Ray(_playerCamera.transform.position, _playerCamera.transform.forward);

        int count = Physics.RaycastNonAlloc(
            ray, _hits, maxRange, interactableMask, QueryTriggerInteraction.Collide);

        if (count <= 0) return false;

        float bestScore = float.PositiveInfinity;
        bool hasDirectHit = false;
        EnemySection armor = null;

        for (int i = 0; i < count; i++)
        {
            Collider col = _hits[i].collider;
            if (!col) continue;

            PushPullTarget t = col.GetComponentInParent<PushPullTarget>();
            if (!IsTargetInRange(t)) continue;
            EnemySection part = t.Enemy ? t.Enemy.AimArmor(col) : null;
            if (t.Enemy && !part) continue;

            // A nearby aim trigger must never steal a direct hit on another target.
            bool direct = part ? part.Damage.Raycast(ray, out _, maxRange) : !col.isTrigger || col.transform == t.transform;
            if (hasDirectHit && !direct) continue;

            Vector3 toCenter = (part ? part.Aim.bounds.center : t.AimPoint) - ray.origin;
            float distanceAlongRay = Vector3.Dot(toCenter, ray.direction);
            if (distanceAlongRay < 0f) continue;

            float lateralDist = Vector3.Cross(ray.direction, toCenter).magnitude;
            if (Physics.Raycast(ray.origin, toCenter.normalized, toCenter.magnitude,
                    environmentMask, QueryTriggerInteraction.Ignore))
            {
                continue;
            }

            float score = lateralDist + (distanceAlongRay * 0.01f); // tune the 0.01f
            if ((direct && !hasDirectHit) || score < bestScore)
            {
                hasDirectHit = direct;
                bestScore = score;
                best = t;
                armor = part;
            }
        }

        if (armor) best.Enemy.SelectArmor(armor);
        return best != null;
    }

    private bool IsTargetInRange(PushPullTarget target)
    {
        return target != null && target.isActiveAndEnabled && playerRb != null
            && (target.AimPoint - playerRb.worldCenterOfMass).sqrMagnitude <= maxRange * maxRange;
    }

    private void UpdateTarget()
    {
        // After the first successful force, keep the lock even if energy runs out briefly.
        bool holdingLock = (_lockInput == LockInput.Push && _pushHeld)
            || (_lockInput == LockInput.Pull && _pullHeld);
        if (!holdingLock || !IsTargetInRange(_currentTarget))
        {
            _lockInput = LockInput.None;
            TryGetBestTarget(out PushPullTarget aimedTarget);
            if (!ReferenceEquals(aimedTarget, _currentTarget))
                ChangeTarget(aimedTarget);

            if (aimedTarget != null)
                _acquiredAimDirection = _playerCamera.transform.forward;
        }
    }

    private void ChangeTarget(PushPullTarget target)
    {
        // Stop on the old target before changing which object receives force.
        if (_isPulling)
            StopPulling();
        if (_isPushing)
            StopPushing();

        if (_currentTarget != null)
            _currentTarget.Untarget();

        _currentTarget = target;
        if (_currentTarget != null)
            _currentTarget.Target();
    }

    private void HandlePushPull()
    {
        if (_currentTarget == null)
            return;

        bool push = _pushHeld || _pushPressedThisFrame;
        bool pull = _pullHeld || _pullPressedThisFrame;

        if (!push && !pull)
            return;

        // Direction from player to target in world space.
        Vector3 dir = CalculateTargetDir(_currentTarget);

        // A successful impulse takes priority over held input for this physics step.
        if (_pushPressedThisFrame && _currentTarget.CanReceivePushImpulse && energy.TrySpendInstant(_bigImpulseCost))
        {
            PushImpulse(dir);
            return;
        }
        if (_pullPressedThisFrame && _currentTarget.CanReceivePullImpulse && energy.TrySpendInstant(_bigImpulseCost))
        {
            if (_isPushing)
            {
                StopPushing();
            }

            _isPulling = true;
            OnPull?.Invoke(true);
            _lockInput = LockInput.Pull;
            ApplyForce(_currentTarget, dir, isPull: true, baseImpulseStrength, ForceMode.Impulse, redirectMomentum: true);
            _currentTarget.RegisterImpulse(false);

            return;
        }

        if (_pushHeld)
        {
            ApplyContinuousForce(dir, isPull: false);
        }
        else if (_pullHeld)
        {
            ApplyContinuousForce(dir, isPull: true);
        }
    }

    private void PushImpulse(Vector3 direction)
    {
        if (_isPulling)
            StopPulling();

        OnPush?.Invoke(true);
        _isPushing = true;
        _lockInput = LockInput.Push;
        _currentTarget.BeginPush();
        ApplyForce(_currentTarget, direction, isPull: false, baseImpulseStrength, ForceMode.Impulse, redirectMomentum: true);
        _currentTarget.RegisterImpulse(true);
    }

    private void ApplyContinuousForce(Vector3 direction, bool isPull)
    {
        if (isPull && _isPushing)
            StopPushing();
        else if (!isPull && _isPulling)
            StopPulling();

        float fraction = energy.SpendContinuous(_continuousCostPerSecond, Time.fixedDeltaTime);
        if (fraction <= 0f)
        {
            if (isPull && _isPulling)
                StopPulling();
            else if (!isPull && _isPushing)
                StopPushing();

            return;
        }

        if (isPull && !_isPulling)
        {
            _isPulling = true;
            OnPull?.Invoke(false);
        }
        else if (!isPull && !_isPushing)
        {
            _isPushing = true;
            OnPush?.Invoke(false);
        }

        if (_lockInput != LockInput.Coin)
            _lockInput = isPull ? LockInput.Pull : LockInput.Push;
        if (!isPull && _pushPressedThisFrame)
            _currentTarget.BeginPush();

        bool startsWithPress = isPull ? _pullPressedThisFrame : _pushPressedThisFrame;
        ApplyForce(_currentTarget, direction, isPull, continuousAccelStrength * fraction, ForceMode.Acceleration,
            redirectMomentum: startsWithPress);
        _currentTarget.RegisterImpulse(!isPull);
    }

    private void ApplyForce(PushPullTarget target, Vector3 dirPlayerToTarget, bool isPull, float forceStrength,
        ForceMode forceMode, bool onlyPlayer = false, bool redirectMomentum = false)
    {
        Vector3 playerDir = isPull ? dirPlayerToTarget : -dirPlayerToTarget;
        Vector3 targetDir = isPull ? -dirPlayerToTarget : dirPlayerToTarget;
        Vector3 redirectDirection = redirectMomentum ? playerDir : Vector3.zero;

        if (onlyPlayer)
        {
            AddForcePlayer(CalculatePlayerForce(playerDir * forceStrength), forceMode);
            return;
        }

        if (target.Item) target.Item.Redirect(forceMode == ForceMode.Impulse);

        if (target.CanAnchorToSurface)
        {
            bool canAnchor = isPull || !target.IsPushReactionSuppressed;
            bool stickToSurface = !isPull && target.IsCoinTouchingSolidSurface;
            bool blocked = stickToSurface || (canAnchor && IsTargetBlocked(target, targetDir));
            if (target.IsAnchored != blocked)
                target.SetAnchored(blocked);
        }

        // Special rule: free coin -> only coin moves.
        if (target.Kind == PushPullTarget.TargetKind.Coin && !target.IsAnchored && target.Body != null)
        {
            // A free coin keeps the aim direction from when its target was acquired.
            Vector3 coinDirection = isPull ? targetDir : _acquiredAimDirection;
            float forceMultiplier = isPull ? target.PullForceMultiplier : 1f;

            target.Body.AddForce(coinDirection * forceStrength * forceMultiplier, forceMode);

            return;
        }

        // Only a pull that moves the player can cancel momentum. Reset before the speed soft cap.
        if (isPull && redirectMomentum && forceStrength > 0f && !playerRb.isKinematic
            && IsOutsideRedirectArc(playerRb.linearVelocity, playerDir, _momentumRedirectArc))
        {
            playerRb.linearVelocity = Vector3.zero;
            redirectDirection = Vector3.zero;
        }

        Vector3 playerImpulse = CalculatePlayerForce(playerDir * forceStrength);
        float mPlayer = playerRb.mass;
        float mTarget = target.InteractionMass;

        bool anchoredForThisInteraction = float.IsPositiveInfinity(mTarget);

        // Anchored targets: only move the player.
        if (anchoredForThisInteraction)
        {
            if (isPull || !target.IsPushReactionSuppressed)
                AddForcePlayer(playerImpulse, forceMode, redirectDirection);
            return;
        }

        // Mass-based split (heavier side moves less).
        float kPlayer = mTarget / (mPlayer + mTarget);
        float kTarget = mPlayer / (mPlayer + mTarget);

        playerImpulse = playerImpulse * kPlayer;
        Vector3 targetImpulse = targetDir * forceStrength * kTarget;

        if (isPull) { targetImpulse *= target.PullForceMultiplier; }

        AddForcePlayer(playerImpulse, forceMode, redirectDirection);

        if (target.Body != null)
        {
            target.Body.AddForce(targetImpulse, forceMode);
            if (target.Motor)
                target.Motor.Impulse(forceMode == ForceMode.Impulse
                    ? targetImpulse / target.Body.mass : targetImpulse * Time.fixedDeltaTime);
        }
    }

    private Vector3 CalculateTargetDir(PushPullTarget target)
    {
        return (target.AimPoint - playerRb.worldCenterOfMass).normalized;
    }

    private void AddForcePlayer(Vector3 playerImpulse, ForceMode forceMode, Vector3 redirectDirection = default)
    {
        playerRb.AddForce(playerImpulse, forceMode);
        if (!playerRb.isKinematic && playerImpulse.sqrMagnitude > 0f)
        {
            if (_motor != null && _motor.isActiveAndEnabled)
                _motor.RecordPowerForce(playerImpulse, forceMode == ForceMode.Impulse);

            if ((_horizontalDirectionChangeControl > 0f || _verticalDirectionChangeControl > 0f)
                && redirectDirection != Vector3.zero)
            {
                Vector3 change = CalculateRedirectVelocityChange(playerRb.linearVelocity, redirectDirection,
                    _horizontalDirectionChangeControl, _verticalDirectionChangeControl, _momentumRedirectArc);
                if (change != Vector3.zero)
                    playerRb.AddForce(change, ForceMode.VelocityChange);
            }

            OnPlayerForceApplied?.Invoke();
        }
    }

    private static bool IsOutsideRedirectArc(Vector3 velocity, Vector3 direction, float redirectArc)
    {
        float maxTurn = Mathf.Clamp(redirectArc, 0f, 360f) * 0.5f;
        if (velocity.sqrMagnitude < 0.0001f || direction.sqrMagnitude < 0.0001f)
            return false;

        if (Vector3.Angle(velocity, direction) > maxTurn)
            return true;

        // A shared climb or fall can hide a reversal of horizontal travel.
        velocity.y = direction.y = 0f;
        return velocity.sqrMagnitude >= 0.0001f && direction.sqrMagnitude >= 0.0001f
            && Vector3.Angle(velocity, direction) > maxTurn;
    }

    private static Vector3 CalculateRedirectVelocityChange(Vector3 velocity, Vector3 direction,
        float horizontalControl, float verticalControl, float redirectArc)
    {
        float maxTurn = Mathf.Clamp(redirectArc, 0f, 360f) * 0.5f;
        Vector3 flatVelocity = new Vector3(velocity.x, 0f, velocity.z);
        Vector3 flatDirection = new Vector3(direction.x, 0f, direction.z);
        Vector3 steeredFlatVelocity = flatVelocity;
        if (horizontalControl > 0f && flatVelocity.sqrMagnitude >= 0.0001f
            && flatDirection.sqrMagnitude >= 0.0001f)
        {
            float turn = Vector3.SignedAngle(flatVelocity, flatDirection, Vector3.up);
            if (Mathf.Abs(turn) <= maxTurn)
                steeredFlatVelocity = Quaternion.AngleAxis(turn * Mathf.Clamp01(horizontalControl), Vector3.up) * flatVelocity;
        }

        Vector3 redirected = steeredFlatVelocity + Vector3.up * velocity.y;
        if (verticalControl <= 0f || velocity.sqrMagnitude < 0.0001f || Vector3.Angle(velocity, direction) > maxTurn)
            return redirected - velocity;

        var currentPitch = new Vector2(flatVelocity.magnitude, velocity.y);
        var targetPitch = new Vector2(flatDirection.magnitude, direction.y);
        if (Vector2.Angle(currentPitch, targetPitch) > maxTurn)
            return redirected - velocity;

        float pitch = Mathf.Lerp(Mathf.Atan2(currentPitch.y, currentPitch.x),
            Mathf.Atan2(targetPitch.y, targetPitch.x), verticalControl);
        Vector3 heading = steeredFlatVelocity.sqrMagnitude > 0f ? steeredFlatVelocity.normalized : flatDirection.normalized;
        float speed = velocity.magnitude;
        redirected = speed * (heading * Mathf.Max(0f, Mathf.Cos(pitch)) + Vector3.up * Mathf.Sin(pitch));
        return redirected - velocity;
    }

    internal void PushArmor(PushPullTarget projectile, PushPullTarget armor)
    {
        if (_currentTarget == projectile)
        {
            _lockInput = LockInput.None;
            ChangeTarget(null);
        }
        armor.BeginPush();
        ApplyForce(armor, CalculateTargetDir(armor), false, baseImpulseStrength, ForceMode.Impulse, redirectMomentum: true);
        armor.RegisterImpulse(true);
    }

    public void ImpulseBackToPlayer(PushPullTarget target)
    {
        Vector3 dir = CalculateTargetDir(target);
        ApplyForce(target, dir, false, baseImpulseStrength, ForceMode.Impulse, true);
    }

    private bool IsTargetBlocked(PushPullTarget target, Vector3 targetDir)
    {
        if (target == null)
            return false;

        Vector3 dir = targetDir.normalized;
        if (dir.sqrMagnitude < 0.0001f)
            return false;

        // Long ray forward: from target towards environment
        if (!Physics.Raycast(target.AimPoint,
                             dir,
                             out RaycastHit envHit,
                             100f,
                             environmentMask,
                             QueryTriggerInteraction.Ignore))
        {
            // No environment in this direction at all.
            return false;
        }

        // Let coins strike destructibles instead of treating them as rigid anchors.
        if (target.Kind == PushPullTarget.TargetKind.Coin && envHit.collider.GetComponentInParent<IBreakable>() != null)
            return false;

        // Ray back from environment towards targets, but only a *short* distance
        // Start slightly "inside" the gap towards the target so we don't sit exactly on the environment plane.
        const float skin = 0.02f;
        Vector3 backOrigin = envHit.point + dir * skin;
        float backDistance = anchorCheckDistance + skin;

        return Physics.Raycast(backOrigin, -dir, backDistance, interactableMask, QueryTriggerInteraction.Ignore);
    }

    private Vector3 CalculatePlayerForce(Vector3 playerForce)
    {
        // Scale the whole vector so the cap never changes the direction or weakens braking.
        float speed = Vector3.Dot(playerRb.linearVelocity, playerForce.normalized);
        if (speed <= 0f)
            return playerForce;

        float t = pushPullSoftCapSpeed > 0f ? Mathf.Clamp01(speed / pushPullSoftCapSpeed) : 1f;
        return playerForce * Mathf.Lerp(1f, minPushPullMultiplier, t * t);
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        if (_playerCamera == null) return;

        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(_playerCamera.transform.position,
                        _playerCamera.transform.position + _playerCamera.transform.forward * maxRange);
    }
#endif

    private State _initial;

    [System.Serializable]
    private struct State
    {
        public Camera _playerCamera;

        // Input buffer flags (Update -> FixedUpdate).
        public bool _pushHeld;
        public bool _pullHeld;
        public bool _pushPressedThisFrame;
        public bool _pullPressedThisFrame;
        public bool _isPushing;
        public bool _isPulling;

        // Cached hit target each physics step.
        public PushPullTarget _currentTarget;
    }

    public void CaptureInitialState()
    {
        _initial = new State
        {
            _playerCamera = _playerCamera,
            _pushHeld = _pushHeld,
            _pullHeld = _pullHeld,
            _pushPressedThisFrame = _pushPressedThisFrame,
            _pullPressedThisFrame = _pullPressedThisFrame,
            _isPushing = _isPushing,
            _isPulling = _isPulling,
            _currentTarget = _currentTarget
        };
    }

    public void RestoreInitialState()
    {
        if (_currentTarget != null) { _currentTarget.Untarget(); }
        _aimLine?.Hide();
        _lockInput = LockInput.None;

        _playerCamera = _initial._playerCamera;
        _pushHeld = _initial._pushHeld;
        _pullHeld = _initial._pullHeld;
        _pushPressedThisFrame = _initial._pushPressedThisFrame;
        _pullPressedThisFrame = _initial._pullPressedThisFrame;
        _isPushing = _initial._isPushing;
        _isPulling = _initial._isPulling;
        _currentTarget = _initial._currentTarget;

        OnStopPull?.Invoke();
        OnStopPush?.Invoke();
    }
}
