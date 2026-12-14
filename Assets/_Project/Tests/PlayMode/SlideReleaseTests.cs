using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class SlideReleaseTests
{
    private const BindingFlags k_Private = BindingFlags.NonPublic | BindingFlags.Instance;

    [TestCase(5, 1, 0f, true)]
    [TestCase(5, 5, 2f, true)]
    [TestCase(5, 6, 0f, false)]
    [TestCase(0, 1, 0f, false)]
    public void ReleasedSlideKeepsFrictionAndJumpMomentumDuringGrace(
        int graceSteps, int jumpStep, float friction, bool keepMomentum)
    {
        var player = new GameObject("Slide test player");
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var cursorLock = Cursor.lockState;
        bool cursorVisible = Cursor.visible;
        try
        {
            floor.layer = 8;
            floor.transform.position = Vector3.down * 0.5f;
            floor.transform.localScale = new Vector3(10f, 1f, 10f);
            var type = Type.GetType("KineticPlayerMotor, Assembly-CSharp", true);
            var motor = player.AddComponent(type);
            var body = player.GetComponent<Rigidbody>();
            float dt = Time.fixedDeltaTime;
            type.GetField("groundLayers", k_Private).SetValue(motor, (LayerMask)(1 << 8));
            type.GetField("groundCheckDistance", k_Private).SetValue(motor, 0.8f);
            type.GetField("slideFriction", k_Private).SetValue(motor, friction);
            type.GetField("_slideReleaseGraceTime", k_Private).SetValue(motor, graceSteps * dt);
            var tick = type.GetMethod("FixedUpdate", k_Private);
            Physics.SyncTransforms();

            Vector3 velocity = Vector3.forward * 20f;
            body.linearVelocity = velocity;
            type.GetMethod("StartSlide", k_Private).Invoke(motor, new object[] { velocity, velocity, 20f });
            type.GetMethod("QueueSlideRelease", k_Private).Invoke(motor, null);
            tick.Invoke(motor, null);
            float releaseSpeed = body.linearVelocity.z;
            for (int i = 1; i < jumpStep; i++)
                tick.Invoke(motor, null);

            type.GetMethod("QueueJump", k_Private).Invoke(motor, null);
            tick.Invoke(motor, null);
            Assert.That(body.linearVelocity.y, Is.GreaterThan(0f));
            if (keepMomentum)
                Assert.That(body.linearVelocity.z, Is.EqualTo(releaseSpeed - jumpStep * friction * dt).Within(0.001f));
            else
                Assert.That(body.linearVelocity.z, Is.LessThanOrEqualTo(6f));
        }
        finally
        {
            Object.DestroyImmediate(player);
            Object.DestroyImmediate(floor);
            Cursor.lockState = cursorLock;
            Cursor.visible = cursorVisible;
        }
    }
}
