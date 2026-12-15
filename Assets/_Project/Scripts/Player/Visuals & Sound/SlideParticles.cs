using UnityEngine;
using Kind = SlideSurface.Kind;

internal sealed class SlideParticles
{
    private static readonly int s_metalLayer = LayerMask.NameToLayer("PushPullGround");
    private readonly SlideParticleSettings _settings;
    private readonly SlideColors _colors;
    private readonly ParticleSystem _dust, _debris, _handDust, _handSparks;
    private readonly System.Random _random = new System.Random();
    private Collider _floor;
    private Kind _surface;
    private float _bodyCount, _fingerCount, _gravity;

    internal SlideParticles(Transform view, Material dust, Material sparks, SlideColors colors, SlideParticleSettings settings)
    {
        _settings = settings;
        _colors = colors;
        _gravity = settings.Gravity;
        _dust = CreateParticles(view, "Slide dust", dust);
        _debris = CreateParticles(view, "Slide flecks", sparks);
        int layer = PlayerPushPullVisualSound.HandLayer;
        _handDust = CreateParticles(view, "Glove dust", dust, layer);
        _handSparks = CreateParticles(view, "Glove sparks", sparks, layer);
    }

    private ParticleSystem CreateParticles(Transform parent, string name, Material material, int layer = 0)
    {
        if (!material) return null;
        var root = new GameObject(name) { layer = layer };
        root.transform.SetParent(parent, false);
        var particles = root.AddComponent<ParticleSystem>();
        particles.Stop();
        var main = particles.main;
        main.playOnAwake = false;
        main.startSize3D = true;
        main.maxParticles = _settings.Capacity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = _settings.Gravity;
        var emission = particles.emission;
        emission.enabled = false;
        var shape = particles.shape;
        shape.enabled = false;
        var size = particles.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0, 1, 1, 0));
        root.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
        return particles;
    }

    internal void Reset()
    {
        _dust?.Clear();
        _debris?.Clear();
        _handDust?.Clear();
        _handSparks?.Clear();
        _floor = null;
        _bodyCount = _fingerCount = 0f;
    }

    internal void Tick(KineticPlayerMotor motor, float speed, bool start, bool contact, Vector3 tip)
    {
        if (_gravity != _settings.Gravity)
        {
            _gravity = _settings.Gravity;
            SetGravity(_dust, _gravity);
            SetGravity(_debris, _gravity);
            SetGravity(_handDust, _gravity);
            SetGravity(_handSparks, _gravity);
        }
        if (_floor != motor.Floor)
        {
            _floor = motor.Floor;
            var surface = _floor ? _floor.GetComponentInParent<SlideSurface>() : null;
            _surface = surface ? surface.Material : _floor && _floor.gameObject.layer == s_metalLayer ? Kind.Metal : Kind.Stone;
        }

        var ground = _settings.ForGround(_surface);
        Vector3 normal = motor.FloorNormal;
        Vector3 travel = Vector3.ProjectOnPlane(motor.Velocity, normal);
        Vector3 along = travel.normalized;
        Vector3 side = Vector3.Cross(normal, along);
        float dt = Mathf.Min(Time.deltaTime, 0.05f) * ground.Emission;
        if (start)
        {
            _bodyCount = _settings.Burst(motor.SlideImpact) * ground.Emission;
            _fingerCount = 0f;
        }

        int body = Count(ref _bodyCount, _settings.Body, dt, speed);
        Vector3 offset = _settings.BodyOffset;
        Vector3 center = motor.transform.position + normal * offset.y + along * offset.z;
        Vector3 drift = travel - along * _settings.Body.Trail(speed);
        for (int i = 0; i < body; i++)
        {
            float edge = _random.Next(2) == 0 ? -offset.x : offset.x;
            Emit(center + side * edge, normal, side, drift, _settings.Body, ground, Random01() < ground.FleckChance);
        }

        if (!contact) return;
        int hand = Count(ref _fingerCount, _settings.Hand, dt, speed);
        drift = travel - along * _settings.Hand.Trail(speed);
        for (int i = 0; i < hand; i++)
            Emit(tip, normal, side, drift, _settings.Hand, ground, true);
    }

    private static void SetGravity(ParticleSystem system, float gravity)
    {
        if (!system) return;
        var main = system.main;
        main.gravityModifier = gravity;
    }

    private int Count(ref float remainder, SlideParticleSettings.Spray spray, float dt, float speed)
    {
        if (!spray.Enabled || dt <= 0f)
        {
            remainder = 0f;
            return 0;
        }
        remainder += dt * spray.Rate(speed);
        int count = Mathf.FloorToInt(remainder);
        remainder -= count;
        return Mathf.Min(count, _settings.Capacity);
    }

    private float Random01() => (float)_random.NextDouble();

    private void Emit(Vector3 origin, Vector3 normal, Vector3 side, Vector3 drift,
        SlideParticleSettings.Spray spray, SlideParticleSettings.Ground ground, bool fine)
    {
        bool sparks = fine && _surface == Kind.Metal;
        var particles = spray == _settings.Hand
            ? (sparks ? _handSparks : _handDust)
            : (sparks ? _debris : _dust);
        if (!particles) return;
        float width = (fine ? spray.FleckSize : _settings.DustSize) * ground.Size * _settings.SizeFactor(Random01());
        var particle = new ParticleSystem.EmitParams
        {
            position = origin,
            velocity = normal * spray.Upward(Random01()) + side * spray.Sideways(Random01()) + drift,
            startColor = _colors.ForParticle(_surface, fine),
            startLifetime = spray.Lifetime(Random01()) * ground.Lifetime,
            rotation = Random01() * 180f,
            startSize3D = new Vector3(width, fine ? width * ground.Aspect : width, width)
        };
        if (!particles.isPlaying) particles.Play(false);
        particles.Emit(particle, 1);
    }
}
