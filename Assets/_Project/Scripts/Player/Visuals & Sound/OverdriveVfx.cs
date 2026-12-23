using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(200)]
[RequireComponent(typeof(PlayerPushPullVisualSound))]
[DisallowMultipleComponent]
public sealed class OverdriveVfx : MonoBehaviour
{
    [SerializeField] private KeyCode _toggleKey = KeyCode.Q;
    [Header("Overdrive audio")]
    [SerializeField] private OverdriveSound _activation = new OverdriveSound(0.45f);
    [SerializeField] private OverdriveSound _electricityLoop = new OverdriveSound(0.08f);
    [SerializeField] private OverdriveSound _pushSpark = new OverdriveSound(0.16f);
    [SerializeField] private OverdriveSound _pullSpark = new OverdriveSound(0.16f);
    [Header("Rendering")]
    [SerializeField] private Shader _lightningShader;
    [SerializeField] private Camera _worldCamera;
    [SerializeField] private Camera _handsCamera;
    [Header("Electricity")]
    [SerializeField] private Color _idle = new Color(1f, 0.79f, 0.015f);
    [SerializeField] private Color _push = new Color(1f, 0.035f, 0.012f);
    [SerializeField] private Color _pull = new Color(0.015f, 0.24f, 1f);
    [SerializeField, Range(5f, 60f)] private float _refreshHz = 24f;
    [SerializeField, Range(0f, 0.35f)] private float _roughness = 0.15f;
    [Header("Hands and arms")]
    [SerializeField, Range(1, k_MaxArcs)] private int _arcsPerHand = 5;
    [SerializeField, Range(0, k_MaxArcs)] private int _arcsPerArm = 5;
    [SerializeField, Range(0.2f, 1.5f)] private float _armArcScale = 0.85f;
    [SerializeField, Min(0.001f)] private float _arcWidth = 0.019f;
    [SerializeField, Min(0f)] private float _arcReach = 0.115f;
    [SerializeField, Range(0f, 0.95f)] private float _lengthVariation = 0.76f;
    [SerializeField, Range(0f, 0.95f)] private float _widthVariation = 0.72f;
    [Tooltip("Clearance after the first segment. Zap roots always touch the glove.")]
    [SerializeField, Range(0f, 0.05f)] private float _gloveClearance = 0.008f;
    [SerializeField, Range(0f, 1f)] private float _branchWidth = 0.55f;
    [Header("Hand glow")]
    [SerializeField, Min(0f)] private float _glowIntensity = 0.12f;
    [SerializeField, Min(0.05f)] private float _glowRange = 0.38f;
    [SerializeField, Range(0f, 0.5f)] private float _glowFlicker = 0.12f;
    [Header("Catch (seconds and camera-local metres)")]
    [SerializeField] private Vector3 _raisedWrist = new Vector3(0.065f, 0.065f, 0.60f);
    [SerializeField, Range(0f, 0.16f)] private float _inwardSweep = 0.095f;
    [SerializeField, Range(0f, 24f)] private float _fingerSpread = 12f;
    [SerializeField, Range(0f, 1.35f)] private float _fingerCurl = 1f;
    [SerializeField, Min(0.05f)] private float _reachTime = 0.22f;
    [SerializeField, Min(0.05f)] private float _strikeTime = 0.14f;
    [SerializeField, Min(0f)] private float _gripHold = 0.065f;
    [SerializeField, Min(0.05f)] private float _returnTime = 0.21f;
    [SerializeField, Min(0.1f)] private float _skyHeight = 4f;
    [SerializeField, Min(0.001f)] private float _strikeWidth = 0.085f;
    [SerializeField, Range(0f, 1f)] private float _armBoltScale = 0.65f;
    [Header("Strike impact (unscaled seconds, zero disables)")]
    [SerializeField, Range(0f, 0.25f)] private float _freezeDuration = 0.045f;
    [SerializeField, Range(0f, 0.5f)] private float _blinkDuration = 0.115f;
    [SerializeField, Range(0f, 1f)] private float _blinkOpacity = 0.24f;
    [SerializeField] private Color _blinkColor = new Color(1f, 0.94f, 0.68f);
    [Header("Push and pull")]
    [SerializeField, Min(0.001f)] private float _boltWidth = 0.062f;
    [SerializeField, Min(0.01f)] private float _travelTime = 0.085f;
    [SerializeField, Min(0f)] private float _minimumHold = 0.11f;

