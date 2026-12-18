// Copyright (c) 2026 Cobalt Graphics. All rights reserved.
// Cobalt VFX - destroys an effect instance after a time, or as soon as all its particle systems have finished.

using UnityEngine;

namespace Cobalt.VFX
{
    /// <summary>Destroys the effect when it is done.</summary>
    public sealed class VfxLifetime : MonoBehaviour
    {
        [Tooltip("Hard limit in seconds (0 = only wait for the particle systems).")] public float Seconds = 0f;
        private ParticleSystem[] _systems;
        private float _age;

        private void Awake() { _systems = GetComponentsInChildren<ParticleSystem>(true); }

        /// <summary>Starts counting again with a new limit.</summary>
        public void Restart(float seconds) { Seconds = seconds; _age = 0; enabled = true; }

        private void Update()
        {
            _age += Time.deltaTime;
            if (Seconds > 0 && _age >= Seconds) { Destroy(gameObject); return; }
            if (_age < 0.25f) return;
            foreach (var ps in _systems) if (ps != null && ps.IsAlive(false)) return;
            if (Seconds <= 0 || _age >= Seconds) Destroy(gameObject);
        }
    }
}
