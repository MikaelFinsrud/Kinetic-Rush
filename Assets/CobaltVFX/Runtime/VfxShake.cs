// Copyright (c) 2026 Cobalt Graphics. All rights reserved.
// Cobalt VFX - camera shake. Effects raise VfxShake.Play (an explosion, a meteor landing); VfxCameraShake on a camera listens and
// shakes it. Use the component as it is, or subscribe to VfxShake.Played and feed your own camera system (e.g. Cinemachine impulse).

using UnityEngine;

namespace Cobalt.VFX
{
    /// <summary>The shake signal effects send.</summary>
    public static class VfxShake
    {
        /// <summary>Raised for every shake: strength (0..1 and above), duration in seconds, world position.</summary>
        public static event System.Action<float, float, Vector3> Played;

        public static void Play(float strength, float duration, Vector3 position)
        {
            if (strength > 0) Played?.Invoke(strength, duration, position);
        }
    }
}
