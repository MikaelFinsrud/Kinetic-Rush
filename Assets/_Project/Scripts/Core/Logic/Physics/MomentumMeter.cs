using System;

namespace KineticRush.Physics
{
    public struct MomentumMeter
    {
        private float _duration;
        private float _remaining;
        private float _charge;

        public bool Active => _remaining > 0f;
        public bool Ready => _charge >= 1f;
        public float Fill => Active ? _remaining / _duration : _charge;

        public bool TryActivate(float duration)
        {
            if (!Ready || duration <= 0f) return false;
            _charge = 0f;
            _remaining = _duration = duration;
            return true;
        }

        public void Tick(float speed, float dt, float startSpeed, float maxSpeed,
            float startFill, float maxFill, float startDrain, float maxDrain)
        {
            if (Active)
            {
                _remaining = Math.Max(0f, _remaining - dt);
                return;
            }

            if (Ready || speed == startSpeed) return;
            bool gaining = speed > startSpeed;
            float fraction = gaining
                ? Math.Min(1f, (speed - startSpeed) / Math.Max(0.001f, maxSpeed - startSpeed))
                : 1f - speed / startSpeed;
            float rate = gaining ? startFill + (maxFill - startFill) * fraction
                : -(startDrain + (maxDrain - startDrain) * fraction);
            _charge = Math.Clamp(_charge + rate * dt * 0.01f, 0f, 1f);
        }
    }
}
