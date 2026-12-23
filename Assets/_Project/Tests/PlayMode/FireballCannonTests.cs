#if UNITY_EDITOR
using System;
using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public sealed class FireballCannonTests
{
    const string Folder = "Assets/_Project/Prefabs/Environment/Hazards/";
    static Type GameType(string name) => Type.GetType(name + ", Assembly-CSharp", true);
    static Component Shot() => (Component)Object.FindAnyObjectByType(GameType("FireballProjectile"));
    static GameObject Spawn(string name, Vector3 position) =>
        Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Folder + name + ".prefab"), position, Quaternion.identity);

    [UnityTest]
    public IEnumerator AutomaticFireIsStraightAndBlastIsLethalOnlyWithinRange()
    {
        var cannon = Spawn("Fireball Cannon", Vector3.up * 100);
        var wall = new GameObject("Thin obstacle");
        var near = new GameObject("Inside");
        var far = new GameObject("Outside");
        try
        {
            var muzzle = cannon.transform.Find("Barrel/Muzzle");
            var settings = new SerializedObject(cannon.GetComponent("FireballCannon"));
            settings.FindProperty("_speed").floatValue = 100;
            settings.FindProperty("_blastRadius").floatValue = 2;
            settings.FindProperty("_cooldown").floatValue = 1;
            settings.ApplyModifiedPropertiesWithoutUndo();
            var center = muzzle.position + muzzle.forward * 11;
            wall.transform.position = center;
            wall.AddComponent<BoxCollider>().size = new Vector3(6, 4, .02f);
            foreach (var obj in new[] { near, far })
            {
                obj.layer = LayerMask.NameToLayer("Player");
                obj.transform.position = center + Vector3.right * (obj == near ? 1.3f : 3f);
                obj.AddComponent<SphereCollider>().radius = .2f;
                obj.AddComponent(GameType("PlayerDeathController"));
            }
            var tick = new WaitForFixedUpdate();
            for (int i = 0; i < 200 && !Shot(); i++) yield return tick;
            var shot = Shot();
            Assert.IsNotNull(shot);
            Vector3 start = shot.transform.position;
            yield return tick;
            Assert.Less(Vector3.Distance(start + muzzle.forward * (100 * Time.fixedDeltaTime), shot.transform.position), .001f);
            for (int i = 0; i < 12; i++) yield return tick;
            bool Dead(GameObject go) => (bool)GameType("PlayerDeathController").GetProperty("IsDead").GetValue(go.GetComponent("PlayerDeathController"));
            Assert.IsTrue(Dead(near));
            Assert.IsFalse(Dead(far));
            if (shot) Object.DestroyImmediate(shot.gameObject);
            for (int i = 0; i < 100 && !Shot(); i++) yield return tick;
            Assert.IsTrue(Shot());
        }
        finally
        {
            foreach (Component shot in Object.FindObjectsByType(GameType("FireballProjectile")))
                Object.DestroyImmediate(shot.gameObject);
            foreach (var obj in new[] { cannon, near, far, wall }) Object.DestroyImmediate(obj);
        }
    }

    [UnityTest]
    public IEnumerator TriggerGatesFireAndRestartClearsShotsAndRestoresCannon()
    {
        var cannon = Spawn("Fireball Cannon", Vector3.up * 100);
        var gate = Spawn("Hazard Activation Trigger", Vector3.up * 80);
        var manager = new GameObject("Restart");
        var player = new GameObject("Player");
        try
        {
            var restart = manager.AddComponent(GameType("RestartLevelManager"));
            var gun = cannon.GetComponent("FireballCannon");
            var settings = new SerializedObject(gun);
            settings.FindProperty("_activationTrigger").objectReferenceValue = gate.GetComponent("HazardActivationTrigger");
            settings.FindProperty("_startDelay").floatValue = .05f;
            settings.ApplyModifiedPropertiesWithoutUndo();
            gun.SendMessage("CaptureInitialState");
            var tick = new WaitForFixedUpdate();
            for (int i=0;i<10;i++) yield return tick;
            Assert.IsNull(Shot());
            player.transform.position = gate.GetComponent<BoxCollider>().bounds.center;
            player.layer = LayerMask.NameToLayer("Player");
            player.AddComponent(GameType("KineticPlayerMotor"));
            for (int i=0;i<20 && !Shot();i++) yield return tick;
            Assert.IsTrue(Shot());
            var breaker = cannon.GetComponent("OneShotBreak");
            breaker.GetType().GetMethod("Break").Invoke(breaker, new object[]{Vector3.zero, Vector3.up});
            Assert.IsFalse(cannon.activeSelf);
            player.SetActive(false);
            restart.SendMessage("RestartLevel");
            Assert.IsTrue(cannon.activeSelf);
            for (int i=0;i<10;i++) yield return tick;
            Assert.IsNull(Shot());
        }
        finally
        {
            foreach (Component shot in Object.FindObjectsByType(GameType("FireballProjectile")))
                Object.DestroyImmediate(shot.gameObject);
            foreach (var obj in new[] { cannon, gate, manager, player }) Object.DestroyImmediate(obj);
        }
    }
}
#endif
