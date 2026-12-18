// Copyright (c) 2026 Cobalt Graphics. All rights reserved.
// Cobalt VFX - a beam from this transform to a target point: a textured line (scrolling, wobbling), an impact point that follows
// the end, and particles spread along the beam. Call SetTarget(), or assign Target.

using UnityEngine;

namespace Cobalt.VFX
{
    /// <summary>A continuous beam to a target.</summary>
    public sealed class VfxBeam : MonoBehaviour
    {
        public Transform Target;
        public Vector3 TargetPoint = new Vector3(0, 0, 6);
        public LineRenderer Line;
        [Tooltip("Placed at the end of the beam every frame (impact glow, sparks).")] public Transform EndPoint;
        [Tooltip("Particle systems spread along the beam (box shape stretched to the length).")] public ParticleSystem[] AlongBeam = new ParticleSystem[0];
        public float Width = 0.35f;
        public float Wobble = 0.06f;
        public int Segments = 24;
        public float ScrollSpeed = -3f;
        public float GrowSeconds = 0.15f;
        private float _t;
        private Material _mat;

        public void SetTarget(Vector3 worldPoint) { Target = null; TargetPoint = worldPoint; }

        private void OnEnable()
        {
            _t = 0;
            if (Line != null) { _mat = Line.material; Line.enabled = true; }
        }

        private void LateUpdate()
        {
            _t += Time.deltaTime;
            var a = transform.position;
            var b = Target != null ? Target.position : TargetPoint;
            float grow = GrowSeconds > 0 ? Mathf.Clamp01(_t / GrowSeconds) : 1;
            var end = Vector3.Lerp(a, b, grow);
            if (Line != null)
            {
                Line.positionCount = Segments + 1;
                var dir = (end - a);
                var side = Vector3.Cross(dir.normalized, Vector3.up);
                if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
                side.Normalize();
                var up = Vector3.Cross(side, dir.normalized);
                for (int i = 0; i <= Segments; i++)
                {
                    float u = i / (float)Segments;
                    float env = Mathf.Sin(u * Mathf.PI);
                    var p = a + dir * u + (side * Mathf.Sin(u * 17 + _t * 23) + up * Mathf.Cos(u * 13 - _t * 19)) * Wobble * env;
                    Line.SetPosition(i, p);
                }
                Line.widthMultiplier = Width * (0.85f + 0.15f * Mathf.Sin(_t * 40));
                if (_mat != null) _mat.mainTextureOffset = new Vector2(_t * ScrollSpeed, 0);
            }
            if (EndPoint != null) EndPoint.position = end;
            float len = Vector3.Distance(a, end);
            var mid = (a + end) * 0.5f;
            foreach (var ps in AlongBeam)
            {
                if (ps == null) continue;
                ps.transform.position = mid;
                ps.transform.rotation = Quaternion.LookRotation(end - a + Vector3.forward * 1e-4f);
                var sh = ps.shape;
                sh.scale = new Vector3(sh.scale.x, sh.scale.y, Mathf.Max(0.01f, len));
            }
        }

        private void OnDestroy() { if (_mat != null) Destroy(_mat); }
    }
}