    private const int k_MaxArcs = 8;
    private PlayerPushPullVisualSound _feedback;
    private OverdriveReach _reach;
    private Material _material;
    private readonly OverdriveBolt[] _arcs = new OverdriveBolt[k_MaxArcs * 4];
    private OverdriveGlove _leftGlove, _rightGlove;
    private Light _leftGlow, _rightGlow;
    private OverdriveSurface _surface;
    private SkinnedMeshRenderer _skin;
    private Mesh _poseMesh;
    private List<Vector3> _vertices;
    private OverdriveBolt _sky, _palmStrike, _armStrike, _link, _fork;
    private Image _blink;
    private float _impactAt, _previousScale;
    private bool _impacted, _freezing;
    private float _activatedAt;
    public bool IsActive { get; private set; }

    private void Awake()
    {
        _feedback = GetComponent<PlayerPushPullVisualSound>();
        _activation.Initialize(gameObject);
        _electricityLoop.Initialize(gameObject, true);
        _pushSpark.Initialize(gameObject);
        _pullSpark.Initialize(gameObject);
        _reach = new OverdriveReach(transform, _feedback.RightHand.Knuckle);
        _skin = GetComponentInChildren<SkinnedMeshRenderer>();
        _poseMesh = new Mesh();
        _poseMesh.MarkDynamic();
        _vertices = new List<Vector3>(_skin.sharedMesh.vertexCount);
        _skin.BakeMesh(_poseMesh, true);
        _surface = new OverdriveSurface(_poseMesh);
        UpdateSurface();
        _leftGlove = new OverdriveGlove(_feedback.LeftHand.Knuckle, _surface.Vertices, transform, false);
        _rightGlove = new OverdriveGlove(_feedback.RightHand.Knuckle, _surface.Vertices, transform, true);
        _material = new Material(_lightningShader);
        int layer = PlayerPushPullVisualSound.HandLayer;
        _leftGlow = CreateGlow("Left hand glow", layer);
        _rightGlow = CreateGlow("Right hand glow", layer);
        for (int i = 0; i < _arcs.Length; i++)
            _arcs[i] = new OverdriveBolt(transform, _material, "Glove arc", layer, 8, i + 1);
        _sky = new OverdriveBolt(transform, _material, "Sky strike", layer, 128, 101);
        _palmStrike = new OverdriveBolt(transform, _material, "Palm strike", layer, 16, 104);
        _armStrike = new OverdriveBolt(transform, _material, "Elbow strike", layer, 32, 105);
        _link = new OverdriveBolt(transform, _material, "Power bolt", 0, 64, 102);
        _fork = new OverdriveBolt(transform, _material, "Power fork", 0, 16, 103);
        CreateBlink();
    }

    private Light CreateGlow(string name, int layer)
    {
        var go = new GameObject(name) { layer = layer };
        go.transform.SetParent(transform, false);
        Light glow = go.AddComponent<Light>();
        glow.enabled = false;
        glow.type = LightType.Point;
        glow.shadows = LightShadows.None;
        glow.cullingMask = 1 << layer;
        return glow;
    }

    private void UpdateGlow(Light glow, PushPullHand hand, Color tint, float phase)
    {
        glow.enabled = hand.Visible && _glowIntensity > 0f;
        if (!glow.enabled) return;

        // Light the camera-facing surface even when the wrist turns over.
        Vector3 palm = Vector3.Lerp(hand.Knuckle.parent.parent.position, hand.Knuckle.position, 0.8f);
        glow.transform.position = Vector3.MoveTowards(palm, transform.position, 0.16f);
        glow.color = tint;
        glow.range = _glowRange;
        float pulse = 0.65f * Mathf.Sin(phase) + 0.35f * Mathf.Sin(phase * 2.37f);
        glow.intensity = _glowIntensity * (1f + _glowFlicker * pulse);
    }

    private void CreateBlink()
    {
        var canvas = new GameObject("Overdrive blink", typeof(Canvas)).GetComponent<Canvas>();
        canvas.transform.SetParent(transform, false);
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        _blink = new GameObject("Flash", typeof(Image)).GetComponent<Image>();
        _blink.rectTransform.SetParent(canvas.transform, false);
        _blink.rectTransform.anchorMin = Vector2.zero;
        _blink.rectTransform.anchorMax = Vector2.one;
        _blink.rectTransform.sizeDelta = Vector2.zero;
        _blink.raycastTarget = false;
        _blink.enabled = false;
    }

    private void UpdateImpact()
    {
        float elapsed = Time.unscaledTime - _impactAt;
        if (_freezing && elapsed >= _freezeDuration) EndFreeze();
        if (elapsed >= _blinkDuration || _blinkOpacity <= 0f)
        {
            _blink.enabled = false;
            return;
        }

        float fade = 1f - elapsed / _blinkDuration;
        Color tint = _blinkColor;
        tint.a *= _blinkOpacity * fade * fade;
        _blink.color = tint;
        _blink.enabled = true;
    }

