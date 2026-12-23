using UnityEngine;

[RequireComponent(typeof(SphereCollider))]
[DisallowMultipleComponent]
public sealed class BlackHole : MonoBehaviour
{
    private const float k_DefaultRadius = 12f;
    [SerializeField, Min(0.01f), Tooltip("Pull range. Also scales the gold ring and distortion.")]
    private float _attractionRadius = k_DefaultRadius;
    [SerializeField, Min(0f), Tooltip("Peak acceleration in m/s² with the default curve.")]
    private float _attractionStrength = 60f;
    [SerializeField, Tooltip("X is distance from the centre (0) to the outer edge (1). Y multiplies strength.")]
    private AnimationCurve _strengthCurve = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);
    [SerializeField, Min(0.01f)] private float _lethalCoreRadius = 1f;
    [SerializeField] private Transform _core;
    [SerializeField] private Transform _outerVisuals;

    private SphereCollider _field;

    private void Awake()
    {
        _field = GetComponent<SphereCollider>();
        ApplyRadii();
    }

    private void ApplyRadii()
    {
        _field.radius = _attractionRadius;
        _core.localScale = Vector3.one * _lethalCoreRadius;
        // The ring and lens inherit core size. Keep a visible rim even for short pull ranges.
        float ratio = _attractionRadius / k_DefaultRadius;
        _outerVisuals.localScale = Vector3.one * (ratio < 1f ? Mathf.Lerp(0.75f, 1f, ratio) : Mathf.Sqrt(ratio));
    }

    private void OnTriggerEnter(Collider other) => Attract(other);
    private void OnTriggerStay(Collider other) => Attract(other);

    private void Attract(Collider other)
    {
        if (!isActiveAndEnabled || !HazardMotionVolume.TryGetPlayer(other, Physics.AllLayers, out var player))
            return;

        Vector3 inward = transform.position - other.bounds.center;
        float squared = inward.sqrMagnitude;
        float radius = _field.bounds.extents.x;
        if (squared >= radius * radius || squared < 0.000001f) return;

        float distance = Mathf.Sqrt(squared);
        float multiplier = Mathf.Max(0f, _strengthCurve.Evaluate(distance / radius));
        player.AddAcceleration(inward * (_attractionStrength * multiplier / distance));
    }

#if UNITY_EDITOR
    public void PreviewRadii()
    {
        if (!_core || !_outerVisuals) return;
        _field = GetComponent<SphereCollider>();
        UnityEditor.Undo.RecordObjects(new Object[] { _field, _core, _outerVisuals }, "Resize black hole");
        ApplyRadii();
        UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(_field);
        UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(_core);
        UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(_outerVisuals);
    }

    private bool _refresh;

    private void OnValidate()
    {
        _lethalCoreRadius = Mathf.Min(_lethalCoreRadius, _attractionRadius);
        _refresh = true;
    }

    private void Update()
    {
        if (!_refresh) return;
        _refresh = false;
        ApplyRadii();
    }

    private void OnDrawGizmosSelected()
    {
        Color previous = Gizmos.color;
        Vector3 scale = transform.lossyScale;
        float size = Mathf.Max(scale.x, Mathf.Max(scale.y, scale.z));
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, _attractionRadius * size);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, _lethalCoreRadius * size);
        Gizmos.color = previous;
    }
#endif
}
