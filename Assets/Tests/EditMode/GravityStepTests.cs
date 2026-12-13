using KineticRush.Physics;
using NUnit.Framework;
using UnityEngine;

public sealed class GravityStepTests
{
    [TestCase(1f, 1f, 1f, 0f, 0f)]
    [TestCase(1f, 0f, 1f, 0f, 0f)]
    [TestCase(1f, -1f, 0f, 0f, 0f)]
    [TestCase(1f, -1f, 0.5f, 2.5f, -2.5f)]
    [TestCase(1f, -1f, 1f, 5f, -5f)]
    [TestCase(0f, -1f, 1f, 0f, -10f)]
    public void GravityCanOnlyHelpAlongTheForce(float x, float y, float contribution, float expectedX, float expectedY)
    {
        var gravity = new PushPullGravity();
        gravity.RecordForce(new Vector3(x, y, 0f), 0d, 0.2f);
        Vector3 result = gravity.HelpfulGravity(Vector3.down * 10f, contribution);
        Assert.That((result - new Vector3(expectedX, expectedY, 0f)).sqrMagnitude, Is.LessThan(0.00001f));
    }

    [Test]
    public void TapKeepsItsMinimumWindowThenBlendsBackToNormal()
    {
        var gravity = new PushPullGravity();
        Assert.That(gravity.Weight(0d, 0.15f), Is.Zero);
        gravity.RecordForce(Vector3.right, 1d, 0.2f);
        gravity.RecordForce(Vector3.right, 1.02d, 0f);
        Assert.That(gravity.Weight(1.2d, 0.15f), Is.EqualTo(1f));
        Assert.That(gravity.Weight(1.275d, 0.15f), Is.EqualTo(0.5f).Within(0.0001f));
        Assert.That(gravity.Weight(1.36d, 0.15f), Is.Zero);
    }

    [Test]
    public void HoldingUpdatesDirectionAndExtendsCompensationWithoutRestartingTheTapWindow()
    {
        var gravity = new PushPullGravity();
        gravity.RecordForce(Vector3.right, 0d, 0.2f);
        gravity.RecordForce(Vector3.down, 1d, 0f);
        Assert.That(gravity.HelpfulGravity(Vector3.down, 1f), Is.EqualTo(Vector3.down));
        Assert.That(gravity.Weight(1d, 0f), Is.EqualTo(1f));
        Assert.That(gravity.Weight(1.01d, 0f), Is.Zero);
        Assert.That(gravity.Weight(1.16d, 0.15f), Is.Zero);
    }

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
