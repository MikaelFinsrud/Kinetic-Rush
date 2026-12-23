using UnityEngine;

// Overlay the catch on the existing right glove animation. Restore before the
// next Animator evaluation because the idle clip doesn't key the upper arm.
internal sealed class OverdriveReach
{
    private readonly Transform _view, _arm, _elbow, _wrist;
    private readonly Transform[] _bones = new Transform[18];
    private readonly Quaternion[] _before = new Quaternion[18];
    private readonly Quaternion _palmToWrist;
    private bool _posed;

    internal OverdriveReach(Transform view, Transform knuckle)
    {
        _view = view;
        _wrist = knuckle.parent.parent;
        _elbow = _wrist.parent;
        _arm = _elbow.parent;
        _bones[0] = _arm;
        _bones[1] = _elbow;
        _bones[2] = _wrist;
        BindFinger(3, "palm.01.R/f_index.01.R");
        BindFinger(6, "palm.02.R/f_middle.01.R");
        BindFinger(9, "palm.03.R/f_ring.01.R");
        BindFinger(12, "palm.04.R/f_pinky.01.R");
        BindFinger(15, "palm.01.R/thumb.01.R");

        Vector3 fingers = knuckle.position - _wrist.position;
        Vector3 across = _bones[3].position - _bones[12].position;
        Quaternion palm = Quaternion.LookRotation(fingers, Vector3.Cross(fingers, across));
        _palmToWrist = Quaternion.Inverse(palm) * _wrist.rotation;
    }

    private void BindFinger(int index, string path)
    {
        _bones[index] = _wrist.Find(path);
        _bones[index + 1] = _bones[index].GetChild(0);
        _bones[index + 2] = _bones[index + 1].GetChild(0);
    }

    internal void Restore()
    {
        if (!_posed) return;
        for (int i = 0; i < _bones.Length; i++)
            _bones[i].localRotation = _before[i];
        _posed = false;
    }

    internal Vector3 CatchPoint => Vector3.Lerp(_bones[6].position, _bones[9].position, 0.4f)
        + _view.TransformDirection(0f, 0.025f, -0.045f);

    private static float Ease(float t) => Mathf.SmoothStep(0f, 1f, t);

    internal void Pose(Vector3 raised, float rise, float strike, float release,
        float sweep, float spread, float curl)
    {
        for (int i = 0; i < _bones.Length; i++)
            _before[i] = _bones[i].localRotation;
        _posed = true;

        // Sweep inward before extending, then let the wrist turn back ahead of the elbow.
        float lift = Ease((rise - 0.12f) / 0.88f) * (1f - Ease((release - 0.18f) / 0.82f));
        float roll = Ease((rise - 0.06f) / 0.9f) * (1f - Ease(release / 0.83f));
        float windup = Mathf.Sin(Mathf.PI * rise);
        float settle = Ease(strike / 0.9f);
        Vector3 rest = _view.InverseTransformPoint(_wrist.position);
        Vector3 target = Vector3.Lerp(rest, raised, lift);
        target.x -= sweep * windup * windup;
        target.x += lift * (0.026f * settle + 0.055f * Ease(release / 0.55f));
        target.y -= 0.036f * windup + 0.022f * settle * lift;
        target.z += 0.045f * windup;

        Quaternion original = _wrist.rotation;
        SolveArm(_view.TransformPoint(target), lift);
        // Pass through a side-on palm before showing the inside of the glove.
        Quaternion side = Quaternion.LookRotation(new Vector3(-0.68f, 0.68f, 0.25f),
            new Vector3(-1f, -0.42f, -0.2f));
        Quaternion open = Quaternion.LookRotation(new Vector3(0.04f + 0.11f * settle, 1f, 0.06f), Vector3.back);
        Quaternion start = original * Quaternion.Inverse(_palmToWrist);
        Quaternion middle = _view.rotation * side;
        Quaternion palm = Quaternion.Slerp(Quaternion.Slerp(start, middle, roll),
            Quaternion.Slerp(middle, _view.rotation * open, roll), roll);
        Quaternion wrist = palm * _palmToWrist;

        // Share axial twist with the forearm so the glove doesn't kink at the cuff.
        Quaternion delta = wrist * Quaternion.Inverse(_wrist.rotation);
        Vector3 axis = (_wrist.position - _elbow.position).normalized;
        float twist = Vector3.Dot(axis, new Vector3(delta.x, delta.y, delta.z));
        float angle = 2f * Mathf.Atan2(twist, delta.w) * Mathf.Rad2Deg;
        _elbow.rotation = Quaternion.AngleAxis(Mathf.DeltaAngle(0f, angle) * 0.78f, axis) * _elbow.rotation;
        _wrist.rotation = wrist;
        CurlFingers(rise, release, roll, spread, curl);
        _bones[15].rotation = Quaternion.AngleAxis(18f * roll, palm * Vector3.up) * _bones[15].rotation;
    }

    private void CurlFingers(float rise, float release, float roll, float spread, float curl)
    {
        // Vary the speed between fingers without changing either end of the reach.
        float stagger = rise * (1f - rise);
        float relax = 1f - Ease(release / 0.55f);
        for (int finger = 0; finger < 4; finger++)
        {
            int i = 3 + finger * 3;
            float t = rise + (finger - 1.5f) * 0.32f * stagger;
            float close = Ease(t) * relax;
            float fan = (1.5f - finger) * spread * (1f - close * 0.85f);
            float baseFlex = -23f * roll + (28f + finger * 5f) * close * curl;
            _bones[i].localRotation *= Quaternion.Euler(baseFlex, 0f, fan * roll);
            _bones[i + 1].localRotation *= Quaternion.Euler(
                -6f * roll + 68f * Ease(t) * relax * curl, 0f, 0f);
            _bones[i + 2].localRotation *= Quaternion.Euler(
                -5f * roll + 37f * Ease(t - 0.25f * stagger) * relax * curl, 0f, 0f);
        }
        float thumb = Ease(rise) * curl * relax;
        _bones[15].localRotation *= Quaternion.Euler(15f * thumb, 0f, 9f * roll);
        _bones[16].localRotation *= Quaternion.Euler(27f * thumb, 0f, 0f);
        _bones[17].localRotation *= Quaternion.Euler(19f * thumb, 0f, 0f);
    }

    private void SolveArm(Vector3 target, float lift)
    {
        Vector3 upper = _elbow.position - _arm.position;
        Vector3 lower = _wrist.position - _elbow.position;
        Vector3 direction = target - _arm.position;
        float distance = Mathf.Clamp(direction.magnitude, Mathf.Abs(upper.magnitude - lower.magnitude) + 0.001f,
            upper.magnitude + lower.magnitude - 0.001f);
        Vector3 axis = direction.normalized;
        float along = (upper.sqrMagnitude - lower.sqrMagnitude + distance * distance) / (2f * distance);
        float radius = Mathf.Sqrt(Mathf.Max(0f, upper.sqrMagnitude - along * along));
        Vector3 pole = Vector3.ProjectOnPlane(Vector3.Slerp(upper.normalized, -_view.up, lift), axis).normalized;
        Vector3 bend = axis * along + pole * radius;
        _arm.rotation = Quaternion.FromToRotation(upper, bend) * _arm.rotation;
        _elbow.rotation = Quaternion.FromToRotation(_wrist.position - _elbow.position,
            axis * distance - bend) * _elbow.rotation;
    }
}
