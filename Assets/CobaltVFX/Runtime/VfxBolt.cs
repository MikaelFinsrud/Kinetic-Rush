// Copyright (c) 2026 Cobalt Graphics. All rights reserved.
// Cobalt VFX - procedural lightning with timing: a jagged bolt (midpoint displacement) with branches, re-rolled several times
// per second. Can wait (Delay), strike several times (Strikes, Interval, Scatter), follow a target (Target, e.g. a beam end),
// run through a chain of points (Chain) or crackle around its origin (Crackle). Each strike can emit a particle burst at the
// point it hits (StrikeBurst).

using System.Collections.Generic;
using UnityEngine;

namespace Cobalt.VFX
{
    public sealed class VfxBolt : MonoBehaviour
    {
        public Material Material;
        [ColorUsage(true, true)] public Color Color = new Color(1.6f, 2.2f, 4f, 1f);
        public float Width = 0.2f;
        [Tooltip("A wide soft line in GlowColor under every bolt (0 = none).")] public float GlowWidth = 5f;
        [ColorUsage(true, true)] public Color GlowColor = new Color(0.3f, 0.6f, 1.6f, 1f);
        [Range(2, 8)] public int Detail = 6;
        public float Jitter = 0.18f;
        public int Branches = 3;
        [Tooltip("Seconds between re-rolls of the bolt shape while it is visible.")] public float Refresh = 0.05f;
        [Tooltip("Seconds each strike stays visible (0 = until stopped).")] public float Duration = 0.4f;
        public float Delay;

        [Header("Shape")]
        public Vector3 StartOffset = new Vector3(0, 12, 0);
        public Vector3 EndOffset = Vector3.zero;
        [Tooltip("When set, the bolt ends at this transform (beam end, target).")] public Transform Target;
        [Tooltip("When not empty, the bolt runs from StartOffset through these local points in turn (chain lightning).")]
        public Vector3[] Chain = new Vector3[0];
        [Tooltip("Small arcs around the origin instead of one bolt.")] public bool Crackle;
        public float CrackleRadius = 1.2f;
        public float CrackleHeight = 0.6f;

        [Header("Repeats")]
        [Tooltip("Number of strikes (0 with an Interval = keeps striking until stopped).")] public int Strikes = 1;
        public float Interval = 0.25f;
        [Tooltip("Random horizontal offset of each strike (end and start move together).")] public float Scatter;
        [Tooltip("Moved to the hit point and emitted at each strike.")] public ParticleSystem StrikeBurst;
        public int BurstCount = 12;

        private readonly List<LineRenderer> _lines = new List<LineRenderer>();
        private readonly List<LineRenderer> _glows = new List<LineRenderer>();
        private int _usedGlows;
        private float _t, _strikeT, _next;
        private int _struck;
        private bool _visible;
        private Vector3 _scatter;
        private System.Random _rng;

        private void OnEnable()
        {
            _t = 0;
            _struck = 0;
            _visible = false;
            _rng = new System.Random(UnityEngine.Random.Range(1, int.MaxValue));
        }

        private void OnDisable()
        {
            foreach (var l in _lines) if (l != null) l.enabled = false;
            foreach (var l in _glows) if (l != null) l.enabled = false;
        }

        private float R() { return (float)_rng.NextDouble(); }

        private LineRenderer Line(int i) { return Pool(_lines, i, "Bolt "); }

