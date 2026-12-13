using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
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
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/PushPullTargets/Coin.prefab");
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
