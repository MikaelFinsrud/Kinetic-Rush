// Copyright (c) 2026 Cobalt Graphics. All rights reserved.
// Cobalt VFX - drives a light's intensity with a curve (flash, glow) and optional flicker.

using UnityEngine;

namespace Cobalt.VFX
{
    /// <summary>Animates a light: Peak x Curve(t / Duration), plus flicker.</summary>
    [RequireComponent(typeof(Light))]
    public sealed class VfxLightPulse : MonoBehaviour
    {
        public float Peak = 6f;
        public float Duration = 0.5f;
        public AnimationCurve Curve = AnimationCurve.EaseInOut(0, 1, 1, 0);
        [Range(0, 1)] public float Flicker = 0f;
        public bool Loop;
        private Light _light;
        private float _t;
        private float _seed;

        private void Awake() { _light = GetComponent<Light>(); _seed = Random.value * 100f; }

        private void OnEnable() { _t = 0; }

        private float _fade = -1, _fadeT;

        /// <summary>Fades the light out over a time (used when a loop is stopped).</summary>
        public void FadeOut(float seconds) { _fade = Mathf.Max(0.01f, seconds); _fadeT = 0; }

        private void Update()
        {
            _t += Time.deltaTime;
            if (_fade > 0) { _fadeT += Time.deltaTime; if (_fadeT >= _fade) { _light.intensity = 0; enabled = false; return; } }
            float u = Duration > 0 ? _t / Duration : 1;
            if (Loop) u = Mathf.Repeat(u, 1);
            float k = Curve.Evaluate(Mathf.Clamp01(u));
            float f = 1 - Flicker + Flicker * Mathf.PerlinNoise(_seed, _t * 18f) * 2f;
            float fadeK = _fade > 0 ? 1 - _fadeT / _fade : 1;
            _light.intensity = Mathf.Max(0, Peak * k * f * fadeK);
        }
    }
}
