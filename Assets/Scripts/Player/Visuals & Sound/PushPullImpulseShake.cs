using Unity.Cinemachine;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(CinemachineCamera))]
public sealed class PushPullImpulseShake : CinemachineExtension
{
    [SerializeField, Range(0f, 3f)] private float _strengthDegrees = 0.55f;
    [SerializeField, Range(0.05f, 0.5f)] private float _duration = 0.18f;

    private PlayerPushPull _power;
    private float _startedAt = float.NegativeInfinity;

    protected override void Awake()
    {
        base.Awake();
        if (Application.isPlaying && ComponentOwner.Follow != null)
            _power = ComponentOwner.Follow.GetComponentInParent<PlayerPushPull>();
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        if (_power == null)
            return;

        _power.OnPush += HandleForce;
        _power.OnPull += HandleForce;
    }

    private void OnDisable()
    {
        _startedAt = float.NegativeInfinity;
        if (_power == null)
            return;

        _power.OnPush -= HandleForce;
        _power.OnPull -= HandleForce;
    }

    private void HandleForce(bool impulse)
    {
        if (impulse)
            _startedAt = Time.time;
    }

    protected override void PostPipelineStageCallback(CinemachineVirtualCameraBase vcam,
        CinemachineCore.Stage stage, ref CameraState state, float deltaTime)
    {
        if (stage != CinemachineCore.Stage.Noise || _strengthDegrees <= 0f)
            return;

        float elapsed = Time.time - _startedAt;
        if (elapsed >= _duration)
            return;

        float decay = 1f - elapsed / _duration;
        float kick = _strengthDegrees * decay * decay;
        state.OrientationCorrection *= Quaternion.Euler(
            -kick * Mathf.Cos(85f * elapsed),
            kick * 0.55f * Mathf.Sin(111f * elapsed),
            kick * 0.45f * Mathf.Cos(63f * elapsed));
    }
}
