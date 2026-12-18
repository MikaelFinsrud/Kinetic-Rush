using KineticRush.Physics;
using NUnit.Framework;
using UnityEngine;

public sealed class CombatMathTests
{
    [TestCase(.399f, ArmorSlots.Legs)]
    [TestCase(.4f, ArmorSlots.Body)]
    [TestCase(.8f, ArmorSlots.Head)]
    public void ArmorCoversWholeRegion(float height, ArmorSlots expected)
    {
        Assert.That(CombatMath.Region(height, .4f, .8f), Is.EqualTo(expected));
    }

    [TestCase(3, 0)]
    [TestCase(0, -5)]
    [TestCase(1, -7)]
    public void LeadMeetsMovingTarget(float horizontal, float longitudinal)
    {
        var offset = Vector3.forward * 20;
        var velocity = new Vector3(horizontal, 0, longitudinal);
        var lead = CombatMath.Intercept(offset, velocity, 5);
        Assert.That((lead - offset - velocity * (lead.magnitude / 5)).magnitude, Is.LessThan(.001f));
    }

    [Test]
    public void UnreachableTargetFallsBackToDirectAim()
    {
        Assert.That(CombatMath.Intercept(Vector3.forward, Vector3.right * 10, 5), Is.EqualTo(Vector3.forward));
    }
}
