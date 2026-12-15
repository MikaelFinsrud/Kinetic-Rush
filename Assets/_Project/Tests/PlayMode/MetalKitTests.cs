#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public sealed class MetalKitTests
{
    private const string k_Metal = "Assets/_Project/Prefabs/PushPullTargets/Metal/";
    private static Type GameType(string name) => Type.GetType(name + ", Assembly-CSharp", true);

    [Test]
    public void MetalPrefabsHaveTargetingCollisionAndCorrectBodyType()
    {
        var targetType = GameType("PushPullTarget");
        var visuals = GameType("PushPullTargetVisuals");
        var reset = GameType("ResettableRigidbody");
        foreach (string group in new[] { "Fixed", "Loose", "Suspended" })
        {
            var ids = AssetDatabase.FindAssets("t:Prefab", new[] { k_Metal + group });
            Assert.That(ids, Is.Not.Empty, group);
            foreach (string id in ids)
            {
                string path = AssetDatabase.GUIDToAssetPath(id);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var target = prefab.GetComponentInChildren(targetType);
                Assert.That(target, Is.Not.Null, path);
                Assert.That(target.GetComponent(visuals), Is.Not.Null, path);
                Assert.That(target.gameObject.layer, Is.EqualTo(LayerMask.NameToLayer("PushPullGround")), path);
                Assert.That(target.GetComponent<Collider>().enabled, Is.True, path);
                foreach (Component part in prefab.GetComponentsInChildren(targetType, true))
                {
                    var child = part.transform.Find("Aim Hitbox");
                    Assert.That(child, Is.Not.Null, path);
                    var aim = child.GetComponent<BoxCollider>();
                    Assert.That(aim.enabled && aim.isTrigger, Is.True, path);
                    Assert.That(aim.excludeLayers.value, Is.EqualTo(-1), path);
                    Assert.That(child.gameObject.layer, Is.EqualTo(LayerMask.NameToLayer("PushPullNoGround")), path);
                    for (int axis = 0; axis < 3; axis++)
                        Assert.That(aim.size[axis] * Mathf.Abs(child.lossyScale[axis]), Is.GreaterThanOrEqualTo(1.999f), path);
                }
                string kind = targetType.GetProperty("Kind").GetValue(target).ToString();
                if (group == "Fixed")
                {
                    Assert.That(kind, Is.EqualTo("GenericAlwaysAnchored"), path);
                    Assert.That(target.GetComponent<Rigidbody>(), Is.Null, path);
                    continue;
                }

                Assert.That(kind, Is.EqualTo(group == "Suspended" ? "Suspended" : "GenericLoose"), path);
                Assert.That(target.GetComponent<Rigidbody>().isKinematic, Is.False, path);
                Assert.That(target.GetComponent(reset), Is.Not.Null, path);
                if (group == "Suspended")
                    Assert.That(prefab.GetComponentsInChildren<ConfigurableJoint>().Any(j => j.connectedBody && j.connectedBody.isKinematic), Is.True, path);
            }
        }
    }

    [Test]
    public void NearMissSelectsLooseMetalButRespectsWallsAndDirectHits()
    {
        var player = new GameObject("Test player");
        player.SetActive(false);
        var actor = new GameObject("Active player body");
        var pot = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(k_Metal + "Loose/Loose - Pot 03.prefab"));
        var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
        try
        {
            var origin = Vector3.up * 500f;
            player.transform.position = origin;
            var camera = player.AddComponent<Camera>();
            actor.transform.position = origin;
            var body = actor.AddComponent<Rigidbody>();
            body.isKinematic = true;
            var power = player.AddComponent(GameType("PlayerPushPull"));
            void Set(string name, object value) => power.GetType()
                .GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(power, value);
            Set("playerRb", body);
            Set("_playerCamera", camera);
            Set("interactableMask", (LayerMask)LayerMask.GetMask("PushPullGround", "PushPullNoGround"));
            Set("environmentMask", (LayerMask)LayerMask.GetMask("Walls"));
            Component Aim()
            {
                Physics.SyncTransforms();
                var args = new object[] { null };
                power.GetType().GetMethod("TryGetBestTarget").Invoke(power, args);
                return (Component)args[0];
            }

            pot.transform.position = origin + new Vector3(.8f, 0, 8);
            block.transform.position = origin + new Vector3(.4f, 0, 4);
            block.layer = LayerMask.NameToLayer("Walls");
            Assert.That(Aim(), Is.Null);
            block.SetActive(false);
            Assert.That(Aim(), Is.SameAs(pot.GetComponent(GameType("PushPullTarget"))));
            Assert.That(Physics.Raycast(origin, Vector3.forward, 12f,
                LayerMask.GetMask("PushPullGround", "PushPullNoGround"), QueryTriggerInteraction.Ignore), Is.False);

            block.transform.position = origin + new Vector3(.95f, 0, 14);
            block.transform.localScale = Vector3.one * 2;
            block.layer = LayerMask.NameToLayer("PushPullGround");
            var direct = block.AddComponent(GameType("PushPullTarget"));
            block.SetActive(true);
            Assert.That(Aim(), Is.SameAs(direct));
        }
        finally
        {
            Object.DestroyImmediate(block);
            Object.DestroyImmediate(pot);
            Object.DestroyImmediate(actor);
            Object.DestroyImmediate(player);
        }
    }

    [Test]
    public void ForceDirectionFollowsOffsetAimBoxUnlessLocalPointIsEnabled()
    {
        var pot = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(k_Metal + "Loose/Loose - Pot 03.prefab"));
        var player = new GameObject("Test player");
        player.SetActive(false);
        var actor = new GameObject("Player body");
        try
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var body = actor.AddComponent<Rigidbody>();
            var power = player.AddComponent(GameType("PlayerPushPull"));
            power.GetType().GetField("playerRb", flags).SetValue(power, body);
            var target = pot.GetComponent(GameType("PushPullTarget"));
            var box = pot.transform.Find("Aim Hitbox").GetComponent<BoxCollider>();
            box.center = Vector3.up * .75f;
            pot.transform.position = Vector3.forward * 6f;
            void Check(Vector3 expected)
            {
                Physics.SyncTransforms();
                var direction = (Vector3)power.GetType().GetMethod("CalculateTargetDir", flags)
                    .Invoke(power, new object[] { target });
                var rendered = (Vector3)target.GetType().GetProperty("RenderedAimPoint", flags).GetValue(target);
                Assert.That((direction - (expected - body.worldCenterOfMass).normalized).sqrMagnitude, Is.LessThan(1e-8f));
                Assert.That((rendered - expected).sqrMagnitude, Is.LessThan(1e-8f));
            }

            Check(box.transform.TransformPoint(box.center));
            var local = new Vector3(.4f, -.2f, .3f);
            target.GetType().GetField("_localAimPoint", flags).SetValue(target, local);
            var toggle = target.GetType().GetField("_overrideAimPoint", flags);
            toggle.SetValue(target, true);
            Check(pot.transform.TransformPoint(local));
            pot.transform.SetPositionAndRotation(Vector3.left * 5f, Quaternion.Euler(0, 90, 0));
            Check(pot.transform.TransformPoint(local));
            toggle.SetValue(target, false);
            Check(box.transform.TransformPoint(box.center));
        }
        finally
        {
            Object.DestroyImmediate(actor);
            Object.DestroyImmediate(player);
            Object.DestroyImmediate(pot);
        }
    }

    [UnityTest]
    public IEnumerator SuspendedTargetSwingsFromItsPlacedPivotAndResets()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(k_Metal + "Suspended/Suspended - Brazier 01.prefab");
        var instance = Object.Instantiate(prefab, Vector3.up * 150f, Quaternion.Euler(0, 35, 0));
        try
        {
            yield return null;
            var joint = instance.GetComponentInChildren<ConfigurableJoint>();
            var body = joint.GetComponent<Rigidbody>();
            var target = body.GetComponent(GameType("PushPullTarget"));
            var start = body.position;
            var pivot = joint.connectedBody.position;
            var player = new GameObject("Test player");
            try
            {
                player.SetActive(false);
                var actor = player.AddComponent<Rigidbody>();
                actor.useGravity = false;
                actor.mass = 80f;
                var power = player.AddComponent(GameType("PlayerPushPull"));
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                power.GetType().GetField("playerRb", flags).SetValue(power, actor);
                var apply = power.GetType().GetMethod("ApplyForce", flags);
                apply.Invoke(power, new object[] { target, Vector3.right, false, 12f, ForceMode.Impulse, false, false });
                for (int i = 0; i < 6; i++) yield return new WaitForFixedUpdate();
                Assert.That(body.position.x, Is.GreaterThan(start.x + .01f));
                Assert.That((joint.transform.TransformPoint(joint.anchor) - pivot).sqrMagnitude, Is.LessThan(.01f));
                apply.Invoke(power, new object[] { target, Vector3.right, true, 25f, ForceMode.Impulse, false, false });
                yield return new WaitForFixedUpdate();
                Assert.That(body.linearVelocity.x, Is.LessThan(0f));
                Assert.That(joint.connectedBody.position, Is.EqualTo(pivot));
            }
            finally { Object.DestroyImmediate(player); }

            var reset = body.GetComponent(GameType("ResettableRigidbody"));
            reset.GetType().GetMethod("RestoreInitialState").Invoke(reset, null);
            Physics.SyncTransforms();
            Assert.That((body.position - start).sqrMagnitude, Is.LessThan(.001f));
        }
        finally { Object.DestroyImmediate(instance); }
    }
}
#endif
