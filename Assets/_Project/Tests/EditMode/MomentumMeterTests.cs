using KineticRush.Physics;
using NUnit.Framework;

public sealed class MomentumMeterTests
{
    private MomentumMeter _meter;
    private void Step(float speed, float seconds = 1f) =>
        _meter.Tick(speed, seconds, 10f, 30f, 5f, 25f, 2f, 12f);

    [SetUp]
    public void Reset() => _meter = default;

    [Test]
    public void SpeedInterpolatesBothWaysAndCapsAtMax()
    {
        Assert.That(_meter.TryActivate(2f), Is.False);
        Step(40f);
        Step(20f);
        Step(10f);
        Assert.That(_meter.Fill, Is.EqualTo(0.4f).Within(0.0001f));
        Step(5f);
        Step(0f);
        Assert.That(_meter.Fill, Is.EqualTo(0.21f).Within(0.0001f));
        Step(0f, 10f);
        Assert.That(_meter.Fill, Is.Zero);
    }

    [Test]
    public void ReadySurvivesStoppingAndActiveCannotRechargeOrExtend()
    {
        Step(30f, 4f);
        Step(0f, 100f);
        Assert.That(_meter.Ready && _meter.TryActivate(2f), Is.True);
        Step(50f);
        Assert.That(_meter.Fill, Is.EqualTo(0.5f));
        Assert.That(_meter.TryActivate(2f), Is.False);
        Step(50f);
        Assert.That(_meter.Active || _meter.Ready, Is.False);
        Assert.That(_meter.Fill, Is.Zero);
    }
}
