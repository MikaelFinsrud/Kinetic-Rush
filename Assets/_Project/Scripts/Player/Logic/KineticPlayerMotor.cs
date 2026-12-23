using KineticRush.Physics;
using UnityEngine;

/// <summary>
/// Rigidbody-based Quake/CS style controller:
/// - Ground + air acceleration
/// - World-space velocity (looking around does NOT rotate your velocity)
/// </summary>
[RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
[DefaultExecutionOrder(10)] // Receive push/pull and coin impacts before integrating gravity this step.
public partial class KineticPlayerMotor : MonoBehaviour, IResettable
{
    public static KineticPlayerMotor Instance { get; private set; }
    public Vector3 Velocity => _rb != null ? _rb.linearVelocity : Vector3.zero;
    public bool ControlsLocked => _externalMotion.ControlsLocked(Time.fixedTimeAsDouble);

    // World-space m/s once, or m/s² submitted once per physics step.
    public void AddVelocityChange(Vector3 change) => _externalMotion.AddVelocityChange(change);
    public void AddAcceleration(Vector3 acceleration) => _externalMotion.AddAcceleration(acceleration);
    public void LockControls(float seconds) => _externalMotion.LockControls(Time.fixedTimeAsDouble, seconds);

    public event System.Action OnMovement;
    public bool Sliding => _state.IsSliding;
    public bool SlidingOnGround => _state.IsSliding && _state.IsGrounded;
    public float SlideAge => _state.SlideAge;
    public float SlideImpact => _state.SlideImpact;
    public float SlideJump => _state.SlideJump;
    public float SlideSteer => _state.MoveInput.x;
    public Vector3 FloorNormal => _state.GroundNormal;
    public Collider Floor => _state.Floor;

    [Header("References")]
    [SerializeField] private Transform cameraRoot; // assign PlayerCameraRoot in inspector

    [Header("Movement")]
    [SerializeField] private float maxGroundSpeed = 10f;
    [SerializeField] private float groundAcceleration = 60f;
    [SerializeField] private float groundFriction = 8f;
    [SerializeField, Range(0f, 89f)]
    private float maxWalkableSlopeAngle = 50f;

    [SerializeField] private float maxAirSpeed = 10f;
    [SerializeField] private float airFriction = 8f;
    [SerializeField] private float airAcceleration = 20f;
    [Tooltip("Extra turning power while in air (0 = none, 1-5 = CS-style feel)")]
    [SerializeField] private float airControl = 2f;

    [Header("Jump & Gravity")]
    [SerializeField] private float jumpHeight = 1.6f;
    [SerializeField] private float gravityMultiplier = 2f;
    [SerializeField] private float linearGravityDrag = 0.15f; // try 0.05–0.4
    [Tooltip("Fraction of horizontal speed kept on a normal standing/running jump (0 = none, 1 = keep all).")]
    [SerializeField, Range(0f, 1f)] private float normalJumpHorizontalRetention = 0.25f;
    [Tooltip("Maximum horizontal speed allowed on a normal jump after applying retention.")]
    [SerializeField] private float normalJumpMaxHorizontalSpeed = 6f;

    [Header("Push/Pull Gravity")]
    [Tooltip("How strongly powers replace ordinary gravity and air drag with gravity along the force.")]
    [SerializeField, Range(0f, 1f)] private float _gravityCompensation = 1f;
    [Tooltip("Fraction of gravity along a downward power. Zero gives equal acceleration in every direction.")]
    [SerializeField, Range(0f, 1f)] private float _downwardGravityContribution = 0.5f;
    [Tooltip("Minimum seconds of compensation after an impulse. Holding a power extends this window.")]
    [SerializeField, Min(0f)] private float _impulseCompensationDuration = 0.2f;
    [Tooltip("Seconds to blend back to normal gravity once compensation ends.")]
    [SerializeField, Min(0f)] private float _gravityRecoveryDuration = 0.15f;

    [Header("Jump Grace (Coyote Time)")]
    [SerializeField] private float coyoteTime = 0.1f; // 0.1s is a good start

    [Header("Grounding")]
    [SerializeField] private float groundCheckRadius = 0.3f;
    [SerializeField] private float groundCheckDistance = 0.6f;
    [SerializeField] private LayerMask groundLayers;

    [Header("Look")]
    [SerializeField] private float mouseSensitivity = 2f;
    [SerializeField] private float maxPitch = 89f;

    [Header("Slide")]
    [InspectorName("Slide Start Speed")]
    [Tooltip("Horizontal speed required to enter a slide, in m/s.")]
    [SerializeField] private float minSlideSpeed = 8f;
    [Tooltip("Seconds before low speed can end a grounded slide. Release and jumping still cancel immediately.")]
    [SerializeField, Min(0f)] private float _minimumSlideDuration = 0.25f;
    [Tooltip("Instant speed added along slide direction when slide starts.")]
    [SerializeField] private float slideBoost = 2f;
    [Tooltip("If your current speed is above this, slide gives no extra boost.")]
    [SerializeField] private float slideBoostSpeedThreshold = 16f;
    [Tooltip("Base slide deceleration in m/s² after the friction delay.")]
    [SerializeField, Min(0f)] private float slideFriction = 1f;
    [Tooltip("X: seconds since the friction delay ended. Y: extra deceleration in m/s² added to Slide Friction while sliding on the ground.")]
    [SerializeField] private AnimationCurve _slideFrictionCurve = AnimationCurve.Linear(0f, 0f, 3f, 24f);
    [Tooltip("Seconds at the start of each slide without slide friction. Zero applies friction immediately.")]
    [SerializeField, Min(0f)] private float _slideTimeBeforeFriction = 0.15f;
    [Tooltip("Seconds after releasing a slide to keep slide friction and full horizontal jump speed. Zero disables the grace period.")]
    [SerializeField, Min(0f)] private float _slideReleaseGraceTime = 0.1f;
    [Tooltip("End a grounded slide when horizontal speed falls below this value in m/s.")]
    [SerializeField, Min(0f)] private float _slideStopSpeed = 1.5f;
    [SerializeField] private float slideBufferTime = 0.1f;
    [SerializeField] private float slideCooldownTime = 0.2f;
    [SerializeField, Range(0f, 5f)]
    private float downhillSlideGravityMultiplier;

    [Header("Crouch")]
    [Tooltip("Capsule height multiplier when crouched/ sliding.")]
    [SerializeField] private float crouchHeightMultiplier = 0.5f;
    [Tooltip("Ground move speed multiplier while crouched (not sliding).")]
    [SerializeField] private float crouchSpeedMultiplier = 0.5f;
    // Retain the existing Inspector value when opening saved scenes and prefabs.
#pragma warning disable CS0414
    [Tooltip("Reserved crouch acceleration setting. Crouched movement currently uses ground acceleration.")]
    [SerializeField] private float crouchAccelerationMultiplier = 0.7f;
#pragma warning restore CS0414

    [Header("Crouch / Slide Camera")]
    [Tooltip("How far to move the camera down when crouched (local Y). Negative value.")]
    [SerializeField] private float crouchCameraHeightOffset = -0.6f;
    [Tooltip("How far to move the camera down when sliding (local Y). Negative value.")]
    [SerializeField] private float slideCameraHeightOffset = -0.8f;
    [Tooltip("How fast the camera moves between standing and crouched height.")]
    [SerializeField] private float cameraCrouchLerpSpeed = 12f;

    // Ground state
    private bool _isOnSteepSlope;
    private ExternalMotion _externalMotion;

    private Rigidbody _rb;
    private CapsuleCollider _capsule;
    private InputManager _inputManager;
    private PlayerOverdrive _overdrive;
    private float AirFactor => _overdrive ? _overdrive.AirFactor : 1f;


    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogError("KineticPlayerMotor already exists!.");
            Destroy(this.gameObject);
            return;
        }
        Instance = this;

        _rb = GetComponentInParent<Rigidbody>();
        TryGetComponent(out _overdrive);
        _capsule = GetComponentInParent<CapsuleCollider>();

        _rb.useGravity = false;      // we apply gravity manually
        _rb.freezeRotation = true;   // we rotate via script

        _state.Yaw = transform.eulerAngles.y;

        _state.StandingHeight = _capsule.height;
        _state.StandingCenter = _capsule.center;

        _state.CrouchedHeight = _state.StandingHeight * crouchHeightMultiplier;

        // shift center down so feet stay at the same place
        _state.CrouchedCenter = _state.StandingCenter;
        _state.CrouchedCenter.y -= (_state.StandingHeight - _state.CrouchedHeight) * 0.5f;

        if (cameraRoot != null)
        {
            _state.StandingCamLocalY = cameraRoot.localPosition.y;
            _state.CrouchedCamLocalY = _state.StandingCamLocalY + crouchCameraHeightOffset;
            _state.SlideCamLocalY = _state.StandingCamLocalY + slideCameraHeightOffset;
            _state.TargetCamLocalY = _state.StandingCamLocalY;
        }
    }

    private void Start()
    {
        SubscribeToInput();
        CaptureInitialState();
        LockCursor();
    }

    private void OnEnable()
    {
        SubscribeToInput();
    }

    private void OnDisable()
    {
        if (_inputManager != null)
        {
            _inputManager.OnJumpActionPerformed -= QueueJump;
            _inputManager.OnSlideActionStarted -= QueueSlide;
            _inputManager.OnSlideActionStopped -= QueueSlideRelease;
        }
        _inputManager = null;
        _externalMotion = default;
        _state.PowerGravity = default;
        ClearInput();
        _state.SlideBufferTimer = 0f;
        _state.SlideReleaseTimer = 0f;
        UnlockCursor();
    }

    private void SubscribeToInput()
    {
        if (_inputManager != null || InputManager.Instance == null) return;

        _inputManager = InputManager.Instance;
        _inputManager.OnJumpActionPerformed += QueueJump;
        _inputManager.OnSlideActionStarted += QueueSlide;
        _inputManager.OnSlideActionStopped += QueueSlideRelease;
    }

    private void QueueJump() => _state.JumpQueued = !ControlsLocked;

    private void QueueSlide()
    {
        if (ControlsLocked) return;
        _state.SlidePressed = true;
        _state.SlideReleased = false;
        _state.SlideBufferTimer = slideBufferTime;
    }

    private void QueueSlideRelease()
    {
        _state.SlidePressed = false;
        _state.SlideReleased = true;
        _state.SlideBufferTimer = 0f;
    }

    private void Update()
    {
        CheckPortal();
        if (Time.timeScale == 0f)
            return;

        ReadInput();
        HandleLook();
    }

    private void FixedUpdate()
    {
        CheckPortal();
        if (!ControlsLocked && _state.MoveInput.sqrMagnitude > 0.0001f)
            OnMovement?.Invoke();

        _state.SlideHeld = _inputManager?.IsSlidingHeld() ?? false;
        CheckGround();
        ApplyMovement();
        ClearInput();
    }

    private void LateUpdate()
    {
        UpdateCameraHeight();
    }

    private void ReadInput()
    {
        _state.MoveInput = InputManager.Instance?.GetMovementVectorNormalized() ?? Vector2.zero;

        _state.LookInput = InputManager.Instance?.GetLookInputVector() ?? Vector2.zero;

    }

    private void ClearInput()
    {
        _state.SlidePressed = false;
        _state.SlideReleased = false;
        _state.JumpQueued = false;
    }

    private void HandleLook()
    {
        _state.Yaw += _state.LookInput.x * mouseSensitivity;
        _state.Pitch -= _state.LookInput.y * mouseSensitivity;
        _state.Pitch = Mathf.Clamp(_state.Pitch, -maxPitch, maxPitch);

        // Rotate body only around Y (yaw)
        transform.rotation = Quaternion.Euler(0f, _state.Yaw, 0f);

        // Rotate camera root for pitch
        if (cameraRoot != null)
        {
            cameraRoot.localRotation = Quaternion.Euler(_state.Pitch, 0f, 0f);
        }
    }

    private bool IsWalkable(Vector3 normal)
    {
        // Equivalent to Vector3.Angle(normal, Vector3.up) <= maxWalkableSlopeAngle
        float minDot = Mathf.Cos(maxWalkableSlopeAngle * Mathf.Deg2Rad);
        return Vector3.Dot(normal, Vector3.up) >= minDot;
    }

    private void CheckGround()
    {
        _state.Floor = null;
        Vector3 origin = transform.position + Vector3.up * 1f;
        if (Physics.SphereCast(origin, groundCheckRadius, Vector3.down, out RaycastHit hit, groundCheckDistance, groundLayers, QueryTriggerInteraction.Ignore))
        {
            _state.Floor = hit.collider;
            _state.GroundNormal = hit.normal;
            _state.IsGrounded = IsWalkable(_state.GroundNormal);
            _isOnSteepSlope = !_state.IsGrounded;
        }
        else
        {
            _state.IsGrounded = false;
            _isOnSteepSlope = false;
            _state.GroundNormal = Vector3.up;
        }
    }

    private void ConstrainVelocityToGroundPlane(ref Vector3 velocity)
    {
        // Remove any component into/out of the surface normal.
        // This stops the solver from repeatedly "correcting" you uphill.
        velocity = Vector3.ProjectOnPlane(velocity, _state.GroundNormal);
    }

    private void UpdateSlideCooldownTimer()
    {
        if (_state.SlideCooldownTimer > 0f)
        {
            _state.SlideCooldownTimer -= Time.fixedDeltaTime;
            if (_state.SlideCooldownTimer < 0f) _state.SlideCooldownTimer = 0f;
        }
    }

    private void ApplyMovement()
    {
        Vector3 velocity = _rb.linearVelocity;

        if (_state.IsSliding)
            _state.SlideAge += Time.fixedDeltaTime;
        _state.SlideJump = Mathf.MoveTowards(_state.SlideJump, 0f, Time.fixedDeltaTime / 0.18f);
        UpdateSlideCooldownTimer();

        UpdateCoyoteTimer(velocity);

        if (ControlsLocked)
        {
            // Coast through paralysis. Keep gravity and the collision solver, skip
            // steering, friction, buffered actions and ground-plane snapping.
            _state.MoveInput = default;
            _state.SlideBufferTimer = 0f;
            _state.SlideReleaseTimer = 0f;
            if (_state.IsCrouching && !_state.IsSliding && !_state.SlideHeld)
                TryStandUp();
            velocity += Physics.gravity * (gravityMultiplier * Time.fixedDeltaTime);
        }
        else
        {
            ApplyControlledMovement(ref velocity);
        }

        // Apply launches after ground projection so an upward impulse survives.
        _rb.linearVelocity = velocity + _externalMotion.Consume(Time.fixedDeltaTime);
    }

    private void ApplyControlledMovement(ref Vector3 velocity)
    {
        HandleSlideCrouch(ref velocity);

        bool inSlideGrace = _state.SlideReleaseTimer > 0.00001f;
        if (_state.IsGrounded)
        {
            if (_state.IsSliding)
            {
                SlideMove(ref velocity); // no normal ground friction
            }
            else
            {
                if (inSlideGrace)
                {
                    Vector3 tangent = Vector3.ProjectOnPlane(velocity, _state.GroundNormal);
                    velocity = tangent.normalized * SlideSpeedAfterFriction(tangent.magnitude);
                }
                else
                {
                    ApplyHorizontalFriction(ref velocity, groundFriction, 1f);
                }
                GroundMove(ref velocity);
            }
        }
        else
        {
            float compensation = _gravityCompensation
                * _state.PowerGravity.Weight(Time.fixedTimeAsDouble, _gravityRecoveryDuration);
            // Independent horizontal and falling drag would bend a diagonal launch.
            ApplyHorizontalFriction(ref velocity, airFriction * AirFactor * (1f - compensation), 10f);

            if (!_isOnSteepSlope)
            {
                AirMove(ref velocity);
            }

            ApplyExtraGravity(ref velocity, compensation);
        }

        if (_state.JumpQueued)
        {
            bool canJumpFromGround = _state.IsGrounded;
            bool canJumpFromCoyote = !_state.IsGrounded && _state.CoyoteTimer > 0f && velocity.y <= 0f;

            if (canJumpFromGround || canJumpFromCoyote)
            {
                if (_state.IsSliding || inSlideGrace) _state.SlideJump = 1f;
                Jump(ref velocity, _state.IsSliding || inSlideGrace);
                _state.SlideReleaseTimer = 0f;
                OnMovement?.Invoke();

                if (_state.IsSliding)
                {
                    StopSlide();
                }
            }
        }

        // Count down after movement so even a one-step window covers the next jump.
        _state.SlideReleaseTimer = Mathf.Max(0f, _state.SlideReleaseTimer - Time.fixedDeltaTime);

        // Slide auto-stop conditions (after movement/jump)
        if (_state.IsSliding)
        {
            bool releasedKey = !_state.SlideHeld;
            float horizontalSpeedSquared = velocity.x * velocity.x + velocity.z * velocity.z;
            bool speedTooLow = _state.IsGrounded && _state.SlideAge >= _minimumSlideDuration
                && horizontalSpeedSquared < _slideStopSpeed * _slideStopSpeed;

            if (releasedKey || speedTooLow)
            {
                if (releasedKey && _state.IsGrounded)
                    _state.SlideReleaseTimer = _slideReleaseGraceTime;

                StopSlide();
            }
        }

        if (_state.IsGrounded && !_state.JumpQueued) // don't fight the jump impulse
        {
            ConstrainVelocityToGroundPlane(ref velocity);
        }
    }

    private void UpdateCoyoteTimer(Vector3 velocity)
    {
        if (_state.IsGrounded && velocity.y <= 0f)
        {
            // As long as we are on the ground (and not going up),
            // keep resetting the grace window.
            _state.CoyoteTimer = coyoteTime;
        }
        else
        {
            // Count down when we’re in the air
            _state.CoyoteTimer -= Time.fixedDeltaTime;
            if (_state.CoyoteTimer < 0f)
            {
                _state.CoyoteTimer = 0f;
            }
        }
    }

    #region Ground & Air Move

    private void GroundMove(ref Vector3 velocity)
    {
        Vector3 wishDir = GetWishDirectionOnPlane(_state.GroundNormal);
        if (wishDir.sqrMagnitude < 0.0001f)
            return;

        float maxSpeed = maxGroundSpeed;

        if (_state.IsCrouching && !_state.IsSliding)
        {
            maxSpeed *= crouchSpeedMultiplier;
        }

        Accelerate(ref velocity, wishDir, maxSpeed, groundAcceleration);
    }

    private void AirMove(ref Vector3 velocity)
    {
        Vector3 wishDir = GetWishDirectionOnPlane(Vector3.up);
        if (wishDir.sqrMagnitude < 0.0001f)
            return;

        // Standard air acceleration
        Accelerate(ref velocity, wishDir, maxAirSpeed, airAcceleration);

        // Simple "air control" � allows redirecting more when already moving
        if (airControl > 0f)
        {
            // Split velocity into vertical and horizontal
            Vector3 vertical = Vector3.Project(velocity, Vector3.up);
            Vector3 horizontal = Vector3.ProjectOnPlane(velocity, Vector3.up); // XZ only

            float hSpeed = horizontal.magnitude;
            if (hSpeed > 0.1f)
            {
                Vector3 hDir = horizontal.normalized;
                float dot = Vector3.Dot(hDir, wishDir);               // alignment in plane
                float controlAmount = airControl * dot * Time.fixedDeltaTime;

                if (controlAmount > 0f)
                {
                    // Bend horizontal direction only, preserve horizontal speed
                    Vector3 newHDir = (hDir + wishDir * controlAmount).normalized;
                    horizontal = newHDir * hSpeed;
                }
            }

            // Recombine horizontal + vertical
            velocity = horizontal + vertical;
        }
    }

    private static void ApplyHorizontalFriction(ref Vector3 velocity, float friction, float speedDivisor)
    {
        Vector3 lateral = Vector3.ProjectOnPlane(velocity, Vector3.up);
        float speed = lateral.magnitude;
        if (speed <= 0.0001f)
            return;

        float drop = speed / speedDivisor * friction * Time.fixedDeltaTime;
        float newSpeed = Mathf.Max(speed - drop, 0f);
        lateral *= newSpeed / speed;
        velocity = new Vector3(lateral.x, velocity.y, lateral.z);
    }

    private void Accelerate(ref Vector3 velocity, Vector3 wishDir, float maxSpeed, float accel)
    {
        float currentSpeed = Vector3.Dot(velocity, wishDir);
        float addSpeed = maxSpeed - currentSpeed;

        if (addSpeed <= 0f)
        {
            return;
        }

        float accelSpeed = accel * Time.fixedDeltaTime * maxSpeed;
        if (accelSpeed > addSpeed)
            accelSpeed = addSpeed;

        velocity += wishDir * accelSpeed;
    }

    private Vector3 GetWishDirectionOnPlane(Vector3 planeNormal)
    {
        if (_state.MoveInput.sqrMagnitude < 0.0001f)
            return Vector3.zero;

        // Input direction in camera space (ignoring pitch)
        Vector3 camForward = cameraRoot != null
            ? Vector3.ProjectOnPlane(cameraRoot.forward, Vector3.up).normalized
            : transform.forward;
        Vector3 camRight = cameraRoot != null
            ? Vector3.ProjectOnPlane(cameraRoot.right, Vector3.up).normalized
            : transform.right;

        Vector3 wishDir = camForward * _state.MoveInput.y + camRight * _state.MoveInput.x;
        wishDir = Vector3.ProjectOnPlane(wishDir, planeNormal).normalized;

        return wishDir;
    }

    #endregion

    #region Jump & Gravity

    private void Jump(ref Vector3 velocity, bool preserveHorizontalMomentum)
    {
        // Remove any downward velocity before jump
        if (velocity.y < 0f)
            velocity.y = 0f;

        float gravity = Physics.gravity.magnitude * gravityMultiplier;
        float jumpVel = Mathf.Sqrt(2f * gravity * jumpHeight);

        // We'll rebuild velocity, so cache horizontal first
        Vector3 horizontal = Vector3.ProjectOnPlane(velocity, Vector3.up);
        float horizontalSpeed = horizontal.magnitude;

        // --- Horizontal handling ---
        if (!preserveHorizontalMomentum)
        {
            // Normal jump: bleed off most horizontal speed
            if (horizontalSpeed > 0.0001f)
            {
                float targetSpeed = horizontalSpeed * normalJumpHorizontalRetention;

                // Optional clamp so you can't keep crazy sprint/slide speed by jumping
                targetSpeed = Mathf.Min(targetSpeed, normalJumpMaxHorizontalSpeed);

                horizontal = horizontal.normalized * targetSpeed;
            }
            // If speed is already tiny, we just leave it as-is (effectively zero)
        }

        // --- Rebuild final velocity ---
        velocity = horizontal;
        velocity.y += jumpVel;

        // We just jumped: no longer grounded and no coyote grace
        _state.IsGrounded = false;
        _state.CoyoteTimer = 0f;
    }

    internal void RecordPowerForce(Vector3 force, bool isImpulse)
    {
        _state.PowerGravity.RecordForce(force, Time.fixedTimeAsDouble, isImpulse ? _impulseCompensationDuration : 0f);
    }

    private void ApplyExtraGravity(ref Vector3 velocity, float compensation)
    {
        Vector3 gravity = Physics.gravity * gravityMultiplier;
        Vector3 normal = GravityStep.Apply(velocity, gravity, linearGravityDrag * AirFactor, Time.fixedDeltaTime);
        Vector3 assisted = _state.PowerGravity.HelpfulGravity(gravity, _downwardGravityContribution);
        velocity = Vector3.Lerp(normal, velocity + assisted * Time.fixedDeltaTime, compensation);
    }

    #endregion

    private void OnDrawGizmosSelected()
    {
        // Visualize ground check
        Gizmos.color = Color.green;
        Vector3 origin = transform.position + Vector3.up * 1f;
        Vector3 end = origin + Vector3.down * groundCheckDistance;
        Gizmos.DrawWireSphere(end, groundCheckRadius);
    }

    private void LockCursor()
    {
        Cursor.lockState = CursorLockMode.Locked; // centers + locks
        Cursor.visible = false;                   // hide cursor
    }

    private void UnlockCursor()
    {
        Cursor.lockState = CursorLockMode.None;   // free
        Cursor.visible = true;                    // show cursor
    }

    private void SetCrouchedCamera(bool crouched, bool slide)
    {
        if (cameraRoot == null) return;

        if (crouched)
        {
            _state.TargetCamLocalY = _state.CrouchedCamLocalY;
        }
        else if (slide)
        {
            _state.TargetCamLocalY = _state.SlideCamLocalY;
        }
        else
        {
            _state.TargetCamLocalY = _state.StandingCamLocalY;
        }
    }

    private void UpdateCameraHeight()
    {
        if (cameraRoot == null) return;

        Vector3 localPos = cameraRoot.localPosition;
        float currentY = localPos.y;
        float targetY = _state.TargetCamLocalY;
        if (SlidingOnGround)
        {
            float dip = Mathf.Sin(Mathf.PI * Mathf.Clamp01(SlideAge / 0.24f));
            float vibration = Mathf.InverseLerp(5f, 30f, Velocity.magnitude) * Mathf.Sin(Time.time * 74f);
            targetY -= (0.04f + SlideImpact * 0.04f) * dip + vibration * 0.004f;
        }

        if (Mathf.Approximately(currentY, targetY))
            return;

        float t = Time.deltaTime * cameraCrouchLerpSpeed;
        float newY = Mathf.Lerp(currentY, targetY, t);

        localPos.y = newY;
        cameraRoot.localPosition = localPos;
    }
}
