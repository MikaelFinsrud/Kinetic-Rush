using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(PushPullTarget))]
public sealed class PushPullTargetVisuals : MonoBehaviour
{
    [SerializeField] private PushPullTarget pushPullTarget;

    [Header("Emission Settings")]
    [SerializeField] private Color baseEmissionColorHighlighted = new Color(1f, .916f, .476f);
    [SerializeField] private Color baseEmissionColorPushed = new Color(1f, .422f, .363f);
    [SerializeField] private Color baseEmissionColorPulled = new Color(.458f, .58f, 1f);
    [SerializeField] private float defaultIntensity;
    [SerializeField] private float highlightedIntensity = 1.8f;
    [SerializeField] private float pushPulledIntensity = 1.4f;

    private const float k_FadeSeconds = 0.2f;
    private static readonly int s_highlightId = Shader.PropertyToID("_KineticHighlight");

    private readonly List<(Renderer Mesh, bool HadLayer)> _renderers = new();
    private readonly List<Material> _slots = new();
    private MaterialPropertyBlock _block;
    private uint _mask;
    private bool _isHighlighted;
    private bool _visible;
    private float _intensity;
    private float _start;
    private float _end;
    private float _elapsed;
    private float _duration;
    private Color _color;

    private void Awake()
    {
        if (!pushPullTarget)
            pushPullTarget = GetComponent<PushPullTarget>();

        _mask = RenderingLayerMask.GetMask(PushPullHighlightFeature.k_LayerName);
        _block = new MaterialPropertyBlock();
        if (TryGetComponent<EnemyCombat>(out _)) return;
        foreach (var mesh in GetComponentsInChildren<Renderer>(true))
        {
            // Exclude trails, particles, and independently targetable descendants.
            if ((mesh is MeshRenderer || mesh is SkinnedMeshRenderer) &&
                mesh.GetComponentInParent<PushPullTarget>(true) == pushPullTarget)
            {
                _renderers.Add((mesh, (mesh.renderingLayerMask & _mask) != 0));
                mesh.GetSharedMaterials(_slots);
            }
        }
        _slots.Clear();
    }

    private EnemySection _selectedSection;

    internal void SelectArmor(EnemySection section, ArmorMount[] mounts)
    {
        if (_selectedSection == section) return;
        _selectedSection = section;
        float intensity = _intensity;
        ApplyEmission(0, Color.clear);
        _renderers.Clear();
        foreach (var mount in mounts)
        {
            var surface = mount.Surface;
            if (!surface || !surface.enabled || !surface.gameObject.activeInHierarchy ||
                (mount.Armor.Section & section.Region) == 0) continue;
            _renderers.Add((surface, (surface.renderingLayerMask & _mask) != 0));
        }
        ApplyEmission(intensity, _color);
    }

    private void OnEnable()
    {
        pushPullTarget.OnHighlighted += HandleHighlighted;
        pushPullTarget.OnUnHighlighted += HandleUnHighlighted;
        pushPullTarget.OnPushed += HandlePushed;
        pushPullTarget.OnPulled += HandlePulled;
        ApplyEmission(defaultIntensity, baseEmissionColorHighlighted);
    }

    private void OnDisable()
    {
        if (pushPullTarget)
        {
            pushPullTarget.OnHighlighted -= HandleHighlighted;
            pushPullTarget.OnUnHighlighted -= HandleUnHighlighted;
            pushPullTarget.OnPushed -= HandlePushed;
            pushPullTarget.OnPulled -= HandlePulled;
        }
        _duration = 0f;
        _isHighlighted = false;
        ApplyEmission(0f, Color.clear);
    }

    private void HandleHighlighted()
    {
        _isHighlighted = true;
        LerpEmissionTo(highlightedIntensity, k_FadeSeconds, baseEmissionColorHighlighted);
    }

    private void HandleUnHighlighted()
    {
        _isHighlighted = false;
        LerpEmissionTo(defaultIntensity, k_FadeSeconds, baseEmissionColorHighlighted);
    }

    private void HandlePushed() => LerpEmissionTo(pushPulledIntensity, k_FadeSeconds, baseEmissionColorPushed);
    private void HandlePulled() => LerpEmissionTo(pushPulledIntensity, k_FadeSeconds, baseEmissionColorPulled);

    public void LerpEmissionTo(float targetIntensity, float duration, Color color)
    {
        _start = _intensity;
        _end = targetIntensity;
        _color = color;
        _duration = duration;
        _elapsed = 0f;
        ApplyEmission(duration > 0f ? _start : _end, color);
    }

    private void Update()
    {
        if (_duration <= 0f)
            return;

        _elapsed += Time.deltaTime;
        if (_elapsed < _duration)
        {
            ApplyEmission(Mathf.Lerp(_start, _end, _elapsed / _duration), _color);
            return;
        }

        _duration = 0f;
        ApplyEmission(_isHighlighted ? highlightedIntensity : defaultIntensity, baseEmissionColorHighlighted);
    }

    private void ApplyEmission(float intensity, Color color)
    {
        _intensity = intensity;
        bool visible = intensity > 0f;
        if (!visible && !_visible)
            return;

        foreach (var (mesh, hadLayer) in _renderers)
        {
            if (!mesh)
                continue;

            if (!hadLayer && visible != _visible)
                mesh.renderingLayerMask = visible ? mesh.renderingLayerMask | _mask : mesh.renderingLayerMask & ~_mask;

            mesh.GetPropertyBlock(_block);
            _block.SetColor(s_highlightId, color * intensity);
            mesh.SetPropertyBlock(_block);

            // A material-specific block takes precedence over the renderer block.
            // Only touch slots that already have overrides.
            mesh.GetSharedMaterials(_slots);
            for (int i = 0; i < _slots.Count; i++)
            {
                mesh.GetPropertyBlock(_block, i);
                if (_block.isEmpty)
                    continue;
                _block.SetColor(s_highlightId, color * intensity);
                mesh.SetPropertyBlock(_block, i);
            }
            _slots.Clear();
        }
        _visible = visible;
    }
}
