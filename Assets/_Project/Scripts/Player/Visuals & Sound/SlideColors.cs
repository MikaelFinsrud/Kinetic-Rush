using UnityEngine;
using Kind = SlideSurface.Kind;

[System.Serializable]
internal sealed class SlideColors
{
    [SerializeField] private Color _stone = new Color(0.72f, 0.65f, 0.54f);
    [SerializeField] private Color _grass = new Color(0.42f, 0.65f, 0.16f);
    [SerializeField] private Color _wood = new Color(0.84f, 0.55f, 0.25f);
    [SerializeField] private Color _metalDust = new Color(0.72f, 0.65f, 0.54f);
    [SerializeField] private Color _metalSparks = new Color(1f, 0.64f, 0.08f);
    [SerializeField] private Color _water = new Color(0.62f, 0.88f, 1f);

    internal Color ForParticle(Kind surface, bool fine)
    {
        Color tint = surface switch
        {
            Kind.Grass => _grass,
            Kind.Wood => _wood,
            Kind.Metal => fine ? _metalSparks : _metalDust,
            Kind.Water => _water,
            _ => _stone
        };
        // Keep the broad dust trail softer than the small flecks.
        tint.a *= fine ? 0.8f : 0.35f;
        return tint;
    }
}
