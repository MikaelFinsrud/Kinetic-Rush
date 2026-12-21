using UnityEngine;

namespace KineticRush.Physics
{
    // Commands from one physics step combine before the motor writes its final velocity.
    public struct ExternalMotion
    {
        private Vector3 _velocityChange;
        private Vector3 _acceleration;
        private double _lockedUntil;

        public void AddVelocityChange(Vector3 change) => _velocityChange += change;
        public void AddAcceleration(Vector3 acceleration) => _acceleration += acceleration;

        public void LockControls(double now, float seconds)
        {
            if (seconds > 0f)
                _lockedUntil = System.Math.Max(_lockedUntil, now + seconds);
        }

        public bool ControlsLocked(double now) => now < _lockedUntil;

        public Vector3 Consume(float deltaTime)
        {
            Vector3 change = _velocityChange + _acceleration * deltaTime;
            _velocityChange = default;
            _acceleration = default;
            return change;
        }
    }
}
