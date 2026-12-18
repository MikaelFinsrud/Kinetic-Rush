// Copyright (c) 2026 Cobalt Graphics. All rights reserved.
// Cobalt VFX - a body (meteor, falling rock, drop) that falls from an offset onto this transform's position after a delay, then
// spawns an impact effect and lets its trail particles finish.

using UnityEngine;

namespace Cobalt.VFX
{
    /// <summary>Drops a child body onto this point and spawns an impact.</summary>
    public sealed class VfxFall : MonoBehaviour
    {
        [Tooltip("The falling part (a child holding the trail particles); starts inactive.")] public Transform Body;
        [Tooltip("Where the body starts, relative to the landing point (world axes).")] public Vector3 From = new Vector3(-3, 12, 2);
        public float Delay;
        public float Duration = 0.6f;
        public GameObject ImpactPrefab;
        private Vector3 _land;
        private float _t;
        private bool _started, _landed;

        private void Start()
        {
            _land = transform.position;
            if (Body != null) Body.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (_landed || Body == null) return;
            _t += Time.deltaTime;
            if (_t < Delay) return;
            float u = Mathf.Clamp01((_t - Delay) / Mathf.Max(0.01f, Duration));
            var p = Vector3.Lerp(_land + From, _land, u);
            if (!_started)
            {
                Body.position = p;
                Body.rotation = Quaternion.LookRotation(-From);
                Body.gameObject.SetActive(true);
                _started = true;
                return;
            }
            Body.position = p;
            if (u < 1) return;
            _landed = true;
            if (ImpactPrefab != null) Instantiate(ImpactPrefab, _land, Quaternion.identity);
            foreach (var ps in Body.GetComponentsInChildren<ParticleSystem>())
            {
                var em = ps.emission;
                em.enabled = false;
            }
            foreach (var l in Body.GetComponentsInChildren<Light>()) l.enabled = false;
            foreach (var r in Body.GetComponentsInChildren<MeshRenderer>()) r.enabled = false;
        }
    }
}
