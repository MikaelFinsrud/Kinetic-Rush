using System;
using UnityEngine;

namespace KineticRush.Physics
{
    public struct PushPullGravity
    {
        private Vector3 _direction;
        private double _fullUntil;

        // Each held step refreshes the direction without shortening an impulse's minimum duration.
        public void RecordForce(Vector3 force, double time, float minimumDuration)
        {
            _direction = force.normalized;
            _fullUntil = Math.Max(_fullUntil, time + minimumDuration);
        }

        public float Weight(double time, float recoveryDuration)
        {
            if (_direction == Vector3.zero)
                return 0f;

            float elapsed = (float)(time - _fullUntil);
            if (elapsed <= 0f)
                return 1f;

            return recoveryDuration > 0f ? Mathf.SmoothStep(1f, 0f, elapsed / recoveryDuration) : 0f;
        }

        public Vector3 HelpfulGravity(Vector3 gravity, float downwardContribution)
        {
            float alongForce = Mathf.Max(0f, Vector3.Dot(gravity, _direction));
            return _direction * (alongForce * Mathf.Clamp01(downwardContribution));
        }
    }
}
