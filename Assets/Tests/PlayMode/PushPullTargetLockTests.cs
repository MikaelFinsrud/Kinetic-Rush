using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

public sealed class PushPullTargetLockTests
{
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
