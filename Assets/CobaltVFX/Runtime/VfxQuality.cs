// Copyright (c) 2026 Cobalt Graphics. All rights reserved.
// Cobalt VFX - tells the shaders what the render pipeline offers: heat distortion needs the scene colour (URP "Opaque Texture",
// always there in the Built-in pipeline through a grab pass), soft particles need the camera depth texture (URP "Depth Texture";
// in the Built-in pipeline call VfxQuality.EnableBuiltInDepth on your camera). Runs by itself at start-up; call Refresh() after
// you change the pipeline asset or quality level at run time.

using UnityEngine;
using UnityEngine.Rendering;

namespace Cobalt.VFX
{
    public static class VfxQuality
    {
        /// <summary>True when heat distortion draws.</summary>
        public static bool Distortion { get; private set; }
        /// <summary>True when particles fade where they meet the scene.</summary>
        public static bool SoftParticles { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void Refresh()
        {
            var pipeline = GraphicsSettings.currentRenderPipeline;
            if (pipeline == null) { Distortion = true; }                      // Built-in: grab pass
            else
            {
                Distortion = Flag(pipeline, "supportsCameraOpaqueTexture");
                SoftParticles = Flag(pipeline, "supportsCameraDepthTexture");
            }
            Apply();
        }

        /// <summary>Built-in pipeline: makes a camera render its depth texture and turns soft particles on.</summary>
        public static void EnableBuiltInDepth(Camera camera)
        {
            if (camera == null) return;
            camera.depthTextureMode |= DepthTextureMode.Depth;
            SoftParticles = true;
            Apply();
        }

        private static void Apply()
        {
            Shader.SetGlobalFloat("_CVXDistortion", Distortion ? 1f : 0f);
            Shader.SetGlobalFloat("_CVXSoft", SoftParticles ? 1f : 0f);
        }

        // read by name so this file compiles with or without the URP package
        private static bool Flag(Object pipeline, string property)
        {
            var p = pipeline.GetType().GetProperty(property);
            return p != null && p.PropertyType == typeof(bool) && (bool)p.GetValue(pipeline, null);
        }

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
        private static void EditorRefresh() { Refresh(); }
#endif
    }
}
