// Copyright (c) 2026 Cobalt Graphics. All rights reserved.
// Cobalt VFX - demo browser: plays every effect of a pack where it belongs (projectiles from the caster to the target, beams,
// loops for a few seconds, one-shots at the target or the caster), shows its name and category, and steps with the arrow keys
// (Space replays, Tab toggles autoplay, Up/Down switch the colour variant). Autoplay walks through the whole list.

using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Cobalt.VFX
{
    /// <summary>A named list of effects (one colour variant of a pack).</summary>
    [System.Serializable]
    public sealed class VfxEffectSet
    {
        public string Name = "Default";
        public List<GameObject> Effects = new List<GameObject>();
    }

    /// <summary>Plays the effects of a pack one by one.</summary>
    public sealed class VfxBrowser : MonoBehaviour
    {
        public List<VfxEffectSet> Sets = new List<VfxEffectSet>();
        public int Set;
        public Transform Caster, CastPoint, Target, TargetChest, Center;
        public bool AutoPlay = true;
        public float Gap = 0.5f;
        [Tooltip("Let the effects' lights cast shadows in this demo (see VfxEffect.LightShadowMode).")] public bool EffectLightShadows;
        public int Index;
        public Text Title, Subtitle;
        /// <summary>Optional: shows the spell icon of the current effect.</summary>
        public Image Icon;
        /// <summary>Raised when an effect starts (index, prefab).</summary>
        public System.Action<int, GameObject> Played;
        private Coroutine _run;
        private readonly List<VfxEffect> _live = new List<VfxEffect>();
        private static readonly List<GameObject> Empty = new List<GameObject>();

        /// <summary>The effects of the current variant.</summary>
        public List<GameObject> Effects { get { return Sets.Count == 0 ? Empty : Sets[Mathf.Clamp(Set, 0, Sets.Count - 1)].Effects; } }

        private void Awake() { VfxEffect.LightShadowMode = EffectLightShadows ? LightShadows.Soft : LightShadows.None; }

        private void Start() { if (AutoPlay) _run = StartCoroutine(Auto()); else PlayCurrent(); }

        /// <summary>Starts again from the first effect of the current variant (autoplay).</summary>
        public void Restart()
        {
            StopAllCoroutines();
            Index = 0;
            AutoPlay = true;
            _run = StartCoroutine(Auto());
        }

        private IEnumerator Auto()
        {
            while (true)
            {
                float t = PlayCurrent();
                yield return new WaitForSeconds(t + Gap);
                Index = (Index + 1) % Mathf.Max(1, Effects.Count);
            }
        }

        private void Update()
        {
            bool next = false, prev = false, replay = false, toggle = false, up = false, down = false;
#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null)
            {
                next = kb.rightArrowKey.wasPressedThisFrame;
                prev = kb.leftArrowKey.wasPressedThisFrame;
                replay = kb.spaceKey.wasPressedThisFrame;
                toggle = kb.tabKey.wasPressedThisFrame;
                up = kb.upArrowKey.wasPressedThisFrame;
                down = kb.downArrowKey.wasPressedThisFrame;
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            next = Input.GetKeyDown(KeyCode.RightArrow);
            prev = Input.GetKeyDown(KeyCode.LeftArrow);
            replay = Input.GetKeyDown(KeyCode.Space);
            toggle = Input.GetKeyDown(KeyCode.Tab);
            up = Input.GetKeyDown(KeyCode.UpArrow);
            down = Input.GetKeyDown(KeyCode.DownArrow);
#endif
            if ((up || down) && Sets.Count > 1)
            {
                Set = (Set + (up ? Sets.Count - 1 : 1)) % Sets.Count;
                replay = true;
            }
            if (toggle)
            {
                AutoPlay = !AutoPlay;
                if (_run != null) StopCoroutine(_run);
                _run = AutoPlay ? StartCoroutine(Auto()) : null;
            }
            if ((next || prev || replay) && Effects.Count > 0)
            {
                if (_run != null) { StopCoroutine(_run); _run = null; AutoPlay = false; }
                if (next) Index = (Index + 1) % Effects.Count;
                if (prev) Index = (Index - 1 + Effects.Count) % Effects.Count;
                PlayCurrent();
            }
        }

        private Vector3 Where(VfxPlacement p)
        {
            switch (p)
            {
                case VfxPlacement.Caster: return Caster.position;
                case VfxPlacement.CastPoint: return CastPoint.position;
                case VfxPlacement.Center: return Center.position;
                case VfxPlacement.TargetChest: return TargetChest.position;
                default: return Target.position;
            }
        }

        /// <summary>Plays the current effect; returns how long it takes (seconds).</summary>
        public float PlayCurrent()
        {
            foreach (var l in _live) if (l != null) l.Stop();
            _live.Clear();
            if (Effects.Count == 0) return 1;
            Index = Mathf.Clamp(Index, 0, Effects.Count - 1);
            var prefab = Effects[Index];
            var fx = prefab.GetComponent<VfxEffect>();
            var kind = fx != null ? fx.Kind : VfxKind.OneShot;
            var place = fx != null ? fx.Placement : VfxPlacement.Target;
            if (Title != null) Title.text = fx != null ? fx.DisplayName : prefab.name;
            if (Icon != null)
            {
                Icon.sprite = fx != null ? fx.Icon : null;
                Icon.enabled = Icon.sprite != null;
            }
            string variant = Sets.Count > 1 ? "   ·   " + Sets[Set].Name : "";
            if (Subtitle != null) Subtitle.text = (fx != null ? fx.Category : "") + variant + "   ·   " + (Index + 1) + " / " + Effects.Count;
            Played?.Invoke(Index, prefab);
            switch (kind)
            {
                case VfxKind.Projectile:
                {
                    var p = VfxProjectile.Launch(prefab, CastPoint.position, TargetChest.position);
                    return Vector3.Distance(CastPoint.position, TargetChest.position) / Mathf.Max(0.1f, p.Speed) + 2.2f;
                }
                case VfxKind.Beam:
                {
                    var go = Instantiate(prefab, CastPoint.position, Quaternion.LookRotation(TargetChest.position - CastPoint.position));
                    foreach (var b in go.GetComponentsInChildren<VfxBeam>()) b.SetTarget(TargetChest.position);
                    var e = go.GetComponent<VfxEffect>();
                    _live.Add(e);
                    StartCoroutine(StopLater(e, fx.DemoSeconds));
                    return fx.DemoSeconds + 1f;
                }
                case VfxKind.Loop:
                {
                    var pos = Where(place);
                    var rot = place == VfxPlacement.CastPoint ? Quaternion.LookRotation(TargetChest.position - pos) : Quaternion.identity;
                    var go = Instantiate(prefab, pos, rot);
                    var e = go.GetComponent<VfxEffect>();
                    _live.Add(e);
                    StartCoroutine(StopLater(e, fx.DemoSeconds));
                    return fx.DemoSeconds + 1.2f;
                }
                default:
                {
                    var pos = Where(place);
                    var rot = place == VfxPlacement.CastPoint || place == VfxPlacement.Caster
                        ? Quaternion.LookRotation(new Vector3(TargetChest.position.x - pos.x, 0, TargetChest.position.z - pos.z))
                        : Quaternion.identity;
                    Instantiate(prefab, pos, rot);
                    return fx != null ? Mathf.Max(1.6f, fx.DemoSeconds) : 2f;
                }
            }
        }

        private IEnumerator StopLater(VfxEffect e, float seconds)
        {
            yield return new WaitForSeconds(seconds);
            if (e != null) e.Stop();
        }
    }
}
