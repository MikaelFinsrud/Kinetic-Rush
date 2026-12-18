// Copyright (c) 2026 Cobalt Graphics. All rights reserved.
// Cobalt VFX - shakes the camera it is on when effects ask for it (see VfxShake). Restores the rest pose every frame, so it
// can sit next to your own camera controller.

using UnityEngine;

namespace Cobalt.VFX
{
    /// <summary>Shakes the transform it is on (a camera) when effects ask for it. Restores the rest pose every frame.</summary>
    public sealed class VfxCameraShake : MonoBehaviour
    {
        [Tooltip("Position offset in metres at strength 1.")] public float Amplitude = 0.18f;
        [Tooltip("Rotation in degrees at strength 1.")] public float Roll = 1.2f;
        public float Frequency = 22f;
        [Tooltip("Shakes farther than this are ignored; strength falls off with distance.")] public float MaxDistance = 40f;
        private float _strength, _duration, _t, _seed;
        private Vector3 _offset, _appliedPos;
        private Quaternion _rot = Quaternion.identity, _appliedRot = Quaternion.identity;

        private void OnEnable() { VfxShake.Played += OnShake; _seed = Random.value * 100f; }
        private void OnDisable() { VfxShake.Played -= OnShake; Undo(); }

        private void OnShake(float strength, float duration, Vector3 position)
        {
            float d = Vector3.Distance(transform.position, position);
            float k = strength * Mathf.Clamp01(1 - d / Mathf.Max(0.01f, MaxDistance));
            float left = _duration > 0 ? _strength * (1 - _t / _duration) : 0;
            if (k < left) return;
            _strength = k;
            _duration = Mathf.Max(0.05f, duration);
            _t = 0;
        }

        private void Undo()
        {
            // only take the shake back if nothing else moved the camera since (a camera script that sets the pose every frame wins)
            if (transform.localPosition == _appliedPos) transform.localPosition -= _offset;
            if (transform.localRotation == _appliedRot) transform.localRotation = transform.localRotation * Quaternion.Inverse(_rot);
            _offset = Vector3.zero;
            _rot = Quaternion.identity;
        }

        private void LateUpdate()
        {
            Undo();
            if (_duration <= 0 || _t >= _duration) return;
            _t += Time.captureDeltaTime > 0 ? Time.captureDeltaTime : Time.unscaledDeltaTime;
            float k = _strength * Mathf.Pow(1 - Mathf.Clamp01(_t / _duration), 2);
            float f = Time.unscaledTime * Frequency;
            var local = new Vector3(Mathf.PerlinNoise(_seed, f) - 0.5f, Mathf.PerlinNoise(_seed + 7, f) - 0.5f, 0) * (2 * Amplitude * k);
            _offset = transform.localRotation * local;
            _rot = Quaternion.Euler(0, 0, (Mathf.PerlinNoise(_seed + 13, f) - 0.5f) * 2 * Roll * k);
            transform.localPosition += _offset;
            transform.localRotation = transform.localRotation * _rot;
            _appliedPos = transform.localPosition;
            _appliedRot = transform.localRotation;
        }
    }
}
