using UnityEngine;

// Additive to the glove controller. Each frame starts from the Animator's fresh pose.
internal sealed class SlideGloves
{
    private readonly Transform _view, _wrist, _elbow, _rightElbow, _rightWrist;
    private readonly Transform[] _fingers = new Transform[4];
    private readonly Transform _tip;
    private readonly Quaternion _restArm;
    private float _left, _right, _steer;

    internal SlideGloves(Transform view)
    {
        _view = view;
        const string root = "Main/Black Gloves/ArmsRig/root/";
        _elbow = view.Find(root + "shoulder.L/upper_arm.L/forearm.L");
        _rightElbow = view.Find(root + "shoulder.R/upper_arm.R/forearm.R");
        if (!_elbow || !_rightElbow) return;
        _restArm = _elbow.parent.localRotation;
        _wrist = _elbow.Find("hand.L");
        _rightWrist = _rightElbow.Find("hand.R");
        _fingers[0] = _wrist.Find("palm.01.L/f_index.01.L");
        _fingers[1] = _wrist.Find("palm.02.L/f_middle.01.L");
        _fingers[2] = _wrist.Find("palm.03.L/f_ring.01.L");
        _fingers[3] = _wrist.Find("palm.04.L/f_pinky.01.L");
        _tip = _fingers[1].Find("f_middle.02.L/f_middle.03.L");
    }

    internal Vector3 Tip => _tip.position + _tip.up * 0.025f;

    internal void Reset()
    {
        if (_left > 0f) _elbow.parent.localRotation = _restArm;
        _left = _right = _steer = 0f;
    }

    private static float Blend(float weight, bool free, bool sliding, float dt)
    {
        float time = !free ? 0.045f : sliding ? 0.12f : 0.2f;
        return Mathf.MoveTowards(weight, free && sliding ? 1f : 0f, dt / time);
    }

    internal bool Pose(bool sliding, bool leftFree, bool rightFree, Vector3 velocity,
        float age, float impact, float jumpWeight, float steering, float dt)
    {
        if (!_tip) return false;
        if (_left > 0f) _elbow.parent.localRotation = _restArm;
        _left = Blend(_left, leftFree, sliding, dt);
        _right = Blend(_right, rightFree, sliding, dt);
        _steer = Mathf.MoveTowards(_steer, steering, dt * 6f);
        float balance = Mathf.SmoothStep(0f, 1f, _right);
        if (balance > 0f)
        {
            _rightElbow.rotation = Quaternion.AngleAxis((-14f + _steer * 5f) * balance, _view.right) * _rightElbow.rotation;
            _rightWrist.rotation = Quaternion.AngleAxis((18f - _steer * 12f) * balance, _view.forward) * _rightWrist.rotation;
        }
        if (_left <= 0f || _wrist.lossyScale.sqrMagnitude < 0.00001f) return false;

        float speed = Mathf.InverseLerp(4f, 30f, velocity.magnitude);

        float drag = Mathf.SmoothStep(0f, 1f, (age - 0.1f) / 0.17f);
        float shake = Mathf.Sin(Time.time * 71f) * speed;
        float jump = Mathf.Sin(jumpWeight * Mathf.PI);
        float weight = Mathf.SmoothStep(0f, 1f, _left);
        float lift = 0.06f * (1f - Mathf.InverseLerp(4f, 10f, velocity.magnitude));
        float resistance = speed + Mathf.Clamp01(-velocity.y / 15f) * 0.3f;
        var reach = new Vector3(-0.665f - drag * 0.04f + _steer * 0.01f,
            -0.41f + drag * 0.03f + lift + shake * 0.004f - jump * 0.06f - (1f - drag) * impact * 0.035f,
            0.71f);
        Reach(_view.TransformPoint(reach), weight);

        // Derive the palm frame from knuckles so the wrist roll is independent of bone axes.
        Vector3 forward = _fingers[1].position - _wrist.position;
        Vector3 across = _fingers[0].position - _fingers[3].position;
        Quaternion palm = Quaternion.LookRotation(forward, Vector3.Cross(forward, across));
        Quaternion target = _view.rotation * Quaternion.Euler(2f + drag * 7f + shake * 1.5f,
            -39f - drag * (6f + resistance * 4f), 30f + drag * 30f + _steer * 5f);
        _wrist.rotation = Quaternion.Slerp(palm, target, weight) * Quaternion.Inverse(palm) * _wrist.rotation;
        for (int i = 0; i < _fingers.Length; i++)
        {
            float flex = -19f + drag * (2f + Mathf.Sin(Time.time * 26f + i) * 2f);
            float spread = (1.5f - i) * (6f - drag * 4f);
            _fingers[i].rotation = target * Quaternion.Euler(flex * weight, spread * weight, 0f)
                * Quaternion.Inverse(target) * _fingers[i].rotation;
        }
        return leftFree && sliding && weight > 0.75f && lift < 0.03f;
    }

    // Keep the elbow on the idle arm's lateral line instead of swinging it under the camera.
    private void Reach(Vector3 target, float weight)
    {
        Transform arm = _elbow.parent;
        Vector3 upper = _elbow.position - arm.position;
        Vector3 lower = _wrist.position - _elbow.position;
        float lateral = Vector3.Dot(upper, _view.right);
        float radius = Mathf.Sqrt(Mathf.Max(0f, upper.sqrMagnitude - lateral * lateral));
        Vector3 aim = _view.right * lateral + (_view.forward - _view.up * 0.32f).normalized * radius;
        Quaternion shoulder = Quaternion.FromToRotation(upper, aim);
        Quaternion restForearm = _elbow.rotation;
        Quaternion elbow = Quaternion.FromToRotation(lower, target - (arm.position + aim));
        arm.rotation = Quaternion.Slerp(Quaternion.identity, shoulder, weight) * arm.rotation;
        _elbow.rotation = Quaternion.Slerp(Quaternion.identity, elbow, weight) * restForearm;
    }
}
