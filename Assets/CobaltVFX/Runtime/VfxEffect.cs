// Copyright (c) 2026 Cobalt Graphics. All rights reserved.
// Cobalt VFX - effect metadata and sound: every prefab carries one. It plays the effect's one-shot sound when it starts and keeps
// a looping sound while it lives; the demo browser reads Placement and Kind to know where and how to play it.

using UnityEngine;

namespace Cobalt.VFX
{
    /// <summary>Where an effect is meant to be played.</summary>
    public enum VfxPlacement { Target, TargetChest, Caster, CastPoint, Center }

    /// <summary>How an effect behaves.</summary>
    public enum VfxKind { OneShot, Loop, Projectile, Beam }

    /// <summary>Effect metadata and sound.</summary>
    [DisallowMultipleComponent]
    public sealed class VfxEffect : MonoBehaviour
    {
        public string DisplayName = "Effect";
        public string Category = "Misc";
        public VfxPlacement Placement = VfxPlacement.Target;
        public VfxKind Kind = VfxKind.OneShot;
        [Tooltip("For loops: how long the demo browser keeps it alive before stopping it.")] public float DemoSeconds = 3f;
        [Tooltip("Spell icon of this effect in the colour of this variant: for hotbars, tooltips and menus.")] public Sprite Icon;
        public AudioClip Sound;
        public AudioClip LoopSound;
        [Range(0, 1)] public float Volume = 0.8f;
        [Range(0, 1)] public float SpatialBlend = 0.5f;
        [Tooltip("Camera shake this effect asks for (0 = none); see VfxShake.")] public float Shake;
        public float ShakeDelay;
        public float ShakeDuration = 0.45f;
        [Tooltip("Scene dressing (an ambient fire): demo tools leave it alone.")] public bool Dressing;

        /// <summary>Shadows cast by the lights of every effect that starts from now on (None by default: shadow-casting point
        /// lights are expensive). The demo scenes turn it on.</summary>
        public static LightShadows LightShadowMode = LightShadows.None;
        private AudioSource _loop;

        /// <summary>Raised when an effect starts a sound (effect, clip, looping, volume). Hook it to route sounds to your own audio
        /// system (FMOD, Wwise, a mixer) or to log them.</summary>
        public static event System.Action<VfxEffect, AudioClip, bool, float> SoundStarted;
        /// <summary>Raised when an effect's looping sound stops.</summary>
        public static event System.Action<VfxEffect, AudioClip> LoopStopped;

        private void Start()
        {
            if (LightShadowMode != LightShadows.None)
                foreach (var l in GetComponentsInChildren<Light>(true)) if (l.range >= 3f) l.shadows = LightShadowMode;
            if (Shake > 0) { if (ShakeDelay > 0) Invoke(nameof(DoShake), ShakeDelay); else DoShake(); }
            if (Sound != null) SoundStarted?.Invoke(this, Sound, false, Volume);
            if (LoopSound != null) SoundStarted?.Invoke(this, LoopSound, true, Volume * 0.8f);
            if (Sound != null)
            {
                var src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = SpatialBlend;
                src.volume = Volume;
                src.PlayOneShot(Sound);
            }
            if (LoopSound != null)
            {
                _loop = gameObject.AddComponent<AudioSource>();
                _loop.clip = LoopSound;
                _loop.loop = true;
                _loop.spatialBlend = SpatialBlend;
                _loop.volume = Volume * 0.8f;
                _loop.Play();
            }
        }

        /// <summary>Stops emitting (loops and beams), fades the loop sound and lets the remaining particles finish.</summary>
        public void Stop()
        {
            foreach (var ps in GetComponentsInChildren<ParticleSystem>())
            {
                ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
                if (ps.main.startLifetime.constantMax > 60f) ps.Clear(false); // persistent decals and circles
            }
            foreach (var b in GetComponentsInChildren<VfxBeam>()) b.enabled = false;
            foreach (var l in GetComponentsInChildren<VfxLightning>()) l.enabled = false;
            foreach (var bolt in GetComponentsInChildren<VfxBolt>()) bolt.enabled = false;
            foreach (var lr in GetComponentsInChildren<LineRenderer>()) lr.enabled = false;
            foreach (var lp in GetComponentsInChildren<VfxLightPulse>()) lp.FadeOut(0.3f);
            foreach (var mr in GetComponentsInChildren<MeshRenderer>()) mr.enabled = false;
            foreach (var tr in GetComponentsInChildren<TrailRenderer>()) tr.emitting = false;
            StopLoop();
            var life = GetComponent<VfxLifetime>();
            if (life == null) life = gameObject.AddComponent<VfxLifetime>();
            life.Restart(4f);
        }

        private void DoShake() { VfxShake.Play(Shake, ShakeDuration, transform.position); }

        private void StopLoop()
        {
            if (_loop == null) return;
            _loop.Stop();
            LoopStopped?.Invoke(this, _loop.clip);
            _loop = null;
        }

        private void OnDestroy() { StopLoop(); }
    }
}
