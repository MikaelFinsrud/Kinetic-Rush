using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class DestructiblePrefabTests
{
    [TestCase("BreakableGlassOneShot 1x0.5")]
    [TestCase("Breakable Wooden Crate")]
    [TestCase("Breakable Stone Wall")]
    public void SandboxTargetsHaveCollisionAndFeedback(string name)
    {
        string path = $"Assets/_Project/Prefabs/Environment/Breakable/{name}.prefab";
        var root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        Assert.IsNotNull(root.GetComponent("DestructibleVisuals"));
        Assert.IsNotNull(root.GetComponent("OneShotBreak"));
        var collider = root.GetComponentInChildren<Collider>();
        Assert.IsFalse(collider.isTrigger);
        Assert.AreEqual(LayerMask.NameToLayer("Walls"), collider.gameObject.layer);
        var target = new SerializedObject(root.GetComponent("CoinTarget"));
        var data = new SerializedObject(target.FindProperty("definition").objectReferenceValue);
        var fx = (GameObject)data.FindProperty("vfxPrefab").objectReferenceValue;
        Assert.IsNotNull(fx.GetComponentInChildren<ParticleSystem>());
        foreach (var dependency in AssetDatabase.GetDependencies(path))
            Assert.IsFalse(dependency.StartsWith("Assets/") && !dependency.StartsWith("Assets/_Project/"), dependency);
    }
}
