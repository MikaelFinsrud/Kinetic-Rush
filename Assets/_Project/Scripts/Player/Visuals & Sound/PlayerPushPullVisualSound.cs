using UnityEngine;

public class PlayerPushPullVisualSound : MonoBehaviour
{
    internal static int HandLayer => LayerMask.NameToLayer("FirstPerson");

    [SerializeField] private PlayerPushPull playerPushPull;
    [SerializeField] private AudioSource pushAudioSource;
    [SerializeField] private AudioSource pullAudioSource;
    [SerializeField] private Animator handAnimator;
    [Header("Hand assignments")]
    [SerializeField] private PushPullHand _leftHand = new PushPullHand(PushPullHand.Role.Push);
    [SerializeField] private PushPullHand _rightHand = new PushPullHand(PushPullHand.Role.Pull);
    [Header("Gesture speed multipliers")]
    [SerializeField, Range(0.25f, 3f)] private float _pushSpeed = 1f;
    [SerializeField, Range(0.25f, 3f)] private float _pullSpeed = 1f;
    private static readonly int s_pushSpeed = Animator.StringToHash("PushSpeed");
    private static readonly int s_pullSpeed = Animator.StringToHash("PullSpeed");
    [Header("Effects")]
    [SerializeField] private Material _sparkMaterial;
    [SerializeField, Min(0.01f)] private float _handRadius = 0.16f;
    [SerializeField, Min(0.01f)] private float _targetRadius = 1.1f;
    [Header("Impulse")]
    [SerializeField, Range(1f, 5f)] private float _burstScale = 2.6f;
    [SerializeField, Range(0f, 5f)] private float _shockwaveRadius = 2.25f;
    [SerializeField, Range(0.1f, 0.6f)] private float _shockwaveDuration = 0.34f;
    [SerializeField] private ContinuousSparkSettings _continuousForce = new ContinuousSparkSettings();

    [Header("Slide")]
    [SerializeField] private Material _slideDust;
    [SerializeField, Tooltip("Particle tints by ground type. Alpha scales the existing particle opacity.")]
    private SlideColors _slideColors = new SlideColors();
    [SerializeField] private SlideParticleSettings _slideParticles = new SlideParticleSettings();
    [SerializeField] private AudioClip _slideEntry;
    [SerializeField] private AudioClip _slideLoop;
    [SerializeField] private AudioClip _slideExit;

    private SlideFeedback _slide;
    private KineticPlayerMotor _motor;
    private bool _pull;
    private PushPullSparks _targetSparks;
    private PushPullTarget _target;
    private bool _sustaining;
    private float _fadeUntil;

    internal PushPullHand LeftHand => _leftHand;
    internal PushPullHand RightHand => _rightHand;
    internal PushPullTarget EffectTarget => _target;
    internal bool Pulling => _pull;
    internal bool Sustaining => _sustaining;
    internal event System.Action<bool> ImpulsePlayed;
    internal float GestureStart { get; private set; }
    internal Vector3 Contact { get; private set; }

    private void Awake()
    {
        if (playerPushPull) playerPushPull.TryGetComponent(out _motor);
        _slide = new SlideFeedback(handAnimator.transform, _slideDust, _sparkMaterial, _slideColors,
            _slideParticles, _slideEntry, _slideLoop, _slideExit);
        _leftHand.Initialize(handAnimator, "Left", transform, _sparkMaterial);
        _rightHand.Initialize(handAnimator, "Right", transform, _sparkMaterial);
        if (_sparkMaterial != null)
            _targetSparks = new PushPullSparks(transform, "Target Sparks", _sparkMaterial);
    }

    private void OnEnable()
    {
        if (playerPushPull == null)
            return;

        playerPushPull.OnPush += HandlePush;
        playerPushPull.OnPull += HandlePull;
        playerPushPull.OnStopPush += HandleStopPush;
        playerPushPull.OnStopPull += HandleStopPull;
    }

    private void OnDisable()
    {
        _slide?.Reset();
        _leftHand.Reset();
        _rightHand.Reset();
        ClearSparks();
        if (playerPushPull == null)
            return;

        playerPushPull.OnPush -= HandlePush;
        playerPushPull.OnPull -= HandlePull;
        playerPushPull.OnStopPush -= HandleStopPush;
        playerPushPull.OnStopPull -= HandleStopPull;
    }

    private void LateUpdate()
    {
        _leftHand.UpdatePose(_sustaining, _pull);
        _rightHand.UpdatePose(_sustaining, _pull);
        _slide.Tick(_motor, _leftHand.Available, _rightHand.Available);
        if (!_sustaining && _target == null && _fadeUntil == 0f)
            return;

        if (_target == null || !_target.isActiveAndEnabled || playerPushPull == null ||
            !playerPushPull.isActiveAndEnabled || (!_sustaining && Time.time >= _fadeUntil))
        {
            ClearSparks();
            return;
        }

        Contact = _target.GetSparkPosition(transform.position);
        float radius = _target.Kind == PushPullTarget.TargetKind.Coin ? _targetRadius * 0.35f : _targetRadius;
        if (_targetSparks == null)
            return;

        _targetSparks.Place(Contact, transform.rotation, radius);
        _leftHand.UpdateSparks(_pull, _sustaining, transform, _handRadius, _continuousForce);
        _rightHand.UpdateSparks(_pull, _sustaining, transform, _handRadius, _continuousForce);
        if (_sustaining)
            _targetSparks.Sustain(_continuousForce, _continuousForce.TargetScale);
    }

    private void ClearSparks()
    {
        _leftHand.ClearSparks();
        _rightHand.ClearSparks();
        _targetSparks?.Clear();
        _target = null;
        _sustaining = false;
        _fadeUntil = 0f;
    }

    private void StopSparks()
    {
        _sustaining = false;
        _fadeUntil = Time.time + Mathf.Max(0.36f * Mathf.Max(1f, _continuousForce.Lifetime), _shockwaveDuration);
    }

    private void HandleStopPull()
    {
        if (_pull)
            StopSparks();
    }

    private void HandleStopPush()
    {
        if (!_pull)
            StopSparks();
    }

    private void HandlePull(bool isImpulse) => PlayFeedback(true, isImpulse, pullAudioSource);
    private void HandlePush(bool isImpulse) => PlayFeedback(false, isImpulse, pushAudioSource);

    private void PlayFeedback(bool pull, bool isImpulse, AudioSource audioSource)
    {
        if (!_sustaining || _pull != pull || _target != playerPushPull.CurrentTarget || isImpulse)
            GestureStart = Time.time;
        _pull = pull;
        handAnimator.SetFloat(pull ? s_pullSpeed : s_pushSpeed, pull ? _pullSpeed : _pushSpeed);
        _target = playerPushPull.CurrentTarget;
        _sustaining = true;
        _leftHand.Begin(pull, isImpulse, _burstScale, _shockwaveRadius, _shockwaveDuration);
        _rightHand.Begin(pull, isImpulse, _burstScale, _shockwaveRadius, _shockwaveDuration);
        _targetSparks?.Begin(pull, isImpulse, _burstScale, _shockwaveRadius, _shockwaveDuration);

        if (isImpulse)
        {
            audioSource.pitch = Random.Range(1.4f, 1.7f);
            audioSource.Play();
            ImpulsePlayed?.Invoke(pull);
        }
    }
}
