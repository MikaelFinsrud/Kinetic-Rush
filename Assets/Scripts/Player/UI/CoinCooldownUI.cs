using UnityEngine;
using UnityEngine.UI;

[AddComponentMenu("UI/Coin Cooldown")]
[RequireComponent(typeof(CanvasRenderer))]
public sealed class CoinCooldownUI : MaskableGraphic
{
    private const int k_RingSegments = 64;
    private const float k_ReadyPulseDuration = 0.32f;
    private static readonly Color32 s_panel = new Color32(16, 21, 28, 232);
    private static readonly Color32 s_panelEdge = new Color32(123, 133, 143, 190);
    private static readonly Color32 s_track = new Color32(60, 69, 79, 255);
    private static readonly Color32 s_charge = new Color32(255, 209, 117, 255);
    private static readonly Color32 s_coinRim = new Color32(213, 151, 58, 255);
    private static readonly Color32 s_coinFace = new Color32(248, 188, 92, 255);
    private static readonly Color32 s_engraving = new Color32(133, 82, 34, 255);
    private static readonly Color32 s_coolingCoin = new Color32(146, 151, 153, 255);

    [SerializeField] private CoinShooter _shooter;

    private float _progress = 1f;
    private float _readyPulse;

    private void Start()
    {
        if (_shooter == null)
            return;

        _progress = _shooter.CooldownProgress;
        _shooter.OnCoinRecovered += HandleCoinRecovered;
        SetVerticesDirty();
    }

    protected override void OnDestroy()
    {
        if (_shooter != null)
            _shooter.OnCoinRecovered -= HandleCoinRecovered;

        base.OnDestroy();
    }

    private void HandleCoinRecovered()
    {
        _progress = _shooter.CooldownProgress;
        _readyPulse = k_ReadyPulseDuration;
        SetVerticesDirty();
    }

    private void Update()
    {
        if (_shooter == null)
            return;

        float progress = _shooter.CooldownProgress;
        bool wasPulsing = _readyPulse > 0f;
        if (_progress == progress && !wasPulsing)
            return;

        _readyPulse = Mathf.Max(0f, _readyPulse - Time.unscaledDeltaTime);
        if (progress < 1f)
            _readyPulse = 0f;
        else if (_progress < 1f)
            _readyPulse = k_ReadyPulseDuration;

        _progress = progress;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vertices)
    {
        vertices.Clear();
        Rect rect = GetPixelAdjustedRect();
        float radius = Mathf.Min(rect.width, rect.height) * 0.5f;
        Vector2 center = rect.center;
        bool ready = _progress >= 1f;

        AddArc(vertices, center, 0f, radius, 1f, s_panel);
        AddArc(vertices, center, radius * 0.97f, radius, 1f, s_panelEdge);
        AddArc(vertices, center, radius * 0.71f, radius * 0.84f, 1f, s_track);
        AddArc(vertices, center, radius * 0.71f, radius * 0.84f, _progress, s_charge);

        float coinRadius = radius;
        if (ready && _readyPulse > 0f)
        {
            float remaining = _readyPulse / k_ReadyPulseDuration;
            float elapsed = 1f - remaining;
            coinRadius *= 1f + 0.22f * Mathf.Sin(elapsed * Mathf.PI) * remaining;

            Color32 ripple = s_charge;
            ripple.a = (byte)(160f * remaining * remaining);
            float rippleRadius = radius * Mathf.Lerp(0.52f, 0.95f, elapsed);
            AddArc(vertices, center, rippleRadius - radius * 0.035f, rippleRadius, 1f, ripple);
        }

        AddArc(vertices, center, 0f, coinRadius * 0.43f, 1f, ready ? s_charge : s_coolingCoin);
        AddArc(vertices, center, 0f, coinRadius * 0.35f, 1f, ready ? s_coinRim : s_track);
        AddArc(vertices, center, 0f, coinRadius * 0.31f, 1f, ready ? s_coinFace : s_coolingCoin);
        AddEngraving(vertices, center, coinRadius, ready ? s_engraving : s_panel);
    }

    private static void AddArc(VertexHelper mesh, Vector2 center, float innerRadius, float outerRadius,
        float fraction, Color32 color)
    {
        if (fraction <= 0f)
            return;

        int segments = Mathf.CeilToInt(k_RingSegments * fraction);
        int first = mesh.currentVertCount;
        float sweep = fraction * 2f * Mathf.PI;

        for (int i = 0; i <= segments; i++)
        {
            float angle = sweep * i / segments;
            Vector2 direction = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
            mesh.AddVert(center + direction * innerRadius, color, Vector2.zero);
            mesh.AddVert(center + direction * outerRadius, color, Vector2.zero);

            if (i == 0)
                continue;

            int inner = first + i * 2;
            mesh.AddTriangle(inner - 2, inner - 1, inner + 1);
            mesh.AddTriangle(inner - 2, inner + 1, inner);
        }
    }

    private static void AddEngraving(VertexHelper mesh, Vector2 center, float radius, Color32 color)
    {
        Vector2 diagonal = new Vector2(0.12f, 0.17f) * radius;
        Vector2 halfWidth = new Vector2(0.035f, -0.024f) * radius;
        int first = mesh.currentVertCount;
        mesh.AddVert(center - diagonal - halfWidth, color, Vector2.zero);
        mesh.AddVert(center + diagonal - halfWidth, color, Vector2.zero);
        mesh.AddVert(center + diagonal + halfWidth, color, Vector2.zero);
        mesh.AddVert(center - diagonal + halfWidth, color, Vector2.zero);
        mesh.AddTriangle(first, first + 1, first + 2);
        mesh.AddTriangle(first, first + 2, first + 3);
    }
}
