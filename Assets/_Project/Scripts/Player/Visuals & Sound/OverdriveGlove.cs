using System.Collections.Generic;
using UnityEngine;

// Assign the shared mesh's vertices to anatomical regions in the starting pose.
// The indices stay with their bones even when the arms cross.
internal sealed class OverdriveGlove
{
    internal enum Region { Fingers, Palm, Wrist, Forearm, Elbow, UpperArm }

    private readonly Transform _finger, _knuckle, _wrist, _elbow, _upper;
    private readonly List<int>[] _regions = new List<int>[6];
    private readonly Vector3[] _centers = new Vector3[6];
    private readonly Vector3[] _vertices;

    internal OverdriveGlove(Transform knuckle, Vector3[] vertices, Transform view, bool right)
    {
        _knuckle = knuckle;
        _finger = knuckle.GetChild(0);
        _wrist = knuckle.parent.parent;
        _elbow = _wrist.parent;
        _upper = _elbow.parent;
        _vertices = vertices;
        Sample();
        for (int i = 0; i < _regions.Length; i++)
            _regions[i] = new List<int>();

        for (int i = 0; i < vertices.Length; i++)
        {
            if ((view.InverseTransformPoint(vertices[i]).x > 0f) != right) continue;
            int nearest = 0;
            float distance = float.MaxValue;
            for (int j = 0; j < _centers.Length; j++)
            {
                float d = (vertices[i] - _centers[j]).sqrMagnitude;
                if (d >= distance) continue;
                distance = d;
                nearest = j;
            }
            // Avoid the folded fabric between the sleeve segments. It can be
            // nearer a forearm sample than the elbow while facing into the bend.
            if (nearest >= (int)Region.Forearm)
            {
                Vector3 offset = vertices[i] - _elbow.position;
                Vector3 lower = _wrist.position - _elbow.position;
                Vector3 upper = _upper.position - _elbow.position;
                float lowerT = Mathf.Clamp01(Vector3.Dot(offset, lower) / lower.sqrMagnitude);
                float upperT = Mathf.Clamp01(Vector3.Dot(offset, upper) / upper.sqrMagnitude);
                float lowerDistance = (offset - lowerT * lower).sqrMagnitude;
                float upperDistance = (offset - upperT * upper).sqrMagnitude;
                if (Mathf.Min(lowerDistance, upperDistance) > 0.105f * 0.105f) continue;
                if (lowerDistance < upperDistance)
                    nearest = (int)(lowerT < 0.26f ? Region.Elbow : Region.Forearm);
                else
                    nearest = (int)(upperT < 0.26f ? Region.Elbow : Region.UpperArm);
            }
            _regions[nearest].Add(i);
        }
    }

    internal void Sample()
    {
        _centers[(int)Region.Fingers] = _finger.position;
        _centers[(int)Region.Palm] = Vector3.Lerp(_wrist.position, _knuckle.position, 0.68f);
        _centers[(int)Region.Wrist] = _wrist.position;
        _centers[(int)Region.Forearm] = Vector3.Lerp(_wrist.position, _elbow.position, 0.48f);
        _centers[(int)Region.Elbow] = _elbow.position;
        _centers[(int)Region.UpperArm] = Vector3.Lerp(_elbow.position, _upper.position, 0.67f);
    }

    internal Vector3 Axis(Region region)
    {
        if (region <= Region.Palm) return (_knuckle.position - _wrist.position).normalized;
        if (region <= Region.Forearm) return (_wrist.position - _elbow.position).normalized;
        return (_elbow.position - _upper.position).normalized;
    }

    internal bool TrySurface(Region region, Vector3 axis, Vector3 eye, float angle,
        out Vector3 origin, out Vector3 normal)
    {
        Vector3 towardEye = (eye - _centers[(int)region]).normalized;
        Vector3 facing = Vector3.ProjectOnPlane(towardEye, axis).normalized;
        Vector3 radial = facing * Mathf.Cos(angle) + Vector3.Cross(axis, facing) * Mathf.Sin(angle);
        normal = (radial + towardEye * 0.25f).normalized;
        List<int> indices = _regions[(int)region];
        origin = default;
        float best = float.MinValue;
        for (int i = 0; i < indices.Count; i++)
        {
            Vector3 point = _vertices[indices[i]];
            float score = Vector3.Dot(point, normal);
            if (score <= best) continue;
            best = score;
            origin = point;
        }
        return indices.Count > 0;
    }

    internal static Vector3 ZapDirection(Vector3 axis, Vector3 normal, Vector3 random)
    {
        Vector3 tangent = Vector3.ProjectOnPlane(axis, normal).normalized;
        Vector3 sideways = Vector3.Cross(normal, tangent);
        float angle = random.y * Mathf.PI;
        Vector3 glide = tangent * Mathf.Cos(angle) + sideways * Mathf.Sin(angle);
        float departure = random.z * random.z * 1.42f;
        return glide * Mathf.Cos(departure) + normal * Mathf.Sin(departure);
    }
}
