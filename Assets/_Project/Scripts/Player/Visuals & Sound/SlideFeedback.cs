using UnityEngine;

internal sealed class SlideFeedback
{
    private readonly SlideGloves _gloves;
    private readonly SlideParticles _particles;
    private readonly AudioSource _friction, _accent;
    private readonly AudioClip _entry, _exit;
    private bool _sliding;
    private float _accentTime;

    internal SlideFeedback(Transform view, Material dust, Material sparks, SlideColors colors,
        SlideParticleSettings settings, AudioClip entry, AudioClip loop, AudioClip exit)
    {
        _gloves = new SlideGloves(view);
        _particles = new SlideParticles(view, dust, sparks, colors, settings);
        _entry = entry;
        _exit = exit;
        _accent = view.gameObject.AddComponent<AudioSource>();
        _friction = view.gameObject.AddComponent<AudioSource>();
        _friction.clip = loop;
        _friction.loop = true;
        _friction.volume = 0f;
    }

    internal void Reset()
    {
        _gloves.Reset();
        _friction.Stop();
        _accent.Stop();
        _particles.Reset();
        _sliding = false;
        _accentTime = 0f;
    }

    internal void Tick(KineticPlayerMotor motor, bool leftFree, bool rightFree)
    {
        if (!motor || !motor.isActiveAndEnabled)
        {
            if (_sliding || _accentTime > 0 || _friction.isPlaying) Reset();
            return;
        }
        float speed = Mathf.InverseLerp(4f, 30f, motor.Velocity.magnitude);
        bool contact = _gloves.Pose(motor.Sliding, leftFree, rightFree, motor.Velocity,
            motor.SlideAge, motor.SlideImpact, motor.SlideJump, motor.SlideSteer, Time.deltaTime);
        bool start = motor.Sliding && !_sliding;
        UpdateAudio(motor, speed, contact);
        _sliding = motor.Sliding;
        if (!motor.SlidingOnGround || Time.deltaTime <= 0f) return;

        _particles.Tick(motor, speed, start, contact, contact ? _gloves.Tip : Vector3.zero);
    }

    private void UpdateAudio(KineticPlayerMotor motor, float speed, bool contact)
    {
        if (motor.Sliding != _sliding)
        {
            _accent.clip = motor.Sliding ? _entry : _exit;
            _accentTime = motor.Sliding ? 0.26f : 0.16f;
            _accent.pitch = motor.Sliding ? 1.5f : 1.9f;
            if (_accent.clip) _accent.Play();
            if (motor.Sliding && _friction.clip) _friction.Play();
        }
        if (_accentTime > 0f)
        {
            _accentTime = Mathf.Max(0f, _accentTime - Time.deltaTime);
            _accent.volume = (0.16f + motor.SlideImpact * 0.12f) * Mathf.Clamp01(_accentTime / 0.1f);
            if (_accentTime == 0f) _accent.Stop();
        }
        if (!_friction.isPlaying) return;
        _friction.panStereo = contact ? -0.18f : 0f;
        _friction.pitch = 0.85f + speed * 0.55f;
        _friction.volume = Mathf.MoveTowards(_friction.volume,
            motor.SlidingOnGround ? 0.09f + speed * 0.14f : 0f, Time.deltaTime * 2f);
        if (!motor.Sliding && _friction.volume == 0f) _friction.Stop();
    }
}
