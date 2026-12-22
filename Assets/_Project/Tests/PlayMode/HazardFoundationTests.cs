#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public sealed class HazardFoundationTests
{
    private static Type GameType(string name) => Type.GetType(name + ", Assembly-CSharp", true);

    private static void Set(Component component, string name, object value)
    {
        component.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(component, value);
    }

    [UnityTest]
    public IEnumerator BlackHoleUsesConfiguredRangeCurveAndCoreSize()
    {
        const string path = "Assets/_Project/Prefabs/Environment/Hazards/Black Hole.prefab";
        var player = new GameObject("Attraction test");
        var field = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
        var cursorLock = Cursor.lockState;
        bool visible = Cursor.visible;
        try
        {
            player.layer = LayerMask.NameToLayer("Player");
            var motor = player.AddComponent(GameType("KineticPlayerMotor"));
            motor.GetType().GetMethod("LockControls").Invoke(motor, new object[] { 2f });
            var body = player.GetComponent<Rigidbody>();
            var hole = field.GetComponent(GameType("BlackHole"));
            Set(hole, "_attractionRadius", 8f);
            Set(hole, "_attractionStrength", 20f);
            Set(hole, "_strengthCurve", AnimationCurve.Linear(0f, 1f, 1f, 0f));
            Set(hole, "_lethalCoreRadius", 1.5f);
            // OnValidate defers resizing until Update, which can run after the first physics tick.
            hole.GetType().GetMethod("ApplyRadii", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(hole, null);
            field.transform.position = Vector3.right * 10f;
            yield return null;
            yield return null;
            var tick = new WaitForFixedUpdate();
            yield return tick;
            Assert.That(body.linearVelocity.x, Is.Zero);
            Assert.That(field.GetComponent<SphereCollider>().radius, Is.EqualTo(8f));
            var core = field.GetComponentInChildren(GameType("Hazard")).GetComponent<SphereCollider>();
            Assert.That(core.bounds.extents.x, Is.EqualTo(1.5f).Within(0.001f));
            Assert.That(core.GetComponentInChildren<MeshRenderer>().bounds.extents.x,
                Is.EqualTo(core.bounds.extents.x).Within(0.01f));

            foreach (float distance in new[] { 6f, 3f })
            {
                field.transform.position = player.GetComponent<Collider>().bounds.center + Vector3.right * distance;
                yield return tick;
                yield return tick;
                float before = body.linearVelocity.x;
                yield return tick;
                float expected = 20f * (1f - distance / 8f) * Time.fixedDeltaTime;
                Assert.That(body.linearVelocity.x - before, Is.EqualTo(expected).Within(0.01f));
            }
        }
        finally
        {
            Object.DestroyImmediate(field);
            Object.DestroyImmediate(player);
            Cursor.lockState = cursorLock;
            Cursor.visible = visible;
        }
    }

    [UnityTest]
    public IEnumerator WindAddsOnlyTheConfiguredAccelerationAndStopsOnExit()
    {
        const string path = "Assets/_Project/Prefabs/Environment/Hazards/Wind.prefab";
        var player = new GameObject("Wind test player");
        var field = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
        var cursorLock = Cursor.lockState;
        bool visible = Cursor.visible;
        try
        {
            field.SetActive(false);
            field.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            var wind = field.GetComponent(GameType("WindVolume"));
            Set(wind, "_direction", Vector3.forward * 4f);
            Set(wind, "_strength", 12f);
            field.SetActive(true);
            player.layer = LayerMask.NameToLayer("Player");
            var motor = player.AddComponent(GameType("KineticPlayerMotor"));
            // Suppress steering and drag so the only horizontal change is wind.
            motor.GetType().GetMethod("LockControls").Invoke(motor, new object[] { 2f });
            var body = player.GetComponent<Rigidbody>();
            body.linearVelocity = Vector3.forward * 2f;
            var tick = new WaitForFixedUpdate();
            for (int i = 0; i < 4; i++) yield return tick;
            float before = body.linearVelocity.x;
            yield return tick;
            Assert.That(body.linearVelocity.x - before, Is.EqualTo(12f * Time.fixedDeltaTime).Within(0.001f));
            Assert.That(body.linearVelocity.z, Is.EqualTo(2f).Within(0.001f));
            var trails = (ParticleSystem)wind.GetType().GetField("_trails",
                BindingFlags.NonPublic | BindingFlags.Instance).GetValue(wind);
            Assert.That(trails.isPlaying, Is.True);
            Assert.That(trails.velocityOverLifetime.z.constant, Is.Positive);

            field.transform.position = Vector3.up * 100f;
            yield return tick;
            before = body.linearVelocity.x;
            yield return tick;
            Assert.That(body.linearVelocity.x, Is.EqualTo(before).Within(0.001f));
        }
        finally
        {
            Object.DestroyImmediate(field);
            Object.DestroyImmediate(player);
            Cursor.lockState = cursorLock;
            Cursor.visible = visible;
        }
    }

    [UnityTest]
    public IEnumerator TriggerLocksControlsWithoutBrakingAndRestartClearsPendingEffects()
    {
        var player = new GameObject("Player");
        var field = new GameObject("Field");
        var cursorLock = Cursor.lockState;
        bool visible = Cursor.visible;
        try
        {
            player.layer = LayerMask.NameToLayer("Player");
            var motor = player.AddComponent(GameType("KineticPlayerMotor"));
            var body = player.GetComponent<Rigidbody>();
            var locked = motor.GetType().GetProperty("ControlsLocked");
            var box = field.AddComponent<BoxCollider>();
            box.size = Vector3.one * 20f;
            box.isTrigger = true;
            var volume = field.AddComponent(GameType("HazardMotionVolume"));
            Set(volume, "_controlLockSeconds", 2f);
            Set(volume, "_velocityChange", Vector3.right * 10f);
            Set(volume, "_acceleration", Vector3.forward * 5f);

            yield return new WaitForFixedUpdate();
            Assert.That(locked.GetValue(motor), Is.True);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.That(body.linearVelocity.x, Is.EqualTo(10f).Within(0.001f));
            Assert.That(body.linearVelocity.y, Is.LessThan(0f));
            Assert.That(body.linearVelocity.z, Is.GreaterThan(0f));

            field.SetActive(false);
            motor.GetType().GetMethod("AddVelocityChange").Invoke(motor, new object[] { Vector3.up * 50f });
            motor.GetType().GetMethod("RestoreInitialState").Invoke(motor, null);
            Assert.That(locked.GetValue(motor), Is.False);
            yield return new WaitForFixedUpdate();
            Assert.That(body.linearVelocity.y, Is.LessThan(0f));
            Assert.That(body.linearVelocity.x, Is.LessThan(10f));
        }
        finally
        {
            Object.DestroyImmediate(field);
            Object.DestroyImmediate(player);
            Cursor.lockState = cursorLock;
            Cursor.visible = visible;
        }
    }

    [UnityTest]
    public IEnumerator CoinHitsSolidChildDisablesWholeHazardAndRestartRestoresIt()
    {
        var hazard = new GameObject("Destructible hazard");
        var manager = new GameObject("Restart");
        GameObject coin = null;
        try
        {
            var restart = manager.AddComponent(GameType("RestartLevelManager"));
            var target = hazard.AddComponent(GameType("CoinTarget"));
            hazard.AddComponent(GameType("OneShotBreak"));
            Set(target, "definition", AssetDatabase.LoadAssetAtPath<ScriptableObject>(
                "Assets/_Project/ScriptableObjects/Targets/BreakableHazard.asset"));
            var weakPoint = new GameObject("Weak point");
            weakPoint.transform.SetParent(hazard.transform, false);
            weakPoint.AddComponent<BoxCollider>().size = new Vector3(4f, 4f, 0.5f);
            var field = new GameObject("Danger");
            field.transform.SetParent(hazard.transform, false);
            var trigger = field.AddComponent<BoxCollider>();
            trigger.size = Vector3.one * 6f;
            trigger.isTrigger = true;
            field.AddComponent(GameType("HazardMotionVolume"));

            coin = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Project/Prefabs/PushPullTargets/Coin.prefab"), Vector3.back * 2f, Quaternion.identity);
            var projectile = coin.GetComponent(GameType("Coin"));
            projectile.GetType().GetMethod("Launch").Invoke(projectile, new object[] { Vector3.forward * 12f, 0f, null });
            yield return new WaitForFixedUpdate();
            Assert.That(hazard.activeSelf, Is.True, "The danger trigger must not break the hazard.");
            for (int i = 0; i < 30 && hazard.activeSelf; i++)
                yield return new WaitForFixedUpdate();
            Assert.That(field.activeInHierarchy, Is.False);
            restart.GetType().GetMethod("RestartLevel").Invoke(restart, null);
            Assert.That(field.activeInHierarchy, Is.True);
            Assert.That(weakPoint.activeInHierarchy, Is.True);
        }
        finally
        {
            if (coin != null) Object.DestroyImmediate(coin);
            Object.DestroyImmediate(hazard);
            Object.DestroyImmediate(manager);
        }
    }
}
#endif
