using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public sealed class PushPullTargetLockTests
{
    [TestCase(0f, 1f, 0f)]
    [TestCase(0.5f, 1f, 45f)]
    [TestCase(1f, 1f, 90f)]
    [TestCase(1f, 0f, 0f)]
    [TestCase(1f, -1f, 0f)]
    public void MomentumRedirectPreservesSpeedAndRejectsBackwardTurns(float control, float directionX, float expectedTurn)
    {
        var velocity = new Vector3(0f, 6f, 20f);
        var direction = new Vector3(directionX, 2f, directionX > 0f ? 0f : directionX);
        var redirect = GameType("PlayerPushPull").GetMethod("CalculateRedirectVelocityChange",
            BindingFlags.Static | BindingFlags.NonPublic);
        var change = (Vector3)redirect.Invoke(null, new object[] { velocity, direction, control, 0f, 180f });
        Vector3 result = velocity + change;

        Assert.That(result.y, Is.EqualTo(6f));
        result.y = 0f;
        Assert.That(result.magnitude, Is.EqualTo(20f).Within(0.001f));
        Assert.That(Vector3.Angle(Vector3.forward, result), Is.EqualTo(expectedTurn).Within(0.001f));
    }

    [TestCase(0f, 45f, 0f)]
    [TestCase(0.5f, 45f, 22.5f)]
    [TestCase(1f, 90f, 90f)]
    [TestCase(1f, -45f, -45f)]
    public void VerticalMomentumRedirectPreservesSpeedAndHeading(float control, float targetPitch, float expectedPitch)
    {
        Vector3 velocity = Vector3.forward * 20f;
        Vector3 direction = Quaternion.AngleAxis(-targetPitch, Vector3.right) * Vector3.forward;
        direction.z = Mathf.Max(0f, direction.z);
        var redirect = GameType("PlayerPushPull").GetMethod("CalculateRedirectVelocityChange",
            BindingFlags.Static | BindingFlags.NonPublic);
        Vector3 result = velocity + (Vector3)redirect.Invoke(null, new object[] { velocity, direction, 0f, control, 180f });

        Assert.That(result.magnitude, Is.EqualTo(20f).Within(0.001f));
        Assert.That(result.x, Is.Zero.Within(0.001f));
        Assert.That(Mathf.Atan2(result.y, result.z) * Mathf.Rad2Deg, Is.EqualTo(expectedPitch).Within(0.001f));
    }

    [TestCase(90f, false, 0f)]
    [TestCase(360f, false, 180f)]
    [TestCase(180f, true, 0f)]
    [TestCase(360f, true, 180f)]
    public void RedirectHonorsTheConfiguredArc(float arc, bool vertical, float expectedTurn)
    {
        Vector3 velocity = (vertical ? Vector3.up : Vector3.forward) * 20f;
        var redirect = GameType("PlayerPushPull").GetMethod("CalculateRedirectVelocityChange",
            BindingFlags.Static | BindingFlags.NonPublic);
        var change = (Vector3)redirect.Invoke(null, new object[] { velocity, -velocity, 1f, 1f, arc });
        Vector3 result = velocity + change;

        Assert.That(result.magnitude, Is.EqualTo(20f).Within(0.001f));
        Assert.That(Vector3.Angle(velocity, result), Is.EqualTo(expectedTurn).Within(0.001f));
    }

    [TestCase(-3f, 0f, 4f, -3f)]
    [TestCase(-3f, -40f, 1f, -0.75f)]
    [TestCase(-3f, 40f, 4f, -3f)]
    [TestCase(3f, 0f, 4f, 3f)]
    [TestCase(3f, 40f, 1f, 0.75f)]
    public void SpeedCapPreservesForceDirection(float forceY, float velocityY, float expectedX, float expectedY)
    {
        var player = new GameObject("Player");
        var settings = ScriptableObject.CreateInstance(GameType("EnergySettingsSO"));
        try
        {
            player.SetActive(false);
            var body = player.AddComponent<Rigidbody>();
            var energy = player.AddComponent(GameType("PlayerEnergy"));
            Set(energy, "_settings", settings);
            var power = player.AddComponent(GameType("PlayerPushPull"));
            Set(power, "playerRb", body);
            Set(power, "pushPullSoftCapSpeed", 20f);
            Set(power, "minPushPullMultiplier", 0.25f);
            player.SetActive(true);
            body.linearVelocity = Vector3.up * velocityY;
            var calculate = power.GetType().GetMethod("CalculatePlayerForce", k_PrivateInstance);
            var force = (Vector3)calculate.Invoke(power, new object[] { new Vector3(4f, forceY, 0f) });
            Assert.That(force, Is.EqualTo(new Vector3(expectedX, expectedY, 0f)));
        }
        finally
        {
            Object.DestroyImmediate(player);
            Object.DestroyImmediate(settings);
        }
    }

    [UnityTest]
    public IEnumerator AirbornePowerKeepsAccelerationAlongTheForce(
        [Values(true, false)] bool pull, [Values(3f, -3f, 0f)] float height)
    {
        var player = new GameObject("Player");
        var cameraObject = new GameObject("Aim Camera");
        var target = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var settings = ScriptableObject.CreateInstance(GameType("EnergySettingsSO"));
        var cursorLock = Cursor.lockState;
        bool cursorVisible = Cursor.visible;
        try
        {
            var camera = cameraObject.AddComponent<Camera>();
            Vector3 direction = new Vector3(0f, height, 4f).normalized;
            target.transform.position = direction * (pull ? 20f : -20f);
            camera.transform.forward = target.transform.position;
            target.layer = 8;
            target.AddComponent(GameType("PushPullTarget"));
            player.SetActive(false);
            player.AddComponent(GameType("KineticPlayerMotor"));
            var body = player.GetComponent<Rigidbody>();
            var power = AddPower(player, camera, body, settings);
            player.SetActive(true);
            Set(power, pull ? "_pullPressedThisFrame" : "_pushPressedThisFrame", true);
            Physics.SyncTransforms();

            float dt = Time.fixedDeltaTime;
            float gravityAssist = Mathf.Max(0f, Vector3.Dot(Physics.gravity * 2f, direction)) * 0.5f;
            var nextStep = new WaitForFixedUpdate();
            for (int step = 1; step <= 2; step++)
            {
                // Run Unity's actual power, motor and physics order, including the step after release.
                yield return nextStep;
                Vector3 expected = direction * (25f + step * gravityAssist * dt);
                Assert.That((body.linearVelocity - expected).sqrMagnitude, Is.LessThan(0.0001f));
            }

            if (height == 0f)
            {
                for (int step = 2; step < Mathf.CeilToInt(0.4f / dt); step++)
                    yield return nextStep;
                Assert.That(body.linearVelocity.y, Is.LessThan(0f), "Gravity should resume after the tap.");
            }
        }
        finally
        {
            Object.DestroyImmediate(player);
            Cursor.lockState = cursorLock;
            Cursor.visible = cursorVisible;
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(cameraObject);
            Object.DestroyImmediate(settings);
        }
    }

    private static Component AddPower(GameObject player, Camera camera, Rigidbody body, ScriptableObject settings)
    {
        var energy = player.AddComponent(GameType("PlayerEnergy"));
        Set(energy, "_settings", settings);
        var power = player.AddComponent(GameType("PlayerPushPull"));
        Set(power, "playerRb", body);
        Set(power, "_playerCamera", camera);
        Set(power, "interactableMask", (LayerMask)(1 << 8));
        return power;
    }

    [TestCase(180f, true, true)]
    [TestCase(360f, true, false)]
    [TestCase(180f, false, false)]
    public void OnlyRearPullStartsFromRestBeforeApplyingForce(float arc, bool pull, bool reset)
    {
        var player = new GameObject("Player");
        var cameraObject = new GameObject("Aim Camera");
        var target = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var settings = ScriptableObject.CreateInstance(GameType("EnergySettingsSO"));
        var simulationMode = Physics.simulationMode;
        try
        {
            Physics.simulationMode = SimulationMode.Script;
            var camera = cameraObject.AddComponent<Camera>();
            target.transform.position = new Vector3(0f, 3f, -4f) * (pull ? 1f : -1f);
            camera.transform.forward = target.transform.position;
            target.layer = 8;
            target.AddComponent(GameType("PushPullTarget"));
            player.SetActive(false);
            var body = player.AddComponent<Rigidbody>();
            body.useGravity = false;
            var power = AddPower(player, camera, body, settings);
            Set(power, "_momentumRedirectArc", arc);
            player.SetActive(true);
            Vector3 initial = new Vector3(10f, 40f, 100f);
            body.linearVelocity = initial;
            Set(power, pull ? "_pullPressedThisFrame" : "_pushPressedThisFrame", true);
            Physics.SyncTransforms();
            Tick(power, camera);
            Assert.That(body.linearVelocity, Is.EqualTo(reset ? Vector3.zero : initial));
            Assert.That(body.GetAccumulatedForce().sqrMagnitude, Is.GreaterThan(0f));
            Physics.Simulate(Time.fixedDeltaTime);
            if (reset)
            {
                // The old speed must not diminish or redirect the new 25-unit impulse.
                Vector3 expected = new Vector3(0f, 15f, -20f);
                Assert.That((body.linearVelocity - expected).sqrMagnitude, Is.LessThan(0.0001f));

                // A held pull must not keep deleting momentum gained after the press.
                body.linearVelocity = initial;
                Set(power, "_pullHeld", true);
                Tick(power, camera);
                Assert.That(body.linearVelocity, Is.EqualTo(initial));
            }
        }
        finally
        {
            Physics.simulationMode = simulationMode;
            Object.DestroyImmediate(player);
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(cameraObject);
            Object.DestroyImmediate(settings);
        }
    }

    [TestCase(true, true)]
    [TestCase(true, false)]
    [TestCase(false, true)]
    [TestCase(false, false)]
    public void ActiveTargetSurvivesLookingAwayAndClearsOnReleaseAndRange(bool push, bool startWithImpulse)
    {
        var cameraObject = new GameObject("Aim Camera");
        var player = new GameObject("Player");
        var first = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var second = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var settings = ScriptableObject.CreateInstance(GameType("EnergySettingsSO"));

        try
        {
            Camera camera = cameraObject.AddComponent<Camera>();
            cameraObject.tag = "MainCamera";
            first.transform.position = Vector3.forward * 5;
            second.transform.position = Vector3.right * 5;
            first.layer = 8;
            second.layer = 8;

            Rigidbody targetBody = first.AddComponent<Rigidbody>();
            targetBody.isKinematic = true;
            targetBody.centerOfMass = new Vector3(0, 0.2f, 0);
            Component firstTarget = first.AddComponent(GameType("PushPullTarget"));
            Component secondTarget = second.AddComponent(GameType("PushPullTarget"));

            player.SetActive(false);
            Rigidbody body = player.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.centerOfMass = new Vector3(0, -0.25f, 0);
            Component energy = player.AddComponent(GameType("PlayerEnergy"));
            Set(energy, "_settings", settings);
            Component pushPull = player.AddComponent(GameType("PlayerPushPull"));
            Set(pushPull, "playerRb", body);
            Set(pushPull, "energy", energy);
            Set(pushPull, "interactableMask", (LayerMask)(1 << 8));
            player.SetActive(true);

            Physics.SyncTransforms();
            Tick(pushPull, camera);
            var line = player.GetComponentInChildren<LineRenderer>();
            Assert.That(line, Is.Not.Null);
            Assert.That(line.enabled, Is.True);
            Assert.That(line.startColor, Is.EqualTo(Color.white));
            AssertCameraAnchor(camera, line);
            Assert.That(line.GetPosition(1), Is.EqualTo(targetBody.worldCenterOfMass));

            string held = push ? "_pushHeld" : "_pullHeld";
            Set(pushPull, push ? "_pushPressedThisFrame" : "_pullPressedThisFrame", startWithImpulse);
            Set(pushPull, held, true);
            Tick(pushPull, camera);
            Color activeColor = push ? Color.red : Color.blue;
            Assert.That(line.startColor, Is.EqualTo(activeColor));

            cameraObject.transform.forward = Vector3.right;
            cameraObject.transform.position += Vector3.right * 0.25f;
            first.transform.position += Vector3.up * 0.35f;
            CameraRenderEvent.Begin(camera);
            AssertCameraAnchor(camera, line);
            Assert.That(line.GetPosition(1), Is.EqualTo(first.transform.position + targetBody.centerOfMass));

            Tick(pushPull, camera);
            Assert.That(Get(pushPull, "_currentTarget"), Is.SameAs(firstTarget));
            AssertCameraAnchor(camera, line);
            Assert.That(line.GetPosition(1), Is.EqualTo(first.transform.position + targetBody.centerOfMass));
            Assert.That(line.startColor, Is.EqualTo(activeColor));

            Set(energy, "_current", 0f);
            Tick(pushPull, camera);
            Tick(pushPull, camera);
            Assert.That(Get(pushPull, "_currentTarget"), Is.SameAs(firstTarget));
            Assert.That(line.startColor, Is.EqualTo(Color.white));

            Set(energy, "_current", 100f);
            Tick(pushPull, camera);
            Assert.That(Get(pushPull, "_currentTarget"), Is.SameAs(firstTarget));
            Assert.That(line.startColor, Is.EqualTo(activeColor));

            Set(pushPull, held, false);
            Tick(pushPull, camera);
            Assert.That(Get(pushPull, "_currentTarget"), Is.SameAs(secondTarget));
            Assert.That(line.startColor, Is.EqualTo(Color.white));
            Assert.That(line.GetPosition(1), Is.EqualTo(second.GetComponent<Collider>().bounds.center));

            Set(pushPull, held, true);
            Tick(pushPull, camera);
            Assert.That(line.startColor, Is.EqualTo(activeColor));
            second.transform.position = Vector3.right * 40;
            Physics.SyncTransforms();
            Tick(pushPull, camera);
            Assert.That(Get(pushPull, "_currentTarget"), Is.Null);
            Assert.That(line.enabled, Is.False);
        }
        finally
        {
            Object.DestroyImmediate(player);
            Object.DestroyImmediate(first);
            Object.DestroyImmediate(second);
            Object.DestroyImmediate(cameraObject);
            Object.DestroyImmediate(settings);
        }
    }

#if UNITY_EDITOR
    [TestCase(false, true)]
    [TestCase(true, true)]
    [TestCase(false, false)]
    [TestCase(true, false)]
    [TestCase(false, false, true)]
    [TestCase(true, true, true)]
    [TestCase(true, true, false, "Both", "Disabled", true)]
    [TestCase(false, true, false, "Disabled", "Both", false)]
    [TestCase(true, false, false, "Pull", "Push", true)]
    public void ForceLightsHandAndTargetUntilRelease(bool pull, bool impulse, bool targetOnlyHold = false,
        string left = null, string right = null, bool useLeft = false)
    {
        var player = new GameObject("Player");
        var cameraObject = new GameObject("Aim Camera");
        var target = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var settings = ScriptableObject.CreateInstance(GameType("EnergySettingsSO"));
        try
        {
            var camera = cameraObject.AddComponent<Camera>();
            target.transform.position = Vector3.forward * 6f;
            target.layer = 8;
            target.AddComponent(GameType("PushPullTarget"));
            player.SetActive(false);
            var power = AddPower(player, camera, player.AddComponent<Rigidbody>(), settings);
            player.SetActive(true);
            cameraObject.SetActive(false);
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Camera/Main Camera.prefab");
            var hands = Object.Instantiate(prefab.transform.Find("Hands"), camera.transform, false);
            var feedback = hands.GetComponent(GameType("PlayerPushPullVisualSound"));
            Set(feedback, "playerPushPull", power);
            if (left == null)
                useLeft = !pull;
            else
            {
                SetHandRole(Get(feedback, "_leftHand"), left);
                SetHandRole(Get(feedback, "_rightHand"), right);
            }
            if (targetOnlyHold)
            {
                var hold = Get(feedback, "_continuousForce");
                var fields = hold.GetType();
                fields.GetField("_handScale", k_PrivateInstance).SetValue(hold, 0f);
                fields.GetField("_density", k_PrivateInstance).SetValue(hold, 12);
                fields.GetField("_glowSize", k_PrivateInstance).SetValue(hold, 0f);
                fields.GetField("_lifetime", k_PrivateInstance).SetValue(hold, 3f);
            }
            var cameraPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Camera/VCam_Player.prefab");
            var vcam = Object.Instantiate(cameraPrefab, camera.transform, false);
            var shake = vcam.GetComponent(GameType("PushPullImpulseShake"));
            var owner = shake.GetType().GetProperty("ComponentOwner").GetValue(shake);
            owner.GetType().GetProperty("Follow").SetValue(owner, player.transform);
            cameraObject.SetActive(true);
            Physics.SyncTransforms();
            Set(power, pull ? "_pullHeld" : "_pushHeld", true);
            Set(power, pull ? "_pullPressedThisFrame" : "_pushPressedThisFrame", impulse);
            Tick(power, camera);
            var render = feedback.GetType().GetMethod("LateUpdate", k_PrivateInstance);
            var animator = hands.GetComponent<Animator>();
            animator.Update(0f);
            animator.Update(0.1f);
            animator.Update(0.3f);
            render.Invoke(feedback, null);
            Assert.That(animator.GetCurrentAnimatorStateInfo(useLeft ? 0 : 1).IsName(pull ? "Pull" : "Push"), Is.True);
            Assert.That(animator.GetCurrentAnimatorStateInfo(useLeft ? 1 : 0).IsName("Idle"), Is.True);

            var systems = Array.FindAll(hands.GetComponentsInChildren<ParticleSystem>(),
                system => system.name is "Left Hand Sparks" or "Right Hand Sparks" or "Target Sparks");
            Assert.That(systems.Length, Is.EqualTo(3));
            Assert.That((float)Get(shake, "_startedAt"), Is.EqualTo(impulse ? Time.time : float.NegativeInfinity));
            var particles = new ParticleSystem.Particle[128];
            foreach (var system in systems)
            {
                int count = system.GetParticles(particles);
                if (system.name == (useLeft ? "Right Hand Sparks" : "Left Hand Sparks"))
                {
                    Assert.That(count, Is.Zero);
                    continue;
                }
                if (system.name != "Target Sparks")
                    Assert.That(system.transform.localPosition.x * (useLeft ? -1f : 1f), Is.Positive);
                if (targetOnlyHold && !impulse)
                {
                    if (system.name != "Target Sparks")
                    {
                        Assert.That(count, Is.Zero);
                        continue;
                    }
                    Assert.That(count, Is.InRange(12, 24));
                    Assert.That(particles[0].startLifetime, Is.InRange(0.449f, 1.081f));
                }
                else
                    Assert.That(count, Is.InRange(impulse ? 64 : 1, impulse ? 128 : 20));
                Assert.That(system.GetComponentInChildren<MeshRenderer>().enabled, Is.EqualTo(impulse));
                var color = particles[0].startColor;
                Assert.That(color.b > color.r, Is.EqualTo(pull));
            }
            Assert.That(hands.Find("Target Sparks").position.z, Is.InRange(5.4f, 5.5f));

            Set(power, pull ? "_pullHeld" : "_pushHeld", false);
            Tick(power, camera);
            render.Invoke(feedback, null);
            animator.Update(0f);
            animator.Update(0.25f);
            animator.Update(0.01f);
            Assert.That(animator.GetCurrentAnimatorStateInfo(useLeft ? 0 : 1).IsName("Idle"), Is.True);
            foreach (var system in systems)
                system.Simulate(1.2f, false, false);
            render.Invoke(feedback, null);
            foreach (var system in systems)
                Assert.That(system.particleCount, Is.Zero);
        }
        finally
        {
            Object.DestroyImmediate(cameraObject);
            Object.DestroyImmediate(player);
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(settings);
        }
    }

    private static void SetHandRole(object hand, string value)
    {
        var role = hand.GetType().GetField("_role", k_PrivateInstance);
        role.SetValue(hand, Enum.Parse(role.FieldType, value));
    }

    [TestCase(true, false)]
    [TestCase(false, false)]
    [TestCase(true, true)]
    [TestCase(false, true)]
    public void CoinShotOverridesHeldActionAndReturnsImpulseOnGroundContact(bool wasPushing, bool holdShot)
    {
        var player = new GameObject("Player");
        var cameraObject = new GameObject("Aim Camera");
        var previous = new GameObject("Previous target");
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var simulationMode = Physics.simulationMode;
        var settings = ScriptableObject.CreateInstance(GameType("EnergySettingsSO"));
        Component shooter = null;
        try
        {
            var camera = cameraObject.AddComponent<Camera>();
            Physics.simulationMode = SimulationMode.Script;
            camera.transform.forward = Vector3.down;
            previous.transform.position = Vector3.forward;
            floor.transform.position = Vector3.down * 2.5f;
            floor.transform.localScale = new Vector3(10f, 1f, 10f);
            var target = previous.AddComponent(GameType("PushPullTarget"));
            player.SetActive(false);
            var body = player.AddComponent<Rigidbody>();
            body.useGravity = false;
            var energy = player.AddComponent(GameType("PlayerEnergy"));
            Set(energy, "_settings", settings);
            var power = player.AddComponent(GameType("PlayerPushPull"));
            Set(power, "playerRb", body);
            Set(power, "_playerCamera", camera);
            Set(power, "baseImpulseStrength", 10f);
            shooter = player.AddComponent(GameType("CoinShooter"));
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/PushPullTargets/Coin.prefab");
            Set(shooter, "_coinPrefab", prefab.GetComponent(GameType("Coin")));
            Set(shooter, "_muzzle", previous.transform);
            player.SetActive(true);
            Set(energy, "_current", 100f);
            Set(power, "_currentTarget", target);
            Set(power, wasPushing ? "_isPushing" : "_isPulling", true);
            Set(power, wasPushing ? "_pushHeld" : "_pullHeld", true);
            int stops = 0;
            power.GetType().GetEvent(wasPushing ? "OnStopPush" : "OnStopPull")
                .AddEventHandler(power, (Action)(() => stops++));

            Set(shooter, "_shotHeld", holdShot);
            shooter.GetType().GetMethod("Shoot").Invoke(shooter, null);
            Tick(power, camera);
            var coin = (Component)Get(shooter, "_currentCoin");
            Assert.That(stops, Is.EqualTo(1));
            Assert.That(Get(power, "_currentTarget"), Is.SameAs(Get(coin, "_pushPullTarget")));
            Assert.That(Get(coin, "_canImpulseBackToPlayer"), Is.True);
            var coinBody = coin.GetComponent<Rigidbody>();
            var impulse = coinBody.GetAccumulatedForce() * Time.fixedDeltaTime;
            Assert.That((impulse - Vector3.down * 10f).sqrMagnitude, Is.LessThan(0.0001f));

            // Simulate a hit after the regular mouse push buffer has expired.
            Set(coin, "_reactionDeadline", -1f);
            camera.transform.forward = Vector3.right;
            Physics.SyncTransforms();
            Physics.Simulate(Time.fixedDeltaTime);
            var stepCoin = coin.GetType().GetMethod("FixedUpdate", k_PrivateInstance);
            stepCoin.Invoke(coin, null);
            Assert.That(coinBody.position.y, Is.EqualTo(-1.98f).Within(0.01f));
            Assert.That(body.GetAccumulatedForce().y, Is.GreaterThan(0f));
            Vector3 reaction = body.GetAccumulatedForce();
            stepCoin.Invoke(coin, null);
            Assert.That(body.GetAccumulatedForce(), Is.EqualTo(reaction));
            Tick(power, camera);
            if (holdShot)
            {
                Assert.That(coinBody.constraints, Is.EqualTo(RigidbodyConstraints.FreezePosition));
                Assert.That(body.GetAccumulatedForce().y, Is.GreaterThan(reaction.y));
                Assert.That(Get(power, "_isPushing"), Is.True);
                Assert.That((float)Get(energy, "_current"), Is.LessThan(80f));
                Vector3 contactPosition = coinBody.position;
                for (int i = 0; i < 5; i++)
                {
                    Physics.Simulate(Time.fixedDeltaTime);
                    stepCoin.Invoke(coin, null);
                    Tick(power, camera);
                    Assert.That(coinBody.constraints, Is.EqualTo(RigidbodyConstraints.FreezePosition));
                    Assert.That((coinBody.position - contactPosition).sqrMagnitude, Is.LessThan(0.0001f));
                }
            }
            else
            {
                Assert.That(Get(energy, "_current"), Is.EqualTo(80f));
            }
            Set(shooter, "_shotHeld", false);
            Tick(power, camera);
            Assert.That(coinBody.constraints, Is.EqualTo(RigidbodyConstraints.None));
            Assert.That(Get(power, "_isPushing"), Is.False);
            Assert.That(Get(power, "_isPulling"), Is.False);
        }
        finally
        {
            Physics.simulationMode = simulationMode;
            Object.DestroyImmediate(floor);
            if (shooter != null && Get(shooter, "_currentCoin") is Component coin)
                Object.DestroyImmediate(coin.gameObject);
            Object.DestroyImmediate(player);
            Object.DestroyImmediate(previous);
            Object.DestroyImmediate(cameraObject);
            Object.DestroyImmediate(settings);
        }
    }

    [UnityTest]
    public IEnumerator MetalTargetsFlashWithoutMaterialEmissionAndKeepSparksOnTheVisibleFace()
    {
        var type = GameType("PushPullTarget");
        var sparks = type.GetMethod("GetSparkPosition", k_PrivateInstance);
        var block = new MaterialPropertyBlock();
        int emission = Shader.PropertyToID("_KineticHighlight");
        foreach (string suffix in new[] { "", "Anchored", "AnchoredGround", "FlatAnchored", "Coin" })
        {
            string name = suffix == "Coin" ? suffix : "PushPullTargetCube" + suffix;
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Project/Prefabs/PushPullTargets/" + name + ".prefab");
            var instance = Object.Instantiate(prefab, Vector3.up * 100f, Quaternion.Euler(25f, 40f, 0f));
            try
            {
                var target = instance.GetComponent(type);
                var renderer = instance.GetComponent<MeshRenderer>();
                var mesh = instance.GetComponent<MeshFilter>().sharedMesh;
                Assert.That(renderer.sharedMaterials.Length, Is.EqualTo(mesh.subMeshCount), name);
                foreach (var material in renderer.sharedMaterials)
                {
                    Assert.That(material.IsKeywordEnabled("_EMISSION"), Is.False, name);
                    Assert.That(material.GetFloat("_Metallic"), Is.GreaterThan(0.5f), name);
                }

                Vector3 eye = instance.transform.position + instance.transform.up * 6f;
                Vector3 point = (Vector3)sparks.Invoke(target, new object[] { eye });
                float height = Vector3.Dot(point - instance.transform.position, instance.transform.up);
                float face = mesh.bounds.max.y * instance.transform.localScale.y;
                Assert.That(height, Is.EqualTo(face + 0.04f).Within(0.025f), name);

                type.GetMethod("Target").Invoke(target, null);
                yield return new WaitForSeconds(0.25f);
                renderer.GetPropertyBlock(block);
                Color highlight = block.GetColor(emission);
                Assert.That(highlight.g, Is.GreaterThan(highlight.b), name);
                foreach (bool push in new[] { true, false })
                {
                    type.GetMethod("RegisterImpulse").Invoke(target, new object[] { push });
                    renderer.GetPropertyBlock(block);
                    Color flash = block.GetColor(emission);
                    Assert.That(push ? flash.r : flash.b, Is.GreaterThan(flash.g), name);
                }
                type.GetMethod("Untarget").Invoke(target, null);
                yield return new WaitForSeconds(0.25f);
                renderer.GetPropertyBlock(block);
                Assert.That(block.GetColor(emission).maxColorComponent, Is.Zero, name);
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }
    }
    [UnityTest]
    public IEnumerator HighlightRendersOnUnlitChildWithoutChangingSharedMaterial()
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            Assert.Ignore("Requires a graphics device for pixel readback.");

        var root = new GameObject("Target");
        var child = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var other = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var cameraObject = new GameObject("Highlight Test Camera");
        var camera = cameraObject.AddComponent<Camera>();
        var shared = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        var texture = new RenderTexture(64, 32, 24);
        var pixels = new Texture2D(64, 32);
        var previous = RenderTexture.active;
        try
        {
            camera.enabled = false;
            camera.orthographic = true;
            camera.orthographicSize = 1f;
            camera.targetTexture = texture;
            camera.transform.position = Vector3.up * 1000f;
            root.transform.position = camera.transform.position + Vector3.forward * 4f;
            child.transform.SetParent(root.transform, false);
            child.transform.localPosition = Vector3.left;
            other.transform.position = root.transform.position + Vector3.right;
            shared.color = Color.black;
            var renderer = child.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = shared;
            other.GetComponent<MeshRenderer>().sharedMaterial = shared;
            var overrides = new MaterialPropertyBlock();
            int baseColor = Shader.PropertyToID("_BaseColor");
            overrides.SetColor(baseColor, Color.blue);
            renderer.SetPropertyBlock(overrides, 0);
            uint layers = renderer.renderingLayerMask;
            var visuals = (Behaviour)root.AddComponent(GameType("PushPullTargetVisuals"));
            var target = root.GetComponent(GameType("PushPullTarget"));
            target.GetType().GetMethod("Target").Invoke(target, null);
            yield return new WaitForSeconds(0.25f);

            camera.Render();
            RenderTexture.active = texture;
            pixels.ReadPixels(new Rect(0, 0, 64, 32), 0, 0);
            Assert.That(pixels.GetPixel(16, 16).r, Is.GreaterThan(0.5f));
            Assert.That(pixels.GetPixel(48, 16).r, Is.LessThan(0.1f));
            Assert.That(renderer.sharedMaterial, Is.SameAs(shared));
            visuals.enabled = false;
            Assert.That(renderer.renderingLayerMask, Is.EqualTo(layers));
            renderer.GetPropertyBlock(overrides, 0);
            Assert.That(overrides.GetColor(baseColor), Is.EqualTo(Color.blue));
            camera.Render();
            RenderTexture.active = texture;
            pixels.ReadPixels(new Rect(0, 0, 64, 32), 0, 0);
            Assert.That(pixels.GetPixel(16, 16).r, Is.LessThan(0.1f));
            Assert.That(pixels.GetPixel(16, 16).b, Is.GreaterThan(0.5f));
        }
        finally
        {
            RenderTexture.active = previous;
            camera.targetTexture = null;
            Object.DestroyImmediate(cameraObject);
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(other);
            Object.DestroyImmediate(shared);
            Object.DestroyImmediate(texture);
            Object.DestroyImmediate(pixels);
        }
    }
#endif

    private static void AssertCameraAnchor(Camera camera, LineRenderer line)
    {
        Vector3 viewportPoint = camera.WorldToViewportPoint(line.GetPosition(0));
        Assert.That(viewportPoint.x, Is.EqualTo(0.5f).Within(0.001f));
        Assert.That(viewportPoint.y, Is.LessThan(0f));
        Assert.That(viewportPoint.z, Is.GreaterThan(camera.nearClipPlane));
    }

    // Gameplay scripts are in Unity's predefined Assembly-CSharp assembly.
    private static Type GameType(string name) => Type.GetType(name + ", Assembly-CSharp", true);

    private const BindingFlags k_PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

    private static void Set(Component component, string name, object value) =>
        component.GetType().GetField(name, k_PrivateInstance).SetValue(component, value);

    private static object Get(Component component, string name) =>
        component.GetType().GetField(name, k_PrivateInstance).GetValue(component);

    private static void Tick(Component component, Camera camera)
    {
        component.GetType().GetMethod("FixedUpdate", k_PrivateInstance).Invoke(component, null);
        CameraRenderEvent.Begin(camera);
    }

    private abstract class CameraRenderEvent : RenderPipeline
    {
        public static void Begin(Camera camera) => BeginCameraRendering(default, camera);
    }
}
