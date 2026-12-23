using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public sealed class MomentumMeterUI : MaskableGraphic
{
    [SerializeField] private PlayerOverdrive _player;
    [SerializeField] private Text _key;
    [SerializeField] private Color _track = new Color32(23, 29, 39, 220);
    [SerializeField] private Color _charging = new Color32(255, 193, 66, 255);
    [SerializeField] private Color _ready = new Color32(255, 228, 103, 255);
    [SerializeField] private Color _active = new Color32(255, 250, 209, 255);
    [SerializeField, Range(0.08f, 0.45f)] private float _thickness = 0.22f;
    [SerializeField, Min(0f)] private float _pulseHz = 1.6f;
    [SerializeField, Range(0f, 0.3f)] private float _pulseScale = 0.08f;
    [SerializeField, Range(0f, 1f)] private float _glowOpacity = 0.65f;

    private float _fill, _pulse;
    private bool _showKey, _running;

    private void LateUpdate()
    {
        if (!_player || !_key) return;
        bool ready = _player.Ready;
        if (!ready && !_showKey && _fill == _player.Fill && _running == _player.Active) return;

        _fill = _player.Fill;
        _running = _player.Active;
        _showKey = ready;
        _pulse = ready ? 0.5f - 0.5f * Mathf.Cos(Time.time * _pulseHz * 2f * Mathf.PI) : 0f;
        _key.enabled = ready;
        if (ready) _key.text = _player.KeyLabel;
        rectTransform.localScale = Vector3.one * (1f + _pulseScale * _pulse);
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect rect = rectTransform.rect;
        float radius = Mathf.Min(rect.width, rect.height) * 0.38f;
        float inner = radius * (1f - _thickness);
        if (_showKey)
        {
            Color glow = _ready;
            glow.a = _glowOpacity * (0.45f + 0.55f * _pulse);
            Color clear = glow;
            clear.a = 0f;
            Ring(vh, rect.center, radius, radius * 1.31f, 1f, glow, clear);
            Ring(vh, rect.center, inner * 0.62f, inner, 1f, clear, glow);
        }
        Ring(vh, rect.center, inner - 1f, radius + 1f, 1f, _track, _track);
        Color tint = _running ? _active : _showKey ? _ready : _charging;
        Ring(vh, rect.center, inner, radius, _fill, tint, tint);
    }

    private static void Ring(VertexHelper vh, Vector2 center, float inner, float outer,
        float fill, Color32 inside, Color32 outside)
    {
        if (fill <= 0f) return;
        int steps = Mathf.CeilToInt(96f * fill);
        for (int i = 0; i <= steps; i++)
        {
            float angle = i * (2f * Mathf.PI * fill / steps);
            Vector2 radial = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
            int n = vh.currentVertCount;
            vh.AddVert(center + radial * inner, inside, Vector2.zero);
            vh.AddVert(center + radial * outer, outside, Vector2.zero);
            if (i == 0) continue;
            vh.AddTriangle(n - 2, n - 1, n);
            vh.AddTriangle(n, n - 1, n + 1);
        }
    }
}
