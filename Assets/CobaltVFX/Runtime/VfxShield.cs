// Copyright (c) 2026 Cobalt Graphics. All rights reserved.
// Cobalt VFX - energy shield lifecycle: dissolves in with a small overshoot, holds, flashes on Hit(), dissolves out.

using UnityEngine;

namespace Cobalt.VFX
{
    /// <summary>Drives the "Cobalt VFX/Shield" material of a bubble mesh.</summary>
    public sealed class VfxShield : MonoBehaviour
    {
        public Renderer Bubble;
        public float AppearSeconds = 0.45f;
        public float HoldSeconds = 2.5f;
        public float VanishSeconds = 0.6f;
        public float Radius = 1.4f;
        private Material _mat;
        private float _t, _hit;
        private static readonly int DissolveId = Shader.PropertyToID("_Dissolve");
        private static readonly int HitId = Shader.PropertyToID("_Hit");

        private void Awake()
        {
            if (Bubble != null) _mat = Bubble.material;
        }

        /// <summary>A flash and a small squash, e.g. when a projectile strikes the shield.</summary>
        public void Hit() { _hit = 1f; }

        private void Update()
        {
            _t += Time.deltaTime;
            _hit = Mathf.Max(0, _hit - Time.deltaTime * 3f);
            float total = AppearSeconds + HoldSeconds + VanishSeconds;
            float dissolve, scale;
            if (_t < AppearSeconds)
            {
                float u = _t / AppearSeconds;
                dissolve = 1 - u;
                scale = 1 + Mathf.Sin(u * Mathf.PI) * 0.12f;
                scale *= Mathf.Lerp(0.6f, 1f, Mathf.SmoothStep(0, 1, u));
            }
            else if (_t < AppearSeconds + HoldSeconds) { dissolve = 0; scale = 1; }
            else
            {
                float u = Mathf.Clamp01((_t - AppearSeconds - HoldSeconds) / VanishSeconds);
                dissolve = u;
                scale = 1 + u * 0.08f;
            }
            scale *= 1 - _hit * 0.06f;
            if (Bubble != null) Bubble.transform.localScale = Vector3.one * (Radius * 2 * scale);
            if (_mat != null)
            {
                _mat.SetFloat(DissolveId, dissolve);
                _mat.SetFloat(HitId, _hit);
            }
            if (_t > total + 0.2f) Destroy(gameObject);
        }

        private void OnDestroy() { if (_mat != null) Destroy(_mat); }
    }
}
