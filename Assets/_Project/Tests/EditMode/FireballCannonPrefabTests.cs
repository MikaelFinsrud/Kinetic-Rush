using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class FireballCannonPrefabTests
{
    [Test]
    public void CannonIsAnAutomaticBreakableVariantWithProjectOwnedEffects()
    {
        const string path = "Assets/_Project/Prefabs/Environment/Hazards/Fireball Cannon.prefab";
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        Assert.AreEqual(PrefabAssetType.Variant, PrefabUtility.GetPrefabAssetType(prefab));
        Assert.IsNotNull(prefab.GetComponent("OneShotBreak"));
        Assert.IsNotNull(prefab.GetComponent("DestructibleVisuals"));
        Assert.IsFalse(prefab.GetComponentInChildren<Collider>().isTrigger);
        var gun = new SerializedObject(prefab.GetComponent("FireballCannon"));
        Assert.IsNull(gun.FindProperty("_activationTrigger").objectReferenceValue);
        Assert.AreEqual(prefab.transform.Find("Barrel/Muzzle"), gun.FindProperty("_muzzle").objectReferenceValue);
        var barrel = prefab.transform.Find("Barrel");
        Assert.IsNotNull(barrel.GetComponentInChildren<MeshCollider>());
        foreach (var level in prefab.GetComponent<LODGroup>().GetLODs())
        {
            Assert.AreEqual(2, level.renderers.Length);
            Assert.IsFalse(level.renderers[0].transform.IsChildOf(barrel));
            Assert.IsTrue(level.renderers[1].transform.IsChildOf(barrel));
        }
        Assert.IsNotNull(gun.FindProperty("_fireball").objectReferenceValue);
        Assert.IsNotNull(gun.FindProperty("_explosion").objectReferenceValue);
        var target = new SerializedObject(prefab.GetComponent("CoinTarget"));
        Assert.IsNotNull(target.FindProperty("definition").objectReferenceValue);
        foreach (string dependency in AssetDatabase.GetDependencies(path))
            Assert.IsFalse(dependency.StartsWith("Assets/") && !dependency.StartsWith("Assets/_Project/"), dependency);
    }
}
