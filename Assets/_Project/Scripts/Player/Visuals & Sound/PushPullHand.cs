using UnityEngine;

// One animation layer per shoulder on the shared skinned mesh.
[System.Serializable]
internal sealed class PushPullHand
{
    internal enum Role { Disabled, Push, Pull, Both }

    [SerializeField] private Role _role;
    [SerializeField] private Transform _shoulder;
    [SerializeField] private Transform _knuckle;

    private static readonly int s_push = Animator.StringToHash("Push");
    private static readonly int s_pull = Animator.StringToHash("Pull");
    private static readonly int s_idle = Animator.StringToHash("Idle");

    private Animator _animator;
    private int _layer;
    private PushPullSparks _sparks;
    internal bool Available => !_hidden && !_playing;
    private bool _playing;
    private bool _pull;
    private bool _hidden;
    private bool _emitting;

    internal PushPullHand(Role role) => _role = role;

    internal void Initialize(Animator animator, string side, Transform parent, Material material)
    {
        _animator = animator;
        _layer = animator.GetLayerIndex(side);
        if (material != null)
            _sparks = new PushPullSparks(parent, side + " Hand Sparks", material, PlayerPushPullVisualSound.HandLayer);

        UpdateVisibility();
    }

    internal Transform Knuckle => _knuckle;
    internal bool Visible => !_hidden;
    internal bool Accepts(bool pull) => _role == Role.Both || _role == (pull ? Role.Pull : Role.Push);

    internal void Begin(bool pull, bool impulse, float burst, float waveRadius, float duration)
    {
        UpdateVisibility();
        ClearSparks();
        if (!Accepts(pull))
            return;

        _pull = pull;
        _playing = true;
        _emitting = _sparks != null;
        _animator.CrossFadeInFixedTime(pull ? s_pull : s_push, 0.045f, _layer, 0f);
        _sparks?.Begin(pull, impulse, burst, waveRadius, duration);
    }

    internal void UpdatePose(bool held, bool pull)
    {
        UpdateVisibility();
        if (!_playing || (held && _pull == pull && Accepts(pull)))
            return;

        // Even a tap should finish the snap before blending back to rest.
        if (_animator.IsInTransition(_layer) || _animator.GetCurrentAnimatorStateInfo(_layer).normalizedTime < 0.98f)
            return;

        _animator.CrossFadeInFixedTime(s_idle, 0.17f, _layer, 0f);
        _playing = false;
    }

    private void UpdateVisibility()
    {
        bool hidden = _role == Role.Disabled;
        if (_hidden == hidden)
            return;

        // Deactivating a bone does not hide vertices on a shared renderer.
        _shoulder.localScale = hidden ? Vector3.zero : Vector3.one;
        _hidden = hidden;
        if (hidden)
            ClearSparks();
    }

    internal void UpdateSparks(bool pull, bool held, Transform view, float radius, ContinuousSparkSettings settings)
    {
        if (!_emitting)
            return;

        if (!Accepts(pull))
        {
            ClearSparks();
            return;
        }

        // Keep the glow just in front of the glove through the wrist roll.
        _sparks.Place(_knuckle.position - view.forward * 0.055f, view.rotation, radius);
        if (held)
            _sparks.Sustain(settings, settings.HandScale);
    }

    internal void ClearSparks()
    {
        if (_emitting)
            _sparks.Clear();
        _emitting = false;
    }

    internal void Reset()
    {
        ClearSparks();
        if (_playing && _animator.isActiveAndEnabled)
            _animator.Play(s_idle, _layer, 0f);
        _playing = false;
    }
}