    private void EndFreeze()
    {
        if (_freezing && Time.timeScale == 0f) Time.timeScale = _previousScale;
        _freezing = false;
    }

    private void Update()
    {
        if (IsActive) _electricityLoop.ApplyMix();
        _reach.Restore();
        if (_impacted && (_freezing || _blink.enabled)) UpdateImpact();
        if ((Time.timeScale > 0f || _freezing) && Input.GetKeyDown(_toggleKey))
            SetActive(!IsActive);
    }

    public void SetActive(bool active)
    {
        if (IsActive == active) return;
        IsActive = active;
        if (active)
        {
            _activatedAt = Time.time;
            _electricityLoop.Play();
            _impacted = false;
            return;
        }

        _electricityLoop.Stop();
        _activation.Stop();
        _pushSpark.Stop();
        _pullSpark.Stop();
        _reach.Restore();
        EndFreeze();
        _blink.enabled = false;
        _leftGlow.enabled = false;
        _rightGlow.enabled = false;
        _sky.Hide();
        _palmStrike.Hide();
        _armStrike.Hide();
        _link.Hide();
        _fork.Hide();
        for (int i = 0; i < _arcs.Length; i++) _arcs[i].Hide();
    }

    private void PlaySpark(bool pull)
    {
        if (IsActive) (pull ? _pullSpark : _pushSpark).Play();
    }

    private void OnEnable() => _feedback.ImpulsePlayed += PlaySpark;

    private void OnDisable()
    {
        _feedback.ImpulsePlayed -= PlaySpark;
        SetActive(false);
    }
    private void OnDestroy()
    {
        Destroy(_material);
        Destroy(_poseMesh);
    }

    private void UpdateSurface()
    {
        _poseMesh.GetVertices(_vertices);
        _surface.Sample(_vertices, _skin.transform.localToWorldMatrix);
    }

    private void LateUpdate()
    {
        if (!IsActive) return;
        if (!_feedback.isActiveAndEnabled)
        {
            SetActive(false);
            return;
        }

        float age = Time.time - _activatedAt;
        int tick = Mathf.FloorToInt(age * _refreshHz);
        PushPullHand left = _feedback.LeftHand;
        PushPullHand right = _feedback.RightHand;
        CatchLightning(right, age, tick);

        bool pull = _feedback.Pulling;
        float elapsed = Time.time - _feedback.GestureStart;
        PushPullTarget target = _feedback.EffectTarget;
        bool linked = target && target.isActiveAndEnabled &&
            (_feedback.Sustaining || elapsed < _travelTime + _minimumHold);
        Color color = linked ? (pull ? _pull : _push) : _idle;
        float glowPhase = age * _refreshHz * 2f;
        UpdateGlow(_leftGlow, left, color, glowPhase);
        UpdateGlow(_rightGlow, right, color, glowPhase + 1.7f);
        _skin.BakeMesh(_poseMesh, true);
        UpdateSurface();
        DrawGlove(left, _leftGlove, 0, color, age);
        DrawGlove(right, _rightGlove, k_MaxArcs * 2, color, age);

        PushPullHand source = left.Accepts(pull) ? left : right;
        if (!linked || !source.Accepts(pull))
        {
            _link.Hide();
            _fork.Hide();
            return;
        }

        Vector3 contact = _feedback.Contact;
        // The world FOV widens at speed while the overlay keeps the gloves fixed.
        Vector3 hand = _worldCamera.ViewportToWorldPoint(
            _handsCamera.WorldToViewportPoint(source.Knuckle.position));
        DrawLink(pull ? contact : hand, pull ? hand : contact, color, tick, elapsed);
    }

