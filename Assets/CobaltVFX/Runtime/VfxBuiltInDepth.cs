// Copyright (c) 2026 Cobalt Graphics. All rights reserved.
// Cobalt VFX - Built-in render pipeline only: put this on your camera to get soft particles (the effects fade where they meet
// the scene). It makes the camera render a depth texture. Not needed in URP (enable "Depth Texture" on the pipeline asset).

using UnityEngine;

namespace Cobalt.VFX
{
    [RequireComponent(typeof(Camera))]
    public sealed class VfxBuiltInDepth : MonoBehaviour
    {
        private void OnEnable() { VfxQuality.EnableBuiltInDepth(GetComponent<Camera>()); }
    }
}
