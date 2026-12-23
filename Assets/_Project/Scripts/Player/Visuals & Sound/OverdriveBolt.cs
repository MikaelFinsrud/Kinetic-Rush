using UnityEngine;
using UnityEngine.Rendering;

// Reuse the line and point buffer. Only the noise changes at the flicker rate;
// the two attachments move at the camera's full frame rate.
internal sealed class OverdriveBolt
{
    private readonly LineRenderer _line;
    private readonly Vector3[] _points;
    private readonly Vector3[] _noise;
    private readonly System.Random _random;
    private int _tick = -1;

    internal OverdriveBolt(Transform parent, Material material, string name, int layer, int segments, int seed)
    {
        var go = new GameObject(name) { layer = layer };
        go.transform.SetParent(parent, false);
        _line = go.AddComponent<LineRenderer>();
        _line.enabled = false;
        _line.sharedMaterial = material;
        _line.shadowCastingMode = ShadowCastingMode.Off;
        _line.receiveShadows = false;
        _line.useWorldSpace = true;
        _line.positionCount = segments + 1;
        _line.numCornerVertices = 2;
        _points = new Vector3[segments + 1];
        _noise = new Vector3[segments + 1];
        _random = new System.Random(seed);
    }

    internal void Hide() => _line.enabled = false;
    internal bool Visible => _line.enabled;
    internal Vector3 Middle => _points[_points.Length / 2];
    internal Vector3 Offset => _noise[1];
    internal Vector3 Variation { get; private set; }
    internal Vector3 Direction { get; private set; }

    private float Signed() => (float)_random.NextDouble() * 2f - 1f;

    internal void Refresh(int tick)
    {
        if (tick == _tick) return;
        _tick = tick;
        Variation = new Vector3(Signed(), Signed(), Signed());
        Direction = new Vector3(Signed(), Signed(), Signed());
        // Midpoint displacement on a power-of-two segment count.
        for (int step = _noise.Length - 1; step > 1; step /= 2)
        {
            int half = step / 2;
            float amplitude = Mathf.Pow((float)step / (_noise.Length - 1), 0.68f);
            for (int i = half; i < _noise.Length; i += step)
                _noise[i] = (_noise[i - half] + _noise[i + half]) * 0.5f +
                    new Vector3(Signed(), Signed(), Signed()) * amplitude;
        }
    }

    internal void Draw(Vector3 from, Vector3 to, Color color, float width, float scatter,
        float progress = 1f, Vector3 outward = default, float clearance = 0f,
        OverdriveSurface surface = null)
    {
        Vector3 delta = to - from;
        Vector3 axis = delta.normalized;
        int last = _points.Length - 1;
        for (int i = 0; i <= last; i++)
        {
            float t = (float)i / last;
            Vector3 noise = Vector3.ProjectOnPlane(_noise[i], axis) * (scatter * progress);
            // Keep the entire polyline on the outside of the glove's tangent plane.
            float lift = i == 0 ? 0f : clearance;
            _points[i] = from + delta * (t * progress) + noise +
                outward * (lift - Mathf.Min(0f, Vector3.Dot(noise, outward)));
        }
        if (surface != null && surface.Crosses(_points))
        {
            Hide();
            return;
        }
        _line.startWidth = width;
        _line.endWidth = width * 0.65f;
        _line.startColor = _line.endColor = color;
        _line.SetPositions(_points);
        _line.enabled = true;
    }
}
