using KineticRush.Physics;
using NUnit.Framework;
using UnityEngine;

public sealed class GravityStepTests
{
    [TestCase(-8f, -7.5f)]
    [TestCase(8f, 5.5f)]
    [TestCase(0f, -2.5f)]
    public void ApplyAddsGravityAndDragsOnlyFallingVelocity(float verticalSpeed, float expected)
    {
        Vector3 initial = new Vector3(3f, verticalSpeed, -4f);
        Vector3 result = GravityStep.Apply(initial, new Vector3(0f, -10f, 0f), 1.5f, 0.25f);

        Assert.That(result, Is.EqualTo(new Vector3(3f, expected, -4f)));
    }

    [Test]
    public void ApplyUsesTheGravityDirection()
    {
        Vector3 result = GravityStep.Apply(new Vector3(8f, 3f, 0f), new Vector3(10f, 0f, 0f), 1.5f, 0.25f);

        Assert.That(result, Is.EqualTo(new Vector3(7.5f, 3f, 0f)));
    }
}
