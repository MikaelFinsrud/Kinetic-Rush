using UnityEngine;

// Test the short, jagged paths against both animated arms. Bounds are shared
// across all zaps for the frame. No physics colliders or mesh cooking required.
internal sealed class OverdriveSurface
{
    private readonly int[] _indices;
    private readonly Bounds[] _bounds;
    internal Vector3[] Vertices { get; }

    internal OverdriveSurface(Mesh pose)
    {
        Vertices = new Vector3[pose.vertexCount];
        _indices = pose.triangles;
        _bounds = new Bounds[_indices.Length / 3];
    }

    internal void Sample(System.Collections.Generic.List<Vector3> vertices, Matrix4x4 toWorld)
    {
        for (int i = 0; i < vertices.Count; i++)
            Vertices[i] = toWorld.MultiplyPoint3x4(vertices[i]);
        for (int i = 0; i < _bounds.Length; i++)
        {
            int j = 3 * i;
            Bounds box = new Bounds(Vertices[_indices[j]], Vector3.zero);
            box.Encapsulate(Vertices[_indices[j + 1]]);
            box.Encapsulate(Vertices[_indices[j + 2]]);
            _bounds[i] = box;
        }
    }

    internal bool Crosses(Vector3[] path)
    {
        Bounds box = new Bounds(path[0], Vector3.zero);
        for (int i = 1; i < path.Length; i++) box.Encapsulate(path[i]);
        for (int i = 0; i < _bounds.Length; i++)
        {
            if (!_bounds[i].Intersects(box)) continue;
            int j = 3 * i;
            Vector3 a = Vertices[_indices[j]];
            Vector3 b = Vertices[_indices[j + 1]];
            Vector3 c = Vertices[_indices[j + 2]];
            Vector3 n = Vector3.Cross(b - a, c - a);
            float previous = Vector3.Dot(path[0] - a, n);
            for (int k = 1; k < path.Length; k++)
            {
                float next = Vector3.Dot(path[k] - a, n);
                if (previous * next < 0f)
                {
                    Vector3 p = Vector3.LerpUnclamped(path[k - 1], path[k], previous / (previous - next));
                    // The first point is intentionally on a triangle vertex.
                    if ((k > 1 || (p - path[0]).sqrMagnitude > 1e-8f) &&
                        Vector3.Dot(Vector3.Cross(b - a, p - a), n) >= 0f &&
                        Vector3.Dot(Vector3.Cross(c - b, p - b), n) >= 0f &&
                        Vector3.Dot(Vector3.Cross(a - c, p - c), n) >= 0f)
                        return true;
                }
                previous = next;
            }
        }
        return false;
    }
}
