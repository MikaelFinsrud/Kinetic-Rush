using UnityEngine;
using UnityEngine.Rendering;

[System.Serializable]
internal sealed class ContinuousSparkSettings
{
    [SerializeField, Range(0f, 4f)] private float _handScale = 1f;
    [SerializeField, Range(0f, 4f)] private float _targetScale = 1f;
    [Tooltip("Number of sparks per pulse, about 22 pulses per second. Zero leaves only the glow.")]
    [SerializeField, Range(0, 16)] private int _density = 4;
    [SerializeField, Range(0.1f, 4f)] private float _sparkSize = 1f;
    [Tooltip("Speed multiplier. Faster sparks travel farther during their lifetime.")]
    [SerializeField, Range(0.1f, 4f)] private float _speed = 1f;
    [Tooltip("Lifetime multiplier. At 1, sparks last 0.15 to 0.36 seconds.")]
    [SerializeField, Range(0.25f, 3f)] private float _lifetime = 1f;
    [SerializeField, Range(0f, 4f)] private float _glowSize = 1f;

    internal float HandScale => _handScale;
    internal float TargetScale => _targetScale;
    internal int Density => _density;
    internal float SparkSize => _sparkSize;
    internal float Speed => _speed;
    internal float Lifetime => _lifetime;
    internal float GlowSize => _glowSize;
}

// Local simulation keeps the burst attached even during a fast dash or a coin shot.
internal sealed class PushPullSparks
{
    private readonly ParticleSystem _particles;
    private readonly System.Random _random;
    private static readonly int s_wave = Shader.PropertyToID("_Wave");
    private readonly MeshRenderer _shell;
    private readonly MaterialPropertyBlock _waveProperties = new MaterialPropertyBlock();
    private float _waveStart;
    private float _waveDuration;
    private Color _color;
    private float _untilPulse;
    private bool _pull;

    internal PushPullSparks(Transform parent, string name, Material material, int layer = 0)
    {
        var root = new GameObject(name) { layer = layer };
        root.transform.SetParent(parent, false);
        _random = new System.Random(root.GetEntityId().GetHashCode());
        _particles = root.AddComponent<ParticleSystem>();
        _particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = _particles.main;
        main.playOnAwake = false;
        main.startSize3D = true;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.scalingMode = ParticleSystemScalingMode.Local;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        // Allow a dense, long-lived hold to overlap the initial burst.
        main.maxParticles = 1024;
        var emission = _particles.emission;
        emission.enabled = false;
        var shape = _particles.shape;
        shape.enabled = false;
        var size = _particles.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0, 1, 1, 0));
        var renderer = root.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.alignment = ParticleSystemRenderSpace.Local;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.maxParticleSize = 1f;

        var shell = new GameObject("Impulse Shockwave") { layer = layer };
        shell.transform.SetParent(root.transform, false);
        shell.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        _shell = shell.AddComponent<MeshRenderer>();
        _shell.sharedMaterial = material;
        _shell.shadowCastingMode = ShadowCastingMode.Off;
        _shell.receiveShadows = false;
        _shell.enabled = false;
    }

    internal void Place(Vector3 position, Quaternion rotation, float radius)
    {
        _particles.transform.SetPositionAndRotation(position, rotation);
        _particles.transform.localScale = Vector3.one * radius;
        if (_shell.enabled)
            UpdateWave((Time.time - _waveStart) / _waveDuration);
    }

    private void UpdateWave(float age)
    {
        if (age >= 1f)
        {
            _shell.enabled = false;
            return;
        }

        Color tint = _color.linear;
        _waveProperties.SetVector(s_wave, new Vector4(tint.r, tint.g, tint.b, Mathf.Max(0f, age)));
        _shell.SetPropertyBlock(_waveProperties);
    }

    internal void Begin(bool pull, bool impulse, float burstScale, float waveRadius, float waveDuration)
    {
        _particles.Clear();
        _particles.Play();
        _pull = pull;
        _color = pull ? new Color(0.065f, 0.43f, 1f) : new Color(1f, 0.22f, 0.012f);
        _untilPulse = impulse ? 0.12f : 0f;
        _shell.enabled = impulse && waveRadius > 0f;
        if (!impulse)
            return;

        _waveStart = Time.time;
        _waveDuration = waveDuration;
        _shell.transform.localScale = Vector3.one * (2f * waveRadius);
        Flare(1.65f * burstScale, 0.24f);
        for (int i = 0; i < 64; i++)
            Spark(false, 1.55f * burstScale, 1f, 1.4f * burstScale, Mathf.Sqrt(burstScale), 1f);
    }

    internal void Sustain(ContinuousSparkSettings settings, float scale)
    {
        if (scale <= 0f)
            return;

        _untilPulse -= Time.deltaTime;
        if (_untilPulse > 0f)
            return;

        _untilPulse = Mathf.Max(0f, _untilPulse + 0.045f);
        if (settings.GlowSize > 0f)
            Flare(Range(0.72f, 1f) * scale * settings.GlowSize, 0.105f);
        float size = scale * settings.SparkSize;
        float travel = 0.85f * scale * settings.Speed * settings.Lifetime;
        for (int i = 0; i < settings.Density; i++)
            Spark(_pull, travel, settings.Lifetime, size, size, scale);
    }

    internal void Clear()
    {
        _shell.enabled = false;
        _particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private float Range(float min, float max) => Mathf.Lerp(min, max, (float)_random.NextDouble());

    private void Flare(float scale, float lifetime)
    {
        float angle = Range(-12f, 12f);
        Emit(Vector3.zero, Vector3.zero, scale * 1.6f, scale * 1.6f, 0f, lifetime, 0.24f);
        for (int i = 0; i < 4; i++)
            Emit(Vector3.zero, Vector3.zero, scale * (i == 0 ? 1.4f : 0.58f), scale * 0.09f,
                angle + i * 45f, lifetime, 0.95f);
    }

    private void Spark(bool inward, float travel, float lifetimeScale, float lengthScale, float widthScale, float originScale)
    {
        float angle = Range(0f, 360f);
        Vector3 direction = Quaternion.AngleAxis(angle, Vector3.forward) * Vector3.right;
        float lifetime = Range(0.15f, 0.36f) * lifetimeScale;
        float distance = Range(0.4f, 1.2f) * travel;
        Vector3 start = direction * (inward ? distance : Range(0.02f, 0.22f) * originScale);
        Vector3 velocity = direction * ((inward ? -distance : distance) / lifetime);
        float length = Range(0.12f, 0.35f) * lengthScale;
        float width = Range(0.045f, 0.085f) * widthScale;
        Emit(start, velocity, length, width, -angle, lifetime, Range(0.6f, 1f));
        if (_random.Next(5) == 0)
            Emit(start, velocity, length * 0.56f, 0.03f * widthScale, 90f - angle, lifetime, 0.8f);
    }

    private void Emit(Vector3 position, Vector3 velocity, float width, float height, float angle,
        float lifetime, float brightness)
    {
        Color color = _color;
        color.a = brightness;
        var particle = new ParticleSystem.EmitParams
        {
            position = position,
            velocity = velocity,
            startSize3D = new Vector3(width, height, height),
            rotation = angle,
            startLifetime = lifetime,
            startColor = color
        };
        _particles.Emit(particle, 1);
    }
}
