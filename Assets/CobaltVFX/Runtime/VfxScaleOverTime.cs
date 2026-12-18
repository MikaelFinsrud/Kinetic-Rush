// Copyright (c) 2026 Cobalt Graphics. All rights reserved.
// Cobalt VFX - scales a transform with a curve over time (pop-in, grow, shrink-out).

using UnityEngine;

namespace Cobalt.VFX
{
    /// <summary>Uniform scale = BaseScale x Curve(t / Duration).</summary>
    public sealed class VfxScaleOverTime : MonoBehaviour
    {
        public float BaseScale = 1f;
        public float Duration = 1f;
        public AnimationCurve Curve = AnimationCurve.EaseInOut(0, 0, 1, 1);
        private float _t;

        private void OnEnable() { _t = 0; Apply(); }
        private void Update() { _t += Time.deltaTime; Apply(); }
        private void Apply() { transform.localScale = Vector3.one * (BaseScale * Curve.Evaluate(Duration > 0 ? Mathf.Clamp01(_t / Duration) : 1)); }
    }
}
