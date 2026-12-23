using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider))]
public sealed class WindVolume : MonoBehaviour
{
    [SerializeField, Tooltip("Local direction. Only the heading matters. Zero turns the wind off.")]
    private Vector3 _direction = Vector3.forward;
    [SerializeField, Min(0f), Tooltip("Constant player acceleration in metres per second squared.")]
    private float _strength = 30f;
    [SerializeField, Range(0f, 100f), Tooltip("Trail density, width, length and opacity. Does not affect wind strength.")]
    private float _visibility = 100f;
    [SerializeField] private ParticleSystem _trails;

    private BoxCollider _box;
    private ParticleSystem.MinMaxGradient _originalColors;
    private float _originalRate;
    private float _originalWidth;
    private float _originalLength;

    private void Awake()
    {
        _box = GetComponent<BoxCollider>();
        if (_trails == null) return;
        _originalColors = _trails.main.startColor;
        _originalRate = _trails.emission.rateOverTimeMultiplier;
        _originalWidth = _trails.trails.widthOverTrailMultiplier;
        _originalLength = _trails.trails.lifetimeMultiplier;
    }

    private void OnEnable() => ConfigureTrails();

    private void OnDisable()
    {
        if (_trails != null)
            _trails.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private void OnTriggerStay(Collider other)
    {
        if (isActiveAndEnabled && HazardMotionVolume.TryGetPlayer(other, Physics.AllLayers, out var player))
            player.AddAcceleration(transform.TransformDirection(_direction.normalized) * _strength);
    }

    private void ConfigureTrails()
    {
        if (_trails == null) return;
        _trails.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        Vector3 direction = _direction.normalized;
        if (_visibility <= 0f || _strength <= 0f || direction == Vector3.zero) return;

        // Offset the emitter upstream so the trails finish inside the box.
        Vector3 size = _box.size;
        Vector3 local = transform.InverseTransformVector(transform.TransformDirection(direction)).normalized;
        float distance = Mathf.Min(size.x / Mathf.Max(Mathf.Abs(local.x), 0.001f),
            size.y / Mathf.Max(Mathf.Abs(local.y), 0.001f));
        distance = Mathf.Min(distance, size.z / Mathf.Max(Mathf.Abs(local.z), 0.001f));
        Vector3 travel = local * (distance * 0.8f);
        var shape = _trails.shape;
        shape.position = _box.center - travel * 0.5f;
        shape.scale = size - new Vector3(Mathf.Abs(travel.x), Mathf.Abs(travel.y), Mathf.Abs(travel.z));
        var velocity = _trails.velocityOverLifetime;
        Vector3 speed = travel / _trails.main.startLifetime.constant;
        velocity.x = speed.x;
        velocity.y = speed.y;
        velocity.z = speed.z;
        // The midpoint reproduces the authored trails. Above it, fill more of the volume.
        float visibility = _visibility * 0.01f;
        float boost = Mathf.Max(0f, 2f * visibility - 1f);
        var emission = _trails.emission;
        emission.rateOverTimeMultiplier = _originalRate * (0.5f + visibility + boost);
        var trails = _trails.trails;
        trails.widthOverTrailMultiplier = _originalWidth * (1f + 1.6f * boost);
        trails.lifetimeMultiplier = _originalLength * (1f + 0.8f * boost);

        var main = _trails.main;
        var min = _originalColors.colorMin;
        var max = _originalColors.colorMax;
        min.a = Mathf.Clamp01(min.a * 2f * visibility);
        max.a = Mathf.Clamp01(max.a * 2f * visibility);
        main.startColor = new ParticleSystem.MinMaxGradient(min, max);
        main.simulationSpeed = Mathf.Clamp(Mathf.Sqrt(_strength / 30f), 0.4f, 3f);
        _trails.Play(false);
    }

#if UNITY_EDITOR
    private bool _refresh;
    private void OnValidate() => _refresh = true;

    private void Update()
    {
        if (!_refresh) return;
        _refresh = false;
        ConfigureTrails();
    }

    private void OnDrawGizmosSelected()
    {
        if (_strength <= 0f || _direction.normalized == Vector3.zero) return;
        var box = GetComponent<BoxCollider>();
        Vector3 center = transform.TransformPoint(box.center);
        Vector3 forward = transform.TransformDirection(_direction.normalized);
        Vector3 side = Vector3.Cross(forward, Mathf.Abs(forward.y) > 0.95f ? Vector3.right : Vector3.up).normalized;
        Color previous = Gizmos.color;
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(center - forward, center + forward);
        Gizmos.DrawLine(center + forward, center + forward * 0.6f + side * 0.3f);
        Gizmos.DrawLine(center + forward, center + forward * 0.6f - side * 0.3f);
        Gizmos.color = previous;
    }
#endif
}
