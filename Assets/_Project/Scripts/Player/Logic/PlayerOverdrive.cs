using KineticRush.Physics;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(KineticPlayerMotor), typeof(PlayerEnergy))]
public sealed class PlayerOverdrive : MonoBehaviour, IResettable
{
    [SerializeField] private InputManager _input;
    [SerializeField] private OverdriveVfx _visuals;

    [Header("Momentum (m/s and percent per second)")]
    [SerializeField, Min(0.01f)] private float _startFillupVelocity = 12f;
    [SerializeField, Min(0.01f)] private float _maxVelocity = 35f;
    [SerializeField, Min(0f)] private float _startFillPerSecond = 5f;
    [SerializeField, Min(0f)] private float _maxFillPerSecond = 25f;
    [Tooltip("Drain just below Start Fillup Velocity. Maximum drain applies at rest.")]
    [SerializeField, Min(0f)] private float _startDrainPerSecond = 2f;
    [SerializeField, Min(0f)] private float _maxDrainPerSecond = 15f;

    [Header("Overdrive")]
    [SerializeField, Min(0.1f)] private float _duration = 8f;
    [SerializeField, Min(1f)] private float _pushMultiplier = 1.5f;
    [SerializeField, Min(1f)] private float _pullMultiplier = 1.5f;
    [Tooltip("Scales Max Range for both acquiring and holding push/pull targets during Overdrive.")]
    [SerializeField, Min(1f)] private float _pushPullRangeMultiplier = 1.5f;
    [SerializeField, Range(0f, 1f)] private float _airFrictionReduction = 0.5f;
    [SerializeField, Range(0f, 1f)] private float _slideFrictionReduction = 0.75f;
    [Tooltip("Percent of maximum energy added on activation, capped at full.")]
    [SerializeField, Range(0f, 100f)] private float _energyResetPercent = 100f;
    [SerializeField, Range(0f, 1f)] private float _energyCostReduction = 0.5f;

    private KineticPlayerMotor _motor;
    private PlayerEnergy _energy;
    private MomentumMeter _meter;

    public float Fill => _meter.Fill;
    public bool Ready => _meter.Ready;
    public bool Active => _meter.Active;
    public string KeyLabel => _input.OverdriveKey;
    internal float AirFactor => Active ? 1f - _airFrictionReduction : 1f;
    internal float SlideFactor => Active ? 1f - _slideFrictionReduction : 1f;
    internal float RangeFactor => Active ? _pushPullRangeMultiplier : 1f;
    internal float EnergyUsageFactor => Active ? 1f - _energyCostReduction : 1f;
    internal float ForceFactor(bool pull) => Active ? (pull ? _pullMultiplier : _pushMultiplier) : 1f;

    private void OnValidate()
    {
        _maxVelocity = Mathf.Max(_startFillupVelocity + 0.01f, _maxVelocity);
        _maxFillPerSecond = Mathf.Max(_startFillPerSecond, _maxFillPerSecond);
        _maxDrainPerSecond = Mathf.Max(_startDrainPerSecond, _maxDrainPerSecond);
    }

    private void Awake()
    {
        _motor = GetComponent<KineticPlayerMotor>();
        _energy = GetComponent<PlayerEnergy>();
    }

    private void OnEnable()
    {
        if (_input) _input.OnOverdrivePerformed += Activate;
    }

    private void OnDisable()
    {
        if (_input) _input.OnOverdrivePerformed -= Activate;
        RestoreInitialState();
    }

    private void Activate()
    {
        if (Time.timeScale <= 0f || _motor.ControlsLocked || !_meter.TryActivate(_duration)) return;
        _energy.Add(_energy.Max * (_energyResetPercent * 0.01f));
        _visuals.SetActive(true);
    }

    private void FixedUpdate()
    {
        bool wasActive = Active;
        _meter.Tick(_motor.Velocity.magnitude, Time.fixedDeltaTime, _startFillupVelocity, _maxVelocity,
            _startFillPerSecond, _maxFillPerSecond, _startDrainPerSecond, _maxDrainPerSecond);
        if (wasActive && !Active) _visuals.SetActive(false);
    }

    // Every new run starts empty, including a restart during the strike freeze.
    public void CaptureInitialState() { }

    public void RestoreInitialState()
    {
        _meter = default;
        if (_visuals) _visuals.SetActive(false);
    }
}
