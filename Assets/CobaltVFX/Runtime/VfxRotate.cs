// Copyright (c) 2026 Cobalt Graphics. All rights reserved.
// Cobalt VFX - constant rotation (magic circles, orbiting parts).

using UnityEngine;

namespace Cobalt.VFX
{
    /// <summary>Rotates the transform at a constant speed (degrees per second, local axes).</summary>
    public sealed class VfxRotate : MonoBehaviour
    {
        public Vector3 DegreesPerSecond = new Vector3(0, 30, 0);
        private void Update() { transform.Rotate(DegreesPerSecond * Time.deltaTime, Space.Self); }
    }
}
