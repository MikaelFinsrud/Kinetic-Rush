using KineticRush.Physics;
using NUnit.Framework;
using UnityEngine;

public class PortalMappingTests
{
    [Test]
    public void ObliqueEntryPreservesSpeedAndRoundTrips()
    {
        var a = Quaternion.Euler(12, 33, 0);
        var b = Quaternion.Euler(90, 0, 42);
        var v = a * new Vector3(3, 4, -12);
        var result = PortalMapping.Rotation(a, b) * v;
        Assert.That(result.magnitude, Is.EqualTo(13).Within(.001f));
        Assert.That(Vector3.Distance(result, b * new Vector3(-3, 4, 12)), Is.LessThan(.001f));
        Assert.That(Vector3.Distance(PortalMapping.Rotation(b, a) * result, v), Is.LessThan(.001f));
    }

    [TestCase(1f, false)]
    [TestCase(1.25f, true)]
    [TestCase(1.5f, true)]
    public void CrossingUsesConfiguredRadius(float radius, bool expected)
    {
        var offset = Vector3.right * 1.25f;
        Assert.AreEqual(expected, PortalMapping.Crosses(offset + Vector3.forward,
            offset + Vector3.back, out _, radius));
    }

    [Test]
    public void SweptCrossingAcceptsBothSidesAndRejectsMisses()
    {
        var start = new Vector3(2, 0, 10);
        Assert.IsTrue(PortalMapping.Crosses(start, -start, out _));
        Assert.IsTrue(PortalMapping.Crosses(-start, start, out _));
        Assert.IsFalse(PortalMapping.Crosses(start, new Vector3(2, 0, -10), out _));
        Assert.IsFalse(PortalMapping.Crosses(start, start, out _));
        Assert.IsFalse(PortalMapping.Crosses(Vector3.zero, start, out _));
    }
}
