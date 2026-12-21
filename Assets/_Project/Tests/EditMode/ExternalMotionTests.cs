using KineticRush.Physics;
using NUnit.Framework;
using UnityEngine;

public sealed class ExternalMotionTests
{
    [Test]
    public void ContributionsStackAndAreConsumedOnce()
    {
        ExternalMotion motion = default;
        motion.AddVelocityChange(Vector3.up * 5f);
        motion.AddVelocityChange(Vector3.down);
        motion.AddAcceleration(Vector3.right * 8f);
        motion.AddAcceleration(Vector3.forward * 4f);

        Assert.That(motion.Consume(0.25f), Is.EqualTo(new Vector3(2f, 4f, 1f)));
        Assert.That(motion.Consume(0.25f), Is.EqualTo(Vector3.zero));
    }

    [Test]
    public void LockUsesLongestRemainingDurationAndDoesNotBlockExternalMotion()
    {
        ExternalMotion motion = default;
        motion.LockControls(2, 1f);
        motion.LockControls(2.25, 0.25f);
        motion.AddVelocityChange(Vector3.right);
        Assert.That(motion.Consume(0.02f), Is.EqualTo(Vector3.right));
        Assert.That(motion.ControlsLocked(2.75), Is.True);
        motion.LockControls(2.75, 1f);
        Assert.That(motion.ControlsLocked(3.5), Is.True);
        Assert.That(motion.ControlsLocked(3.75), Is.False);
    }
}
