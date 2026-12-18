// Copyright (c) 2026 Cobalt Graphics. All rights reserved.
// Cobalt VFX - procedural lightning: a jagged main bolt (midpoint displacement) with branches, re-rolled several times per second,
// rendered with line renderers and faded out at the end.

using System.Collections.Generic;
using UnityEngine;

namespace Cobalt.VFX
{
    /// <summary>A lightning bolt between two points (local offsets from this transform by default).</summary>
    public sealed class VfxLightning : MonoBehaviour
    {
        public Vector3 StartOffset = new Vector3(0, 12, 0);
        public Vector3 EndOffset = Vector3.zero;
        public Material Material;
        [ColorUsage(true, true)] public Color Color = new Color(1.6f, 2.2f, 4f, 1f);
        public float Width = 0.22f;
        [Range(2, 8)] public int Detail = 6;
        public float Jitter = 0.18f;
        public int Branches = 4;
        public float Refresh = 0.05f;
        public float Duration = 0.45f;
        [Tooltip("Small arcs: start and end both near the transform (ground crackle).")] public bool Crackle;
        public float CrackleRadius = 1.2f;

        private readonly List<LineRenderer> _lines = new List<LineRenderer>();
        private float _t, _next;
        private System.Random _rng;

        private void OnEnable()
        {
            _t = 0;
            _next = 0;
            _rng = new System.Random(UnityEngine.Random.Range(1, int.MaxValue));
        }

        private LineRenderer Line(int i)
        {
            while (_lines.Count <= i)
            {
                var go = new GameObject("Bolt " + _lines.Count);
                go.transform.SetParent(transform, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.useWorldSpace = true;
                lr.sharedMaterial = Material;
                lr.textureMode = LineTextureMode.Stretch;
                lr.numCapVertices = 2;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                _lines.Add(lr);
            }
            return _lines[i];
        }

        private float R() { return (float)_rng.NextDouble(); }

        private List<Vector3> Bolt(Vector3 a, Vector3 b, int detail, float jitter)
        {
            var pts = new List<Vector3> { a, b };
            float j = jitter * Vector3.Distance(a, b);
            for (int level = 0; level < detail; level++)
            {
                var next = new List<Vector3>(pts.Count * 2);
                for (int k = 0; k < pts.Count - 1; k++)
                {
                    next.Add(pts[k]);
                    var mid = (pts[k] + pts[k + 1]) * 0.5f;
                    var dir = (pts[k + 1] - pts[k]).normalized;
                    var perp = Vector3.Cross(dir, new Vector3(R() - 0.5f, R() - 0.5f, R() - 0.5f)).normalized;
                    next.Add(mid + perp * (R() - 0.3f) * j);
                }
                next.Add(pts[pts.Count - 1]);
                pts = next;
                j *= 0.52f;
            }
            return pts;
        }

        private void Regenerate(float fade)
        {
            var p = transform.position;
            Vector3 a, b;
            if (Crackle)
            {
                float ang = R() * Mathf.PI * 2;
                a = p + new Vector3(Mathf.Cos(ang), 0.05f, Mathf.Sin(ang)) * CrackleRadius * (0.3f + 0.7f * R());
                b = p + new Vector3(Mathf.Cos(ang + 2f), 0.05f + R() * 0.6f, Mathf.Sin(ang + 2f)) * CrackleRadius * (0.3f + 0.7f * R());
            }
            else { a = p + StartOffset; b = p + EndOffset; }
            var main = Bolt(a, b, Detail, Jitter);
            int used = 0;
            Draw(Line(used++), main, Width, fade);
            for (int i = 0; i < Branches; i++)
            {
                int from = 2 + (int)(R() * (main.Count * 0.7f));
                if (from >= main.Count - 1) continue;
                var s = main[from];
                var dir = (main[Mathf.Min(main.Count - 1, from + 3)] - s).normalized;
                var side = new Vector3(R() - 0.5f, -0.2f - R() * 0.5f, R() - 0.5f);
                var e = s + (dir + side).normalized * Vector3.Distance(a, b) * (0.12f + 0.18f * R());
                Draw(Line(used++), Bolt(s, e, Mathf.Max(2, Detail - 2), Jitter * 1.2f), Width * 0.45f, fade * 0.8f);
            }
            for (int i = used; i < _lines.Count; i++) _lines[i].enabled = false;
        }

        private void Draw(LineRenderer lr, List<Vector3> pts, float width, float fade)
        {
            lr.enabled = true;
            lr.positionCount = pts.Count;
            lr.SetPositions(pts.ToArray());
            lr.widthCurve = new AnimationCurve(new Keyframe(0, width * 0.6f), new Keyframe(0.5f, width), new Keyframe(1, width * 0.4f));
            var c = Color * fade;
            c.a = 1;
            lr.startColor = c;
            lr.endColor = c;
        }

        private void Update()
        {
            _t += Time.deltaTime;
            float fade = Duration > 0 ? Mathf.Clamp01(1 - (_t / Duration - 0.6f) / 0.4f) : 1;
            if (Duration > 0 && _t >= Duration)
            {
                foreach (var l in _lines) l.enabled = false;
                return;
            }
            if (_t >= _next)
            {
                _next = _t + Refresh * (0.6f + 0.8f * R());
                Regenerate(fade);
            }
        }
    }
}
