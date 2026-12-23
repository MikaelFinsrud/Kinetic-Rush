using UnityEngine;

[DisallowMultipleComponent]
public sealed class RisingLava : MonoBehaviour, IResettable
{
    [SerializeField, Min(0f), Tooltip("Surface speed in world metres per second.")]
    private float _riseSpeed = 1f;
    [SerializeField, Min(0f), Tooltip("World metres above the starting surface.")]
    private float _maximumHeight = 10f;
    [SerializeField, Min(0f), Tooltip("Seconds to wait after activation.")]
    private float _startDelay = 2f;
    [SerializeField, Tooltip("Optional. Leave empty to start the delay on level start and restart.")]
    private HazardActivationTrigger _activationTrigger;

    [SerializeField, Tooltip("Shared lava mesh and lethal trigger. Keep this child level.")]
    private BoxCollider _volume;

    private Vector3 _initialPosition;
    private Vector3 _initialScale;
    private double _elapsed;
    private bool _captured;
    private bool _finished;

    private void Start() => CaptureInitialState();

    public void CaptureInitialState()
    {
        var pool = _volume.transform;
        _initialPosition = pool.localPosition;
        _initialScale = pool.localScale;
        _captured = true;
        _elapsed = 0d;
        _finished = false;
    }

    public void RestoreInitialState()
    {
        // The restart manager also visits inactive placements before their first Start.
        if (!_captured) return;
        _elapsed = 0d;
        _finished = false;
        var pool = _volume.transform;
        pool.localPosition = _initialPosition;
        pool.localScale = _initialScale;
    }

    private void FixedUpdate()
    {
        if (_finished || _riseSpeed <= 0f || (_activationTrigger != null && !_activationTrigger.Activated))
            return;

        _elapsed += Time.fixedDeltaTime;
        if (_elapsed <= _startDelay) return;

        float rise = Mathf.Min(_maximumHeight, (float)((_elapsed - _startDelay) * _riseSpeed));
        _finished = rise >= _maximumHeight;

        // Expand the shared unit cube from the bottom, independent of placement scale.
        var pool = _volume.transform;
        float localRise = rise / pool.parent.lossyScale.y;
        pool.localScale = _initialScale + Vector3.up * localRise;
        pool.localPosition = _initialPosition + Vector3.up * (0.5f * localRise);
    }

    private void OnDrawGizmosSelected()
    {
        if (_volume == null) return;
        var pool = _volume.transform;
        var surface = _captured ? _initialPosition + Vector3.up * (_initialScale.y * 0.5f)
                                : pool.localPosition + Vector3.up * (pool.localScale.y * 0.5f);
        var center = pool.parent.TransformPoint(surface);
        var size = pool.lossyScale;
        var previous = Gizmos.matrix;
        var color = Gizmos.color;
        Gizmos.color = new Color(1f, 0.35f, 0.05f);
        Gizmos.matrix = Matrix4x4.TRS(center, pool.rotation, Vector3.one);
        Gizmos.DrawLine(Vector3.zero, Vector3.up * _maximumHeight);
        Gizmos.DrawWireCube(Vector3.up * _maximumHeight, new Vector3(size.x, 0f, size.z));
        Gizmos.matrix = previous;
        Gizmos.color = color;
    }
}
