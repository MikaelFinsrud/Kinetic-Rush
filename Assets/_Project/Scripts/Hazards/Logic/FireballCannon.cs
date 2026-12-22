using UnityEngine;

[DisallowMultipleComponent]
public sealed class FireballCannon : MonoBehaviour, IResettable
{
    [Header("Firing")]
    [SerializeField, Tooltip("Optional. Leave empty to fire automatically.")]
    private HazardActivationTrigger _activationTrigger;
    [SerializeField, Min(0)] private float _startDelay = 1.5f;
    [SerializeField, Min(.05f)] private float _cooldown = 3f;
    [SerializeField, Tooltip("Barrel exit. Use Barrel Elevation to aim.")] private Transform _muzzle;

    [Header("Fireball")]
    [SerializeField, Min(.01f), Tooltip("Metres per second.")] private float _speed = 12;
    [SerializeField, Min(.01f)] private float _fireballRadius = .4f;
    [SerializeField, Min(.01f)] private float _lifetime = 6;
    [SerializeField] private LayerMask _impactLayers = Physics.DefaultRaycastLayers;
    [Header("Explosion")]
    [SerializeField, Min(.01f)] private float _blastRadius = 3;
    [SerializeField] private LayerMask _damageLayers = 1 << 6;
    [Header("Effects")]
    [SerializeField] private GameObject _fireball;
    [SerializeField] private ParticleSystem _explosion;
    [SerializeField, Min(.01f)] private float _visualScale = 1;

    [Header("Fireball lighting")]
    [SerializeField, Min(0), Tooltip("Distance in metres from the fireball in every direction.")]
    private float _lightRange = 6f;
    [SerializeField, Min(0)] private float _lightIntensity = 24f;

    [Header("Barrel animation")]
    [SerializeField, Min(0), Tooltip("Seconds before each shot, capped by the current firing interval. Zero disables the warning.")]
    private float _windUpTime = .85f;
    [SerializeField, Min(0)] private float _glowIntensity = 4f;
    [SerializeField, Range(0, 1.0f)] private float _recoilDistance = .24f;
    [SerializeField, Min(.01f)] private float _recoilDuration = .35f;
    [SerializeField, Tooltip("Horizontal: fraction of recoil duration. Vertical: fraction of recoil distance, from rest (0) to full kick (1).")]
    private AnimationCurve _recoilCurve = new AnimationCurve(
        new Keyframe(0f, 0f, 0f, 22f),
        new Keyframe(.08f, 1f, 0f, 0f),
        new Keyframe(1f, 0f, 0f, 0f));
    [SerializeField, Range(0, 100)] private int _sparkCount = 32;
    [SerializeField] private ParticleSystem _charge;
    [SerializeField] private Light _barrelLight;
    [SerializeField] private ParticleSystem _sparks;

    private float _remaining, _interval;
    private double _shotTime = -1;
    private Transform _barrel;
    private Vector3 _restPosition;


    private void Awake()
    {
        if (_muzzle)
        {
            _barrel = _muzzle.parent;
            _restPosition = _barrel.localPosition;
        }
        CaptureInitialState();
    }

    public void CaptureInitialState()
    {
        _remaining = _interval = _startDelay;
        ResetAnimation();
    }

    public void RestoreInitialState() => CaptureInitialState();
    private void OnDisable() => ResetAnimation();

    private void ResetAnimation()
    {
        _shotTime = -1;
        if (_barrel) _barrel.localPosition = _restPosition;
        if (_sparks) _sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ShowCharge(0);
    }

    private void ShowCharge(float amount)
    {
        if (_barrelLight)
        {
            _barrelLight.enabled = amount > 0;
            _barrelLight.intensity = amount * amount * _glowIntensity;
        }
        if (!_charge) return;
        if (amount <= 0)
        {
            if (_charge.particleCount > 0) _charge.Clear();
            return;
        }
        if (_charge.particleCount == 0) _charge.Emit(6);
        _charge.transform.localScale = Vector3.one * amount;
    }

    // Sample each rendered frame so the short kick isn't quantized to physics ticks.
    private void LateUpdate()
    {
        if (_shotTime < 0) return;
        float duration = Mathf.Min(_recoilDuration, _interval);
        float t = (float)(Time.timeAsDouble - _shotTime) / duration;
        if (t >= 1f)
        {
            _shotTime = -1;
            _barrel.localPosition = _restPosition;
            return;
        }

        float kick = _recoilCurve.Evaluate(t) * _recoilDistance;
        _barrel.localPosition = _restPosition - _barrel.localRotation * Vector3.forward * kick;
    }

    private void FixedUpdate()
    {
        if (!_muzzle || !_fireball || (_activationTrigger && !_activationTrigger.Activated)) return;
        _remaining -= Time.fixedDeltaTime;
        if (_remaining > 0)
        {
            float warning = Mathf.Min(_windUpTime, _interval);
            ShowCharge(warning > 0 ? Mathf.Clamp01(1f - _remaining / warning) : 0);
            return;
        }
        _interval = Mathf.Max(_cooldown, Time.fixedDeltaTime);
        _remaining += _interval;
        _barrel.localPosition = _restPosition;
        _shotTime = Time.fixedTimeAsDouble;
        ShowCharge(0);
        if (_sparks && _sparkCount > 0) _sparks.Emit(_sparkCount);

        // Shots already in flight outlive a destroyed cannon.
        var shot = Instantiate(_fireball, _muzzle.position, _muzzle.rotation);
        var glow = shot.GetComponentInChildren<Light>();
        if (glow)
        {
            glow.type = LightType.Point;
            glow.transform.position = shot.transform.position;
            glow.enabled = _lightRange > 0 && _lightIntensity > 0;
            glow.range = Mathf.Max(.01f, _lightRange);
            glow.intensity = _lightIntensity;
        }
        shot.AddComponent<FireballProjectile>().Launch(transform, _speed, _fireballRadius,
            _lifetime, _impactLayers, _blastRadius, _damageLayers, _explosion, _visualScale);
    }

    private void OnDrawGizmosSelected()
    {
        if (!_muzzle) return;
        var previous = Gizmos.color;
        Gizmos.color = new Color(1, .4f, .05f);
        Vector3 start = _muzzle.position;
        Vector3 end = start + _muzzle.forward * (_speed * _lifetime);
        Gizmos.DrawWireSphere(start, _fireballRadius);
        if (Physics.SphereCast(start, _fireballRadius, _muzzle.forward, out var hit,
                _speed * _lifetime, _impactLayers, QueryTriggerInteraction.Ignore))
        {
            end = hit.point;
            Gizmos.DrawWireSphere(end, _blastRadius);
        }
        Gizmos.DrawLine(start, end);
        Gizmos.color = previous;
    }
}
