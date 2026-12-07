using UnityEngine;

namespace KineticRush.Physics
{
    public static class GravityStep
    {
        public static Vector3 Apply(Vector3 velocity, Vector3 gravity, float linearDrag, float deltaTime)
        {
            Vector3 gravityDirection = gravity.normalized;
            float fallSpeed = Vector3.Dot(velocity, gravityDirection);

            if (fallSpeed > 0f)
            {
                float dragAcceleration = linearDrag * fallSpeed;
                velocity += (-gravityDirection * dragAcceleration) * deltaTime;
            }

            return velocity + gravity * deltaTime;
        }
    }
}
