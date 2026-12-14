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
