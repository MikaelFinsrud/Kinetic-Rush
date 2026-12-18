// Copyright (c) 2026 Cobalt Graphics. All rights reserved.
// Cobalt VFX - moves a projectile effect along an arc to a target, spawns the impact effect on arrival and lets the trail particles
// finish naturally (they are detached and stop emitting instead of vanishing).

using UnityEngine;

namespace Cobalt.VFX
{
    /// <summary>A projectile effect flying to a point.</summary>
    public sealed class VfxProjectile : MonoBehaviour
    {
        public float Speed = 9f;
        [Tooltip("Arc height as a fraction of the distance.")] public float Arc = 0.12f;
        public GameObject ImpactPrefab;
        [Tooltip("Small sideways wobble for a living, thrown feel.")] public float Wobble = 0.08f;
        private Vector3 _from, _to;
        private float _t, _duration;
        private bool _flying;

        /// <summary>Spawns a projectile prefab at a point and launches it.</summary>
        public static VfxProjectile Launch(GameObject prefab, Vector3 from, Vector3 to)
        {
            var go = Instantiate(prefab, from, Quaternion.LookRotation(to - from));
            var p = go.GetComponent<VfxProjectile>();
            p.Fire(from, to);
            return p;
        }

        public void Fire(Vector3 from, Vector3 to)
        {
            _from = from;
            _to = to;
            _t = 0;
            _duration = Mathf.Max(0.05f, Vector3.Distance(from, to) / Mathf.Max(0.01f, Speed));
            _flying = true;
            transform.position = from;
        }

        private void Update()
        {
            if (!_flying) return;
            _t += Time.deltaTime / _duration;
            float u = Mathf.Clamp01(_t);
            var p = Vector3.Lerp(_from, _to, u);
            float d = Vector3.Distance(_from, _to);
            p.y += Mathf.Sin(u * Mathf.PI) * Arc * d;
            var side = Vector3.Cross(Vector3.up, (_to - _from).normalized);
            p += side * Mathf.Sin(u * Mathf.PI * 3) * Wobble * (1 - u);
            if ((p - transform.position).sqrMagnitude > 1e-6f) transform.rotation = Quaternion.LookRotation(p - transform.position);
            transform.position = p;
            if (u >= 1) Arrive();
        }

        private void Arrive()
        {
            _flying = false;
            if (ImpactPrefab != null) Instantiate(ImpactPrefab, _to, Quaternion.identity);
            foreach (var ps in GetComponentsInChildren<ParticleSystem>())
            {
                var em = ps.emission;
                em.enabled = false;
            }
            foreach (var l in GetComponentsInChildren<Light>()) l.enabled = false;
            foreach (var r in GetComponentsInChildren<MeshRenderer>()) r.enabled = false;
            var life = gameObject.AddComponent<VfxLifetime>();
            life.Seconds = 3f;
            enabled = false;
        }
    }
}
