using UnityEngine;
using Kind = SlideSurface.Kind;

[System.Serializable]
internal sealed class SlideParticleSettings
{
    [System.Serializable]
    internal sealed class Spray
    {
        [SerializeField] private bool _enabled = true;
        [SerializeField, Range(0f, 400f)] private float _particlesPerSecond;
        [SerializeField, Range(0f, 400f)] private float _extraAtFullSpeed;
        [SerializeField, Min(0f)] private float _fleckSize = 0.036f;
        [SerializeField, Min(0f)] private float _minLifetime = 0.14f;
        [SerializeField, Min(0f)] private float _maxLifetime = 0.34f;
        [SerializeField, Min(0f)] private float _minUpwardSpeed;
        [SerializeField, Min(0f)] private float _maxUpwardSpeed;
        [SerializeField, Min(0f)] private float _sidewaysSpeed = 1f;
        [SerializeField, Min(0f)] private float _trailingSpeed = 1.5f;
        [SerializeField, Min(0f)] private float _extraTrailingSpeed = 2f;

        internal Spray(float rate, float extra, float low, float high)
        {
            _particlesPerSecond = rate;
            _extraAtFullSpeed = extra;
            _minUpwardSpeed = low;
            _maxUpwardSpeed = high;
        }

        internal bool Enabled => _enabled;
        internal float FleckSize => _fleckSize;
        internal float Rate(float speed) => _particlesPerSecond + speed * _extraAtFullSpeed;
        internal float Lifetime(float sample) => Mathf.Lerp(_minLifetime, _maxLifetime, sample);
        internal float Upward(float sample) => Mathf.Lerp(_minUpwardSpeed, _maxUpwardSpeed, sample);
        internal float Sideways(float sample) => (sample * 2f - 1f) * _sidewaysSpeed;
        internal float Trail(float speed) => _trailingSpeed + speed * _extraTrailingSpeed;
    }

    [System.Serializable]
    internal sealed class Ground
    {
        [SerializeField, Range(0f, 4f)] private float _emissionMultiplier = 1f;
        [SerializeField, Min(0f)] private float _sizeMultiplier = 1f;
        [SerializeField, Min(0f)] private float _lifetimeMultiplier = 1f;
        [SerializeField, Min(0f)] private float _fleckAspectRatio;
        [SerializeField, Range(0f, 1f)] private float _bodyFleckChance = 1f / 3f;

        internal Ground(float aspect) => _fleckAspectRatio = aspect;
        internal float Emission => _emissionMultiplier;
        internal float Size => _sizeMultiplier;
        internal float Lifetime => _lifetimeMultiplier;
        internal float Aspect => _fleckAspectRatio;
        internal float FleckChance => _bodyFleckChance;
    }

    [SerializeField] private Spray _hand = new Spray(24f, 76f, 0.6f, 1.6f);
    [SerializeField] private Spray _body = new Spray(30f, 80f, 1.8f, 4.2f);
    [SerializeField, Range(0, 96)] private int _entryBurst = 6;
    [SerializeField, Range(0, 96)] private int _extraLandingBurst = 14;
    [SerializeField, Tooltip("Body offset in metres. X is mirrored across the slide, Y follows the ground normal, Z follows travel.")]
    private Vector3 _bodyOffset = new Vector3(0.58f, 0.06f, 0.92f);
    [SerializeField, Min(0f)] private float _dustSize = 0.23f;
    [SerializeField, Range(0f, 1f)] private float _sizeVariation = 0.5f;
    [SerializeField, Min(0f)] private float _gravity = 0.8f;
    [SerializeField, Range(1, 1024), Tooltip("Maximum live particles per system. Applied on initialization.")]
    private int _capacity = 96;

    [Header("Ground adjustments")]
    [SerializeField] private Ground _stone = new Ground(1f);
    [SerializeField] private Ground _grass = new Ground(2.5f);
    [SerializeField] private Ground _wood = new Ground(3.5f);
    [SerializeField] private Ground _metal = new Ground(4f);
    [SerializeField] private Ground _water = new Ground(1.7f);

    internal Spray Hand => _hand;
    internal Spray Body => _body;
    internal Vector3 BodyOffset => _bodyOffset;
    internal float DustSize => _dustSize;
    internal float Gravity => _gravity;
    internal int Capacity => _capacity;
    internal float Burst(float impact) => _entryBurst + impact * _extraLandingBurst;
    internal float SizeFactor(float sample) => 1f + (sample * 2f - 1f) * _sizeVariation;

    internal Ground ForGround(Kind kind) => kind switch
    {
        Kind.Grass => _grass,
        Kind.Wood => _wood,
        Kind.Metal => _metal,
        Kind.Water => _water,
        _ => _stone
    };
}
