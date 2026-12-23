using UnityEngine;

namespace KineticRush.Physics
{
    public static class PortalMapping
    {
        public static Quaternion Rotation(Quaternion entry, Quaternion exit) =>
            exit * Quaternion.Euler(0, 180, 0) * Quaternion.Inverse(entry);

        // Positions and radius are in the entry portal's local space.
        public static bool Crosses(Vector3 from, Vector3 to, out float fraction, float radius = 1f)
        {
            fraction = 0;
            if (from.z == 0 || from.z * to.z > 0) return false;
            fraction = from.z / (from.z - to.z);
            return Vector3.Lerp(from, to, fraction).sqrMagnitude <= radius * radius;
        }
    }
}
