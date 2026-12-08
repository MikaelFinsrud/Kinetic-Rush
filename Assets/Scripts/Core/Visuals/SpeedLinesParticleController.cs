using UnityEngine;

[DisallowMultipleComponent]
public sealed class SpeedLinesParticleController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private ParticleSystem speedLines;

    [Tooltip("Optional. If set, velocity is read from this Rigidbody.")]
    [SerializeField] private Rigidbody rigidbodySource;

    [Tooltip("Optional. If set, velocity is read from this CharacterController.")]
    [SerializeField] private CharacterController characterControllerSource;

    [Tooltip("Optional. Any component implementing IVelocityProvider (Velocity property).")]
    [SerializeField] private MonoBehaviour customVelocityProvider;

    [Header("Speed Sampling")]
    [SerializeField] private bool useHorizontalSpeed = true;

    [Tooltip("Minimum speed required before emission starts.")]
    [Min(0f)]
    [SerializeField] private float minSpeedToEnable = 8f;

    [Tooltip("Extra buffer to prevent flicker near the threshold. Set 0 to disable.")]
    [Min(0f)]
    [SerializeField] private float hysteresis = 1.5f;

    [Tooltip("Speed at which scaling reaches 100% (normalized=1).")]
    [Min(0.01f)]
    [SerializeField] private float speedForMax = 35f;

    [Tooltip("Higher values shift more of the particle effect growth toward top speed.")]
    [Range(0.1f, 6f)]
    [SerializeField] private float _speedCurveGrowth = 2.5f;

    [Header("Emission Scaling")]
    [Tooltip("Emission rate at normalized speed 0 (when active). Usually 0.")]
    [Min(0f)]
    [SerializeField] private float minRateOverTime = 0f;

    [Tooltip("Emission rate at normalized speed 1.")]
    [Min(0f)]
    [SerializeField] private float maxRateOverTime = 80f;

    [Header("Particle Speed Scaling")]
    [Tooltip("Particle start speed at normalized speed 0 (when active).")]
    [Min(0f)]
    [SerializeField] private float minParticleStartSpeed = 2f;

    [Tooltip("Particle start speed at normalized speed 1.")]
    [Min(0f)]
    [SerializeField] private float maxParticleStartSpeed = 12f;

    [SerializeField] private float minSpeedRadius = 20f;
    [SerializeField] private float maxSpeedRadius = 17f;

    [Header("Smoothing")]
    [Tooltip("How quickly values follow the target. Higher = snappier.")]
    [Min(0f)]
    [SerializeField] private float followSharpness = 12f;

    [Tooltip("Also apply scaling to all child particle systems.")]
    [SerializeField] private bool withChildren = true;

    private bool _isActive;
    private float _currentRate;
    private float _currentStartSpeed;
    private float _currentRadius;

    private void Reset()
    {
        speedLines = GetComponentInChildren<ParticleSystem>();
        rigidbodySource = GetComponentInParent<Rigidbody>();
        characterControllerSource = GetComponentInParent<CharacterController>();
    }

    private void Awake()
    {
        if (speedLines == null)
        {
            speedLines = GetComponentInChildren<ParticleSystem>();
        }

        if (speedLines == null)
        {
            enabled = false;
            Debug.LogError($"{nameof(SpeedLinesParticleController)}: No ParticleSystem assigned/found.", this);
            return;
        }

        // Start from "off"
        _currentRate = 0f;
        _currentStartSpeed = minParticleStartSpeed;
        _currentRadius = minSpeedRadius;

        ApplyToParticleSystem(_currentRate, _currentStartSpeed, _currentRadius);

        speedLines.Play(withChildren);

        // Make sure it isn't blasting in edit/awake
        SetEmitting(false);
    }

    private void Start()
    {
        if (PlayerPushPull.Instance != null)
        {
            rigidbodySource = PlayerPushPull.Instance.GetComponentInParent<Rigidbody>();
        }
    }

    private void Update()
    {
        float speed = SpeedEffectInput.GetSpeed(rigidbodySource, characterControllerSource,
            customVelocityProvider, useHorizontalSpeed);

        // Activation with hysteresis
        float enableAt = minSpeedToEnable;
        float disableAt = Mathf.Max(0f, minSpeedToEnable - hysteresis);

        if (!_isActive && speed >= enableAt)
        {
            _isActive = true;
            SetEmitting(true);
        }
        else if (_isActive && speed <= disableAt)
        {
            _isActive = false;
            SetEmitting(false); // lets current particles die naturally
        }

        float targetRate = 0f;
        float targetStartSpeed = minParticleStartSpeed;
        float targetRadius = minSpeedRadius;

        if (_isActive)
        {
            float intensity = SpeedEffectInput.EvaluateIntensity(speed, enableAt, speedForMax, _speedCurveGrowth);
            targetRate = Mathf.Lerp(minRateOverTime, maxRateOverTime, intensity);
            targetStartSpeed = Mathf.Lerp(minParticleStartSpeed, maxParticleStartSpeed, intensity);
            targetRadius = Mathf.Lerp(minSpeedRadius, maxSpeedRadius, intensity);
        }

        // Exponential smoothing (stable, framerate independent)
        float a = followSharpness <= 0f ? 1f : (1f - Mathf.Exp(-followSharpness * Time.deltaTime));
        _currentRate = Mathf.Lerp(_currentRate, targetRate, a);
        _currentStartSpeed = Mathf.Lerp(_currentStartSpeed, targetStartSpeed, a);
        _currentRadius = Mathf.Lerp(_currentRadius, targetRadius, a);

        ApplyToParticleSystem(_currentRate, _currentStartSpeed, _currentRadius);
    }

    private void SetEmitting(bool emitting)
    {
        var emission = speedLines.emission;
        emission.enabled = emitting;   // stops spawning immediately, no restart delay
    }

    private void ApplyToParticleSystem(float rateOverTime, float startSpeed, float radius)
    {
        // Emission rate
        var emission = speedLines.emission;
        emission.rateOverTime = rateOverTime;

        // Particle speed
        var main = speedLines.main;
        main.startSpeed = startSpeed;

        var shape = speedLines.shape;
        shape.radius = radius;
    }
}
