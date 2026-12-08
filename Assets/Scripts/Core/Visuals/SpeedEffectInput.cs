using UnityEngine;

public interface IVelocityProvider
{
    Vector3 Velocity { get; }
}

internal static class SpeedEffectInput
{
    public static float EvaluateIntensity(float speed, float startSpeed, float fullSpeed, float growth)
    {
        float t = Mathf.Clamp01((speed - startSpeed) / Mathf.Max(0.01f, fullSpeed - startSpeed));
        float exponent = Mathf.Max(0.1f, growth);
        return (Mathf.Exp(exponent * t) - 1f) / (Mathf.Exp(exponent) - 1f);
    }

    public static float GetSpeed(Rigidbody body, CharacterController controller,
        MonoBehaviour customProvider, bool horizontalOnly)
    {
        Vector3 velocity = GetVelocity(body, controller, customProvider);
        if (horizontalOnly)
            velocity.y = 0f;

        return velocity.magnitude;
    }

    private static Vector3 GetVelocity(Rigidbody body, CharacterController controller, MonoBehaviour customProvider)
    {
        if (body != null)
            return body.linearVelocity;

        if (controller != null)
            return controller.velocity;

        if (customProvider is IVelocityProvider provider)
            return provider.Velocity;

        return Vector3.zero;
    }
}
