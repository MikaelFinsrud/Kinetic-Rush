using UnityEngine;
using Unity.Cinemachine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[DisallowMultipleComponent]
public sealed class SpeedFOVController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private CinemachineCamera targetCamera;

    [Tooltip("Optional. If set, velocity is read from this Rigidbody.")]
    [SerializeField] private Rigidbody rigidbodySource;

    [Tooltip("Optional. If set, velocity is read from this CharacterController.")]
    [SerializeField] private CharacterController characterControllerSource;

    [Tooltip("Optional. Any component implementing IVelocityProvider (Velocity property).")]
    [SerializeField] private MonoBehaviour customVelocityProvider;

    [Header("FOV Settings")]
    [SerializeField] private bool useHorizontalSpeed = true;

    [Tooltip("If 0, we'll grab the camera's current FOV on Awake.")]
    [SerializeField] private float baseFov = 0f;

    [Min(0f)]
    [SerializeField] private float maxExtraFov = 18f;

    [Min(0.01f)]
    [Tooltip("Speed at which FOV and motion blur reach their maximum intensity.")]
    [SerializeField] private float speedForMaxFov = 35f;

    [Tooltip("Minimum speed required before FOV scaling starts.")]
    [Min(0f)]
    [SerializeField] private float minSpeedToEnable = 3f;

    [Tooltip("Extra buffer to prevent flicker near the threshold. Set 0 to disable.")]
    [Min(0f)]
    [SerializeField] private float hysteresis = 0.5f;

    [Tooltip("Higher values shift more of the FOV and blur growth toward top speed.")]
    [Range(0.1f, 6f)]
    [SerializeField] private float _speedCurveGrowth = 2.5f;

    [Header("Smoothing")]
    [Tooltip("How quickly FOV follows the target. Lower = snappier, higher = smoother.")]
    [Min(0f)]
    [SerializeField] private float smoothTime = 0.12f;

    [Header("Motion Blur")]
    [Range(0f, 1f)]
    [SerializeField] private float _maxMotionBlur = 0.35f;

    [Header("Slide")]
    [SerializeField] private float _slideRoll = 4f;
    [SerializeField] private float _slideFov = 5f;
    private KineticPlayerMotor _motor;
    private float _slideWeight;
    private float _baseDutch;
    private float _currentFov;
    private float _fovVelocity;
    private bool _isActive;
    private Volume _motionBlurVolume;
    private VolumeProfile _motionBlurProfile;
    private MotionBlur _motionBlur;

    private void Reset()
    {
        targetCamera = FindAnyObjectByType<CinemachineCamera>();
        rigidbodySource = FindAnyObjectByType<Rigidbody>();
        characterControllerSource = GetComponentInParent<CharacterController>();
    }

    private void Awake()
    {
        if (targetCamera == null)
            targetCamera = FindAnyObjectByType<CinemachineCamera>();

        if (targetCamera == null)
        {
            enabled = false;
            Debug.LogError($"{nameof(SpeedFOVController)}: No Camera found/assigned.", this);
            return;
        }

        if (baseFov <= 0f)
            baseFov = targetCamera.Lens.FieldOfView;

        _baseDutch = targetCamera.Lens.Dutch;
        _currentFov = targetCamera.Lens.FieldOfView;
    }

    private void Start()
    {
        if (PlayerPushPull.Instance != null)
        {
            rigidbodySource = PlayerPushPull.Instance.GetComponentInParent<Rigidbody>();
        }

        if (rigidbodySource != null) rigidbodySource.TryGetComponent(out _motor);

        if (!TryGetComponent(out UniversalAdditionalCameraData cameraData)
            || !cameraData.renderPostProcessing
            || (cameraData.volumeLayerMask.value & (1 << gameObject.layer)) == 0)
            return;

        // Keep the speed effect independent of the level's lighting profile.
        var volumeObject = new GameObject("Speed Motion Blur");
        volumeObject.layer = gameObject.layer;
        volumeObject.transform.SetParent(transform, false);
        _motionBlurVolume = volumeObject.AddComponent<Volume>();
        _motionBlurVolume.isGlobal = true;
        _motionBlurVolume.priority = 10f;
        _motionBlurProfile = ScriptableObject.CreateInstance<VolumeProfile>();
        _motionBlur = _motionBlurProfile.Add<MotionBlur>();
        _motionBlur.intensity.Override(0f);
        _motionBlur.mode.Override(MotionBlurMode.CameraOnly);
        _motionBlur.quality.Override(MotionBlurQuality.Medium);
        _motionBlur.clamp.Override(0.035f);
        _motionBlurVolume.sharedProfile = _motionBlurProfile;
    }

    private void OnDisable()
    {
        if (targetCamera != null && _slideWeight > 0f)
        {
            targetCamera.Lens.Dutch = _baseDutch;
            targetCamera.Lens.FieldOfView = _currentFov;
            _slideWeight = 0f;
        }
        if (_motionBlur != null)
            _motionBlur.intensity.value = 0f;
    }

    private void OnDestroy()
    {
        if (_motionBlurVolume != null)
        {
            _motionBlurVolume.enabled = false;
            Destroy(_motionBlurVolume.gameObject);
        }

        if (_motionBlur != null)
            Destroy(_motionBlur);
        if (_motionBlurProfile != null)
            Destroy(_motionBlurProfile);
    }

    private void Update()
    {
        float speed = SpeedEffectInput.GetSpeed(rigidbodySource, characterControllerSource,
            customVelocityProvider, useHorizontalSpeed);

        if (_motionBlur != null)
        {
            float intensity = SpeedEffectInput.EvaluateIntensity(speed, 0f, speedForMaxFov, _speedCurveGrowth);
            _motionBlur.intensity.value = _maxMotionBlur * intensity;
        }

        // Activation with hysteresis to avoid flicker
        float enableAt = minSpeedToEnable;
        float disableAt = Mathf.Max(0f, minSpeedToEnable - hysteresis);

        if (!_isActive && speed >= enableAt) _isActive = true;
        else if (_isActive && speed <= disableAt) _isActive = false;

        float targetFov = baseFov;

        if (_isActive)
        {
            float intensity = SpeedEffectInput.EvaluateIntensity(speed, enableAt, speedForMaxFov, _speedCurveGrowth);
            targetFov = baseFov + (maxExtraFov * intensity);
        }

        _currentFov = smoothTime <= 0f
            ? targetFov
            : Mathf.SmoothDamp(_currentFov, targetFov, ref _fovVelocity, smoothTime);

        bool sliding = _motor != null && _motor.Sliding;
        _slideWeight = Mathf.MoveTowards(_slideWeight, sliding ? 1f : 0f, Time.deltaTime / (sliding ? 0.12f : 0.2f));
        float blend = Mathf.SmoothStep(0f, 1f, _slideWeight);
        targetCamera.Lens.Dutch = _baseDutch + _slideRoll * blend;
        targetCamera.Lens.FieldOfView = _currentFov + _slideFov * blend;
    }

}