    private void CatchLightning(PushPullHand right, float age, int tick)
    {
        float impact = age - _reachTime;
        _palmStrike.Hide();
        _armStrike.Hide();
        if (!right.Visible || impact >= _strikeTime + _gripHold + _returnTime)
        {
            _sky.Hide();
            return;
        }

        float phase = impact / _strikeTime;
        float release = Mathf.Clamp01((impact - _strikeTime - _gripHold) / _returnTime);
        _reach.Pose(_raisedWrist, Mathf.Clamp01(age / _reachTime), phase, release,
            _inwardSweep, _fingerSpread, _fingerCurl);
        if (phase < -0.3f || phase >= 1f)
        {
            _sky.Hide();
            return;
        }

        Vector3 catchPoint = _reach.CatchPoint;
        _sky.Refresh(tick);
        float remaining = Mathf.Clamp01(-phase / 0.3f);
        _sky.Draw(catchPoint + Vector3.up * _skyHeight, catchPoint, _idle,
            _strikeWidth * (1f - 0.8f * Mathf.Clamp01(phase)), _skyHeight * _roughness * 0.4f,
            1f - Mathf.Pow(remaining, 5f));
        if (impact < 0f) return;
        if (!_impacted)
        {
            _impacted = true;
            _activation.Play();
            _impactAt = Time.unscaledTime;
            if (_freezeDuration > 0f && Time.timeScale > 0f)
            {
                _previousScale = Time.timeScale;
                _freezing = true;
                Time.timeScale = 0f;
            }
            UpdateImpact();
        }

        if (_armBoltScale <= 0f) return;
        Transform wrist = right.Knuckle.parent.parent;
        Vector3 front = -transform.forward;
        Vector3 cuff = wrist.position + front * 0.075f;
        Vector3 elbow = wrist.parent.position + front * 0.085f;
        float width = _strikeWidth * _armBoltScale * (1f - phase * 0.85f);
        _palmStrike.Refresh(tick);
        _armStrike.Refresh(tick);
        _palmStrike.Draw(catchPoint, cuff, _idle, width, _roughness * 0.18f, outward: front);
        _armStrike.Draw(cuff, elbow, _idle, width * 0.75f, _roughness * 0.32f, outward: front);
    }

    private static OverdriveGlove.Region RegionFor(int slot)
    {
        if (slot < k_MaxArcs)
            return slot % 2 == 0 ? OverdriveGlove.Region.Fingers : OverdriveGlove.Region.Palm;

        switch (slot - k_MaxArcs)
        {
            case 0:
            case 6: return OverdriveGlove.Region.Wrist;
            case 2: return OverdriveGlove.Region.UpperArm;
            case 3:
            case 7: return OverdriveGlove.Region.Elbow;
            default: return OverdriveGlove.Region.Forearm;
        }
    }

    private void DrawGlove(PushPullHand hand, OverdriveGlove glove, int start, Color color, float age)
    {
        if (hand.Visible) glove.Sample();
        Vector3 normal = default;
        Vector3 axis = default;
        for (int i = 0; i < k_MaxArcs * 2; i++)
        {
            OverdriveBolt arc = _arcs[start + i];
            bool arm = i >= k_MaxArcs;
            if (!hand.Visible || (arm ? i - k_MaxArcs >= _arcsPerArm : i >= _arcsPerHand))
            {
                arc.Hide();
                continue;
            }

            float cycle = age * _refreshHz * (0.38f + 0.09f * (i % 5)) + (start + i) * 0.618f;
            arc.Refresh(Mathf.FloorToInt(cycle));
            bool branch = (arm ? i == k_MaxArcs + 5 : i % 3 == 2) &&
                _branchWidth > 0f && _arcs[start + i - 1].Visible;
            Vector3 origin;
            if (branch)
                origin = _arcs[start + i - 1].Middle;
            else
            {
                var region = RegionFor(i);
                axis = glove.Axis(region);
                if (!glove.TrySurface(region, axis, transform.position, arc.Direction.x * 1.35f,
                    out origin, out normal))
                {
                    arc.Hide();
                    continue;
                }
            }

            // The upper arms sit close to the lens. Keep near arcs proportional on screen.
            float depth = Vector3.Dot(origin - transform.position, transform.forward);
            float scale = arm ? _armArcScale * Mathf.Clamp(depth / 0.45f, 0.15f, 1f) : 1f;
            float length = _arcReach * scale * (1f + arc.Variation.x * _lengthVariation);
            Vector3 end = origin + OverdriveGlove.ZapDirection(axis, normal, arc.Direction) * length;
            float flash = Mathf.Sin((cycle - Mathf.Floor(cycle)) * Mathf.PI);
            float width = _arcWidth * scale * (1f + arc.Variation.y * _widthVariation) * (0.32f + flash);
            float scatter = _roughness * length * (1f + 0.5f * arc.Variation.z);
            arc.Draw(origin, end, color, branch ? width * _branchWidth : width, scatter,
                outward: normal, clearance: branch ? 0f : _gloveClearance * scale, surface: _surface);
        }
    }

    private void DrawLink(Vector3 from, Vector3 to, Color color, int tick, float elapsed)
    {
        float progress = Mathf.Clamp01(elapsed / _travelTime);
        float scatter = Mathf.Min((to - from).magnitude, 5f) * _roughness * 0.45f;
        _link.Refresh(tick);
        _link.Draw(from, to, color, _boltWidth, scatter, progress);
        _fork.Refresh(tick);
        Vector3 end = Vector3.Lerp(from, to, progress * 0.83f) + _fork.Offset * scatter * progress;
        _fork.Draw(_link.Middle, end, color, _boltWidth * 0.45f, scatter * 0.55f * progress);
    }
}
