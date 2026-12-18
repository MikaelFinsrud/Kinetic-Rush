using UnityEngine;

namespace KineticRush.Physics
{
    [System.Flags]
    public enum ArmorSlots { None = 0, Legs = 1, Body = 2, Head = 4 }

    public static class CombatMath
    {
        public static ArmorSlots Region(float height, float waist, float neck) =>
            height >= neck ? ArmorSlots.Head : height >= waist ? ArmorSlots.Body : ArmorSlots.Legs;

        // Solve |offset + velocity * t| = speed * t. No positive root means direct aim.
        public static Vector3 Intercept(Vector3 offset, Vector3 velocity, float speed)
        {
            float a = velocity.sqrMagnitude - speed * speed;
            float b = 2f * Vector3.Dot(offset, velocity);
            float c = offset.sqrMagnitude;
            float d = b * b - 4f * a * c;
            if (d < 0f || speed <= 0f) return offset;

            float denominator = -b + Mathf.Sqrt(d);
            return denominator > 0.0001f ? offset + velocity * (2f * c / denominator) : offset;
        }
    }
}
