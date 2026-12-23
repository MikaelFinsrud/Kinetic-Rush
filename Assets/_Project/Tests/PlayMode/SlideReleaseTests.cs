using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class SlideReleaseTests
{
    private const BindingFlags k_Private = BindingFlags.NonPublic | BindingFlags.Instance;

    [TestCase(0.1f, 2f, 0f)]
    [TestCase(0.25f, 2f, 2f)]
    [TestCase(1.25f, 2f, 10f)]
    [TestCase(4.25f, 0f, 24f)]
    public void SlideCurveAddsDecelerationAfterDelay(float age, float baseFriction, float expected)
    {
        var player = new GameObject("Slide friction test");
        player.SetActive(false);
        try
        {
            var type = Type.GetType("KineticPlayerMotor, Assembly-CSharp", true);
            var motor = player.AddComponent(type);
            type.GetField("slideFriction", k_Private).SetValue(motor, baseFriction);
            type.GetField("_slideTimeBeforeFriction", k_Private).SetValue(motor, 0.25f);
            var state = type.GetField("_state", k_Private);
            var current = state.GetValue(motor);
            state.FieldType.GetField("IsSliding").SetValue(current, true);
            state.FieldType.GetField("SlideAge").SetValue(current, age);
            state.SetValue(motor, current);

            var friction = type.GetMethod("SlideSpeedAfterFriction", k_Private);
            float speed = (float)friction.Invoke(motor, new object[] { 60f });
            Assert.That(speed, Is.EqualTo(60f - expected * Time.fixedDeltaTime).Within(0.0001f));
        }
        finally
        {
            Object.DestroyImmediate(player);
        }
    }

    [TestCase(false)]
    [TestCase(true)]
    public void SlideRequiresGroundToStartAndSurvivesDropUnlessReleased(bool releaseInAir)
    {
        var player = new GameObject("Slide drop test");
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
            type.GetField("groundLayers", k_Private).SetValue(motor, (LayerMask)(1 << 8));
            type.GetField("groundCheckDistance", k_Private).SetValue(motor, 0.8f);
            type.GetField("_minimumSlideDuration", k_Private).SetValue(motor, 0f);
            type.GetField("slideCooldownTime", k_Private).SetValue(motor, 0.5f);
            var state = type.GetField("_state", k_Private);
            var cooldown = state.FieldType.GetField("SlideCooldownTimer");
            var sliding = type.GetProperty("Sliding");
            var groundedSlide = type.GetProperty("SlidingOnGround");

            void Step(float height, bool held)
            {
                player.transform.position = Vector3.up * height;
                Physics.SyncTransforms();
                var current = state.GetValue(motor);
                state.FieldType.GetField("SlideHeld").SetValue(current, held);
                state.SetValue(motor, current);
                type.GetMethod("CheckGround", k_Private).Invoke(motor, null);
                type.GetMethod("ApplyMovement", k_Private).Invoke(motor, null);
                type.GetMethod("ClearInput", k_Private).Invoke(motor, null);
            }

            body.linearVelocity = Vector3.forward * 20f;
            type.GetMethod("QueueSlide", k_Private).Invoke(motor, null);
            Step(2f, true);
            Assert.That(sliding.GetValue(motor), Is.False);
            type.GetMethod("QueueSlide", k_Private).Invoke(motor, null);
            Step(0f, true);
            Assert.That(groundedSlide.GetValue(motor), Is.True);

            floor.transform.position += Vector3.down * 4f;
            Step(0f, true);
            Assert.That(sliding.GetValue(motor), Is.True);
            Assert.That(groundedSlide.GetValue(motor), Is.False);
            Assert.That(body.linearVelocity.y, Is.LessThan(0f));
            Assert.That(cooldown.GetValue(state.GetValue(motor)), Is.EqualTo(0f));

            Step(-2f, !releaseInAir);
            Assert.That(sliding.GetValue(motor), Is.EqualTo(!releaseInAir));
            Assert.That(cooldown.GetValue(state.GetValue(motor)), Is.EqualTo(releaseInAir ? 0.5f : 0f));
            Step(-4f, !releaseInAir);
            Assert.That(groundedSlide.GetValue(motor), Is.EqualTo(!releaseInAir));
        }
        finally
        {
            Object.DestroyImmediate(player);
            Object.DestroyImmediate(floor);
            Cursor.lockState = cursorLock;
            Cursor.visible = cursorVisible;
        }
    }

    [TestCase(true, false)]
    [TestCase(false, true)]
    [TestCase(false, false)]
    public void MinimumDurationOnlyDelaysLowSpeedCancellation(bool recoverSpeed, bool releaseEarly)
    {
        var player = new GameObject("Slide threshold test");
        var cursorLock = Cursor.lockState;
        bool cursorVisible = Cursor.visible;
        try
        {
            var type = Type.GetType("KineticPlayerMotor, Assembly-CSharp", true);
            var motor = player.AddComponent(type);
            var body = player.GetComponent<Rigidbody>();
            float dt = Time.fixedDeltaTime;
            type.GetField("slideFriction", k_Private).SetValue(motor, 2f);
            type.GetField("_slideTimeBeforeFriction", k_Private).SetValue(motor, 2f * dt);
            type.GetField("minSlideSpeed", k_Private).SetValue(motor, 1f);
            type.GetField("slideBoost", k_Private).SetValue(motor, 0f);
            type.GetField("_minimumSlideDuration", k_Private).SetValue(motor, 3f * dt);
            type.GetField("_slideStopSpeed", k_Private).SetValue(motor, 2f);
            type.GetField("slideCooldownTime", k_Private).SetValue(motor, 0.5f);
            var state = type.GetField("_state", k_Private);
            var held = state.FieldType.GetField("SlideHeld");
            var cooldown = state.FieldType.GetField("SlideCooldownTimer");
            var movement = type.GetMethod("ApplyMovement", k_Private);
            var sliding = type.GetProperty("Sliding");
            var initial = state.GetValue(motor);
            state.FieldType.GetField("IsGrounded").SetValue(initial, true);
            held.SetValue(initial, true);
            state.SetValue(motor, initial);

            body.linearVelocity = Vector3.forward * 1.5f;
            type.GetMethod("QueueSlide", k_Private).Invoke(motor, null);
            movement.Invoke(motor, null);
            type.GetMethod("ClearInput", k_Private).Invoke(motor, null);
            Assert.That(cooldown.GetValue(state.GetValue(motor)), Is.EqualTo(0f));
            Assert.That(body.linearVelocity.z, Is.EqualTo(1.5f).Within(0.001f));
            movement.Invoke(motor, null);
            Assert.That(body.linearVelocity.z, Is.EqualTo(1.5f).Within(0.001f));
            Assert.That(sliding.GetValue(motor), Is.True);

            if (releaseEarly)
            {
                var active = state.GetValue(motor);
                held.SetValue(active, false);
                state.SetValue(motor, active);
            }
            movement.Invoke(motor, null);
            Assert.That(body.linearVelocity.z, Is.EqualTo(1.5f - 2f * dt).Within(0.001f));
            Assert.That(sliding.GetValue(motor), Is.EqualTo(!releaseEarly));

            if (recoverSpeed)
            {
                type.GetField("slideFriction", k_Private).SetValue(motor, 0f);
                type.GetField("_slideFrictionCurve", k_Private).SetValue(motor, AnimationCurve.Constant(0f, 1f, 0f));
                body.linearVelocity = Vector3.forward * 2f;
                for (int i = 0; i < Mathf.CeilToInt(2f / dt); i++)
                    movement.Invoke(motor, null);
                Assert.That(sliding.GetValue(motor), Is.True);
                body.linearVelocity = Vector3.forward * 1.99f;
            }
            if (!releaseEarly)
                movement.Invoke(motor, null);
            Assert.That(sliding.GetValue(motor), Is.False);
            Assert.That(cooldown.GetValue(state.GetValue(motor)), Is.EqualTo(0.5f));
        }
        finally
        {
            Object.DestroyImmediate(player);
            Cursor.lockState = cursorLock;
            Cursor.visible = cursorVisible;
        }
    }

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
            type.GetField("_slideTimeBeforeFriction", k_Private).SetValue(motor, 0f);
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
