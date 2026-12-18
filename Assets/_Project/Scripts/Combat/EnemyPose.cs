using UnityEngine;

// Optional lightweight pose driver for models shipped in a bind pose.
public sealed class EnemyPose : MonoBehaviour
{
    [SerializeField] private Animator _animator;
    [SerializeField] private Transform _leftArm, _rightArm, _leftLeg, _rightLeg;
    private Rigidbody _body;
    [SerializeField, Range(0,90)] private float _armDrop = 70;
    [SerializeField] private bool _bow;
    private static readonly int s_speed = Animator.StringToHash("Speed");
    private static readonly int s_down = Animator.StringToHash("Down");
    private Limb[] _limbs;
    private bool _down;
    private float _attackEnd, _duration, _phase, _blend;

    private struct Limb
    {
        private readonly Transform _bone;
        private readonly Quaternion _rest;
        private readonly Vector3 _axis;
        private Vector3 _tip, _previous;

        public Limb(Transform bone)
        {
            _bone = bone;
            _rest = bone ? bone.localRotation : Quaternion.identity;
            _axis = bone && bone.childCount > 0 ? bone.GetChild(0).localPosition.normalized : Vector3.down;
            _tip = _previous = Vector3.zero;
        }

        public void Drop()
        {
            if (_bone) _tip = _previous = _bone.position + _bone.rotation * _axis * .42f;
        }

        public void Pose(Quaternion rotation, bool down, float blend)
        {
            if (!_bone) return;
            Quaternion target = rotation * _bone.parent.rotation * _rest;
            if (down)
            {
                // A length-constrained pendulum for each limb, attached to the tumbling capsule.
                float dt = Mathf.Min(Time.deltaTime, .04f);
                Vector3 next = _tip + (_tip - _previous) * .92f + Physics.gravity * (dt * dt);
                _previous = _tip;
                _tip = _bone.position + (next - _bone.position).normalized * .42f;
                target = Quaternion.FromToRotation(target * _axis, _tip - _bone.position) * target;
            }
            _bone.rotation = Quaternion.Slerp(_bone.rotation, target, blend);
        }
    }

    private void Awake()
    {
        _body = GetComponentInParent<Rigidbody>();
        _limbs = new[] { new Limb(_leftArm), new Limb(_rightArm), new Limb(_leftLeg), new Limb(_rightLeg) };
    }

    public void Attack(EnemyAttackSO attack)
    {
        _duration = Mathf.Max(.2f, attack.Windup + .2f);
        _attackEnd = Time.time + _duration;
        if (_animator && attack.Trigger != 0) _animator.SetTrigger(attack.Trigger);
    }

    public void SetDown(bool down)
    {
        if (_down == down) return;
        _down = down;
        if (_animator) _animator.SetBool(s_down, down);
        if (down)
            for (int i = 0; i < _limbs.Length; i++) _limbs[i].Drop();
        _blend = 0;
    }

    private void LateUpdate()
    {
        float speed = _body ? _body.linearVelocity.magnitude : 0;
        if (_animator)
        {
            _animator.SetFloat(s_speed, speed);
            return;
        }
        _blend = Mathf.MoveTowards(_blend, 1, Time.deltaTime * 4);
        // Mesh roots can have an import correction (e.g. facing -Z).
        Transform actor = _body ? _body.transform : transform;
        _phase += Time.deltaTime * Mathf.Min(12, speed * 3);
        float step = Mathf.Sin(_phase) * Mathf.Min(28, speed * 10);
        float attack = Time.time < _attackEnd ? Mathf.Sin(Mathf.PI * (_attackEnd - Time.time) / _duration) : 0;
        for (int i = 0; i < 4; i++)
        {
            float sign = i % 2 == 0 ? 1 : -1;
            Quaternion swing = Quaternion.AngleAxis(step * sign, actor.right);
            if (i < 2)
            {
                float raise = _bow ? 55 + attack * 28 : attack * 85;
                swing = Quaternion.AngleAxis(-raise - step * sign, actor.right)
                    * Quaternion.AngleAxis(sign * _armDrop, actor.forward);
            }
            _limbs[i].Pose(swing, _down, _down ? 1 : _blend);
        }
    }
}
