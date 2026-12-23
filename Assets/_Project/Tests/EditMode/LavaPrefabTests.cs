using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class LavaPrefabTests
{
    private const string k_Folder = "Assets/_Project/Prefabs/Environment/Hazards/";

    [TestCase("Static Lava", false)]
    [TestCase("Rising Lava", true)]
    public void BothPoolsInheritTheSameLethalVolume(string name, bool rising)
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(k_Folder + "Lava Base.prefab");
        var variant = AssetDatabase.LoadAssetAtPath<GameObject>(k_Folder + name + ".prefab");
        Assert.That(PrefabUtility.GetPrefabAssetType(variant), Is.EqualTo(PrefabAssetType.Variant));
        Assert.That(PrefabUtility.GetCorrespondingObjectFromSource(variant), Is.EqualTo(source));

        var volume = variant.GetComponentInChildren<BoxCollider>();
        Assert.That(PrefabUtility.GetCorrespondingObjectFromSource(volume),
            Is.EqualTo(source.GetComponentInChildren<BoxCollider>()));
        Assert.That(volume.isTrigger, Is.True);
        Assert.That(volume.GetComponent<Renderer>().sharedMaterial,
            Is.EqualTo(source.GetComponentInChildren<Renderer>().sharedMaterial));
        var hazard = volume.GetComponent("Hazard");
        Assert.That(PrefabUtility.GetCorrespondingObjectFromSource(hazard),
            Is.EqualTo(source.GetComponentInChildren<BoxCollider>().GetComponent("Hazard")));

        var controller = variant.GetComponent("RisingLava");
        Assert.That(controller != null, Is.EqualTo(rising));
        if (rising)
            Assert.That(new SerializedObject(controller).FindProperty("_volume").objectReferenceValue, Is.EqualTo(volume));
    }
}
