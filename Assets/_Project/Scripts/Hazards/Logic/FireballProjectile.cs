using UnityEngine;

public sealed class FireballProjectile : MonoBehaviour, IResettable
{
    private Transform _owner;
    private float _speed, _radius, _remaining, _blastRadius;
    private int _impactLayers, _damageLayers;
    private ParticleSystem _explosion;
    private bool _spent;
    private ParticleSystem _burst;
    private const float ParticleDiameter = .3f;

    internal void Launch(Transform owner, float speed, float radius, float lifetime,
        int impactLayers, float blastRadius, int damageLayers, ParticleSystem explosion, float visualScale)
    {
        _owner = owner;
        _speed = speed;
        _radius = radius;
        _remaining = lifetime;
        _impactLayers = impactLayers;
        _blastRadius = blastRadius;
        _damageLayers = damageLayers;
        _explosion = explosion;

        // Scale the Castle particle core to the collision diameter.
        transform.localScale = Vector3.one * (radius * 10f * visualScale);
    }

    private void FixedUpdate()
    {
        if (_spent) return;
        var origin = transform.position;
        var direction = transform.forward;
        float distance = _speed * Mathf.Min(Time.fixedDeltaTime, _remaining);

        // A sweep alone misses an obstacle already touching the muzzle.
        if (Physics.CheckSphere(origin, _radius, _impactLayers, QueryTriggerInteraction.Ignore))
        {
            foreach (var c in Physics.OverlapSphere(origin, _radius, _impactLayers, QueryTriggerInteraction.Ignore))
            {
                if (_owner && c.transform.IsChildOf(_owner)) continue;
                Explode(origin);
                return;
            }
        }

        if (Physics.SphereCast(origin, _radius, direction, out var hit, distance,
                _impactLayers, QueryTriggerInteraction.Ignore))
        {
            if (!_owner || !hit.transform.IsChildOf(_owner))
            {
                Explode(hit.point);
                return;
            }
            // A muzzle inside a compound carriage may intersect another part before clearing it.
            float nearest = float.PositiveInfinity;
            foreach (var candidate in Physics.SphereCastAll(origin, _radius, direction, distance,
                         _impactLayers, QueryTriggerInteraction.Ignore))
            {
                if (candidate.transform.IsChildOf(_owner) || candidate.distance >= nearest) continue;
                nearest = candidate.distance;
                hit = candidate;
            }
            if (nearest < float.PositiveInfinity)
            {
                Explode(hit.point);
                return;
            }
        }
        transform.position = origin + direction * distance;
        _remaining -= Time.fixedDeltaTime;
        if (_remaining <= 0) RestoreInitialState();
    }

    private void Explode(Vector3 point)
    {
        _spent = true;
        foreach (var ps in GetComponentsInChildren<ParticleSystem>())
            ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        var glow = GetComponentInChildren<Light>();
        if (glow) glow.enabled = false;
        if (_explosion)
        {
            // A unit sphere in local space keeps the blast independent of projectile scale,
            // simulation step size and particle speed limits.
            transform.localScale = Vector3.one;
            _burst = Instantiate(_explosion, point, Quaternion.identity, transform);
            _burst.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _burst.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Local;
            main.startSpeed = 0;
            main.startSize = ParticleDiameter;
            var shape = _burst.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 1;
            shape.radiusThickness = 0;
            var limit = _burst.limitVelocityOverLifetime;
            limit.enabled = false;
            var size = _burst.sizeOverLifetime;
            size.enabled = false;
            _burst.transform.localScale = Vector3.one * (_blastRadius * .1f);
            _burst.Play();
            Destroy(gameObject, main.duration + main.startLifetime.constantMax);
        }
        else Destroy(gameObject);

        foreach (var c in Physics.OverlapSphere(point, _blastRadius, _damageLayers, QueryTriggerInteraction.Ignore))
        {
            var receiver = c.GetComponentInParent<IDeathReceiver>();
            if (receiver == null || receiver.IsDead) continue;
            var info = new KillInfo(DeathCause.Fireball, point, (c.bounds.center - point).normalized, this);
            receiver.Kill(in info);
        }
    }

    private void LateUpdate()
    {
        if (!_burst) return;
        float age = Mathf.Clamp01(_burst.time / Mathf.Max(.01f, _burst.main.startLifetime.constantMax));
        float expansion = 1f - Mathf.Pow(1f - Mathf.Clamp01(age / .4f), 3f);
        // Account for half the billboard width so the outer edge lands on the damage sphere.
        float radius = _blastRadius * Mathf.Lerp(.1f, 1f, expansion);
        _burst.transform.localScale = Vector3.one * (radius / (1f + ParticleDiameter * .5f));
    }

    public void CaptureInitialState() { }
    public void RestoreInitialState()
    {
        gameObject.SetActive(false);
        Destroy(gameObject);
    }
}