        private LineRenderer Pool(List<LineRenderer> pool, int i, string label)
        {
            while (pool.Count <= i)
            {
                var go = new GameObject(label + pool.Count);
                go.transform.SetParent(transform, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.useWorldSpace = true;
                lr.sharedMaterial = Material;
                lr.textureMode = LineTextureMode.Stretch;
                lr.numCapVertices = 2;
                lr.alignment = LineAlignment.View;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                pool.Add(lr);
            }
            return pool[i];
        }

        private List<Vector3> Jag(Vector3 a, Vector3 b, int detail, float jitter)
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
                    next.Add(mid + perp * (R() - 0.4f) * j);
                }
                next.Add(pts[pts.Count - 1]);
                pts = next;
                j *= 0.52f;
            }
            return pts;
        }

        private Vector3 End()
        {
            if (Target != null) return Target.position;
            return transform.TransformPoint(EndOffset) + _scatter;
        }

        private void Regenerate(float fade)
        {
            int used = 0;
            _usedGlows = 0;
            if (Crackle)
            {
                var p = transform.position;
                int arcs = Mathf.Max(1, Branches);
                for (int i = 0; i < arcs; i++)
                {
                    float ang = R() * Mathf.PI * 2;
                    var a = p + new Vector3(Mathf.Cos(ang), R() * CrackleHeight, Mathf.Sin(ang)) * CrackleRadius * (0.25f + 0.75f * R());
                    var b = p + new Vector3(Mathf.Cos(ang + 1.2f + R()), R() * CrackleHeight, Mathf.Sin(ang + 1.2f + R())) * CrackleRadius * (0.25f + 0.75f * R());
                    Draw(Line(used++), Jag(a, b, Mathf.Max(2, Detail - 1), Jitter), Width, fade);
                }
            }
            else
            {
                var points = new List<Vector3> { transform.TransformPoint(StartOffset) + _scatter };
                if (Chain != null && Chain.Length > 0) foreach (var c in Chain) points.Add(transform.TransformPoint(c));
                else points.Add(End());
                for (int s = 0; s < points.Count - 1; s++)
                {
                    var a = points[s];
                    var b = points[s + 1];
                    var main = Jag(a, b, Detail, Jitter);
                    Draw(Line(used++), main, Width, fade);
                    for (int i = 0; i < Branches; i++)
                    {
                        int from = 1 + (int)(R() * (main.Count * 0.75f));
                        if (from >= main.Count - 1) continue;
                        var start = main[from];
                        var dir = (main[Mathf.Min(main.Count - 1, from + 3)] - start).normalized;
                        var side = new Vector3(R() - 0.5f, R() - 0.6f, R() - 0.5f);
                        var e = start + (dir + side).normalized * Vector3.Distance(a, b) * (0.1f + 0.2f * R());
                        Draw(Line(used++), Jag(start, e, Mathf.Max(2, Detail - 2), Jitter * 1.2f), Width * 0.45f, fade * 0.8f);
                    }
                }
            }
            for (int i = used; i < _lines.Count; i++) _lines[i].enabled = false;
            for (int i = _usedGlows; i < _glows.Count; i++) _glows[i].enabled = false;
        }

        private void Draw(LineRenderer lr, List<Vector3> pts, float width, float fade)
        {
            if (GlowWidth > 0)
            {
                var g = Pool(_glows, _usedGlows++, "Glow ");
                g.enabled = true;
                g.positionCount = pts.Count;
                g.SetPositions(pts.ToArray());
                float gw = width * GlowWidth;
                g.widthCurve = new AnimationCurve(new Keyframe(0, gw * 0.6f), new Keyframe(0.5f, gw), new Keyframe(1, gw * 0.5f));
                var gc = GlowColor * fade;
                gc.a = 1;
                g.startColor = gc;
                g.endColor = gc;
            }
            lr.enabled = true;
            lr.positionCount = pts.Count;
            lr.SetPositions(pts.ToArray());
            lr.widthCurve = new AnimationCurve(new Keyframe(0, width * 0.55f), new Keyframe(0.5f, width), new Keyframe(1, width * 0.4f));
            var c = Color * fade;
            c.a = 1;
            lr.startColor = c;
            lr.endColor = c;
        }

        private void BeginStrike()
        {
            _struck++;
            _visible = true;
            _strikeT = 0;
            _next = 0;
            _scatter = Scatter > 0 ? new Vector3(R() * 2 - 1, 0, R() * 2 - 1) * Scatter : Vector3.zero;
            if (StrikeBurst != null)
            {
                StrikeBurst.transform.position = Chain != null && Chain.Length > 0 ? transform.TransformPoint(Chain[Chain.Length - 1]) : End();
                StrikeBurst.Emit(BurstCount);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _t += dt;
            if (_t < Delay) return;
            float local = _t - Delay;
            bool more = Strikes <= 0 ? Interval > 0 : _struck < Strikes;
            if (!_visible && more && local >= _struck * Mathf.Max(0.01f, Interval)) BeginStrike();
            if (!_visible) return;
            _strikeT += dt;
            float fade = Duration > 0 ? Mathf.Clamp01(1 - (_strikeT / Duration - 0.55f) / 0.45f) : 1;
            if (Duration > 0 && _strikeT >= Duration)
            {
                _visible = false;
                foreach (var l in _lines) l.enabled = false;
                foreach (var l in _glows) l.enabled = false;
                return;
            }
            if (_strikeT >= _next)
            {
                _next = _strikeT + Refresh * (0.6f + 0.8f * R());
                Regenerate(fade);
            }
        }
    }
}
