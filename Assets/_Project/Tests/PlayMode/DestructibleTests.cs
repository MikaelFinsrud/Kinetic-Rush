#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

public class DestructibleTests
{
    [UnityTest]
    public IEnumerator LocalWidthInheritsOtherGlobalChangesAndCanBeCleared()
    {
        var config = Resources.Load<ScriptableObject>("DestructibleVisualConfig");
        Assert.IsNotNull(config);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/_Project/Prefabs/Environment/Breakable/Breakable Stone Wall.prefab");
        var root = Object.Instantiate(prefab, Vector3.up * 100, Quaternion.identity);
        var renderer = root.GetComponentInChildren<MeshRenderer>();
        var block = new MaterialPropertyBlock();
        using var instance = new SerializedObject(root.GetComponent("DestructibleVisuals"));
        using var global = new SerializedObject(config);
        var width = global.FindProperty("look.crackWidth");
        var brightness = global.FindProperty("look.brightness");
        float originalWidth = width.floatValue;
        float originalBrightness = brightness.floatValue;
        try
        {
            renderer.GetPropertyBlock(block);
            Assert.AreEqual(originalWidth, block.GetFloat("_FractureWidth"));
            instance.FindProperty("overrides.crackWidth").boolValue = true;
            instance.FindProperty("look.crackWidth").floatValue = .012f;
            instance.ApplyModifiedPropertiesWithoutUndo();
            width.floatValue = .021f;
            brightness.floatValue = 2.75f;
            global.ApplyModifiedPropertiesWithoutUndo();
            yield return null;
            renderer.GetPropertyBlock(block);
            Assert.AreEqual(.012f, block.GetFloat("_FractureWidth"));
            Assert.AreEqual(2.75f, block.GetFloat("_FractureGlow"));

            instance.Update();
            instance.FindProperty("overrides.crackWidth").boolValue = false;
            instance.ApplyModifiedPropertiesWithoutUndo();
            yield return null;
            renderer.GetPropertyBlock(block);
            Assert.AreEqual(.021f, block.GetFloat("_FractureWidth"));

            brightness.floatValue = 1.23f;
            global.ApplyModifiedPropertiesWithoutUndo();
            yield return null;
            renderer.GetPropertyBlock(block);
            Assert.AreEqual(1.23f, block.GetFloat("_FractureGlow"));
        }
        finally
        {
            width.floatValue = originalWidth;
            brightness.floatValue = originalBrightness;
            global.ApplyModifiedPropertiesWithoutUndo();
            root.SetActive(false);
            Object.Destroy(root);
        }
    }

    [UnityTest]
    public IEnumerator CoinBreaksAndRestartRestoresEachTarget()
    {
        var coinPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/PushPullTargets/Coin.prefab");
        foreach (string name in new[] { "BreakableGlassOneShot 1x0.5", "Breakable Wooden Crate", "Breakable Stone Wall" })
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                $"Assets/_Project/Prefabs/Environment/Breakable/{name}.prefab");
            var root = Object.Instantiate(prefab, Vector3.up * 100, Quaternion.identity);
            var box = root.GetComponentInChildren<Collider>().bounds;
            var coin = Object.Instantiate(coinPrefab, box.center + Vector3.right * box.extents.x * .6f - Vector3.forward * (box.extents.z + 1), Quaternion.identity);
            try
            {
                var renderer = root.GetComponentInChildren<MeshRenderer>();
                uint mask = RenderingLayerMask.GetMask("Destructible Fractures");
                Assert.AreNotEqual(0u, renderer.renderingLayerMask & mask, name);
                var target = root.GetComponent("CoinTarget");
                var body = coin.GetComponent<Rigidbody>();
                body.linearVelocity = Vector3.forward * 14 + Vector3.right;
                body.angularVelocity = Vector3.forward * 5;
                for (int i = 0; i < 15 && root.activeSelf; i++) yield return new WaitForFixedUpdate();
                Assert.IsFalse(root.activeSelf, name);
                var effect = (GameObject)target.GetType().GetField("_currentVfx",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(target);
                Assert.IsTrue(effect && effect.activeSelf, name);
                Assert.Less(Vector3.Distance(effect.transform.position, box.center), .001f, name);
                Assert.Less(body.linearVelocity.sqrMagnitude, .0001f, name);
                Assert.Less(body.angularVelocity.sqrMagnitude, .0001f, name);
                if (name.Contains("Glass"))
                {
                    var burst = effect.GetComponent<ParticleSystem>();
                    Assert.AreEqual(ParticleSystemRenderMode.Mesh, burst.GetComponent<ParticleSystemRenderer>().renderMode);
                    Assert.AreEqual(ParticleSystemShapeType.Box, burst.shape.shapeType);
                    Assert.Less(Vector3.Distance(burst.shape.scale, box.size), .001f);
                }
                Object.Destroy(coin);
                yield return null;
                target.GetType().GetMethod("RestoreInitialState").Invoke(target, null);
                yield return null;
                Assert.IsTrue(root.activeSelf, name);
                Assert.IsTrue(effect == null, name);
                Assert.AreNotEqual(0u, renderer.renderingLayerMask & mask, name);
            }
            finally
            {
                if (coin) Object.Destroy(coin);
                Object.Destroy(root);
            }
            yield return null;
        }
    }
}
#endif
