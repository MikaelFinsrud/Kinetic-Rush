#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public sealed class CombatTests
{
    private const string k_Root = "Assets/_Project/Prefabs/Enemies/";
    private const string k_Kit = k_Root + "Characters/";

    [TestCase("Imp Archer")]
    [TestCase("Orc Raider")]
    [TestCase("Sky Shaman")]
    public void ShowcaseCharactersInheritBaseEnemy(string name)
    {
        var actor = AssetDatabase.LoadAssetAtPath<GameObject>(k_Kit + name + ".prefab");
        var parent = AssetDatabase.LoadAssetAtPath<GameObject>(k_Root + "Base Enemy.prefab");
        Assert.That(parent, Is.Not.Null);
        Assert.That(PrefabUtility.GetCorrespondingObjectFromSource(actor), Is.EqualTo(parent));
        Assert.That(Part(parent, "EnemyCombat"), Is.Not.Null);
        Assert.That(Part(parent, "EnemyMotor"), Is.Not.Null);
    }
    private static readonly Vector3 s_origin = new Vector3(400, 400, 400);
    private GameObject _enemy, _coin, _player;
    private static Component Part(GameObject go, string type) =>
        go.GetComponent(Type.GetType(type + ", Assembly-CSharp", true));

    private static object Call(Component part, string method, params object[] args) =>
        part.GetType().GetMethod(method, BindingFlags.Public | BindingFlags.Instance | BindingFlags.NonPublic).Invoke(part, args);

    private static GameObject Spawn(string path, Vector3 at) =>
        Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path + ".prefab"), at, Quaternion.identity);

    [TearDown]
    public void Cleanup()
    {
        if (_coin) Object.DestroyImmediate(_coin);
        if (_enemy) Object.DestroyImmediate(_enemy);
        if (_player) Object.DestroyImmediate(_player);
    }

    [UnityTest]
    public IEnumerator AimSwitchesArmorSectionsWhileForceStaysCentered()
    {
        _enemy = Spawn(k_Kit + "Orc Raider", s_origin);
        _enemy.GetComponent<Rigidbody>().useGravity = false;
        var enemy = Part(_enemy, "EnemyCombat");
        var target = Part(_enemy, "PushPullTarget");
        uint mask = RenderingLayerMask.GetMask("Push Pull Highlight");
        var surfaces = _enemy.GetComponentsInChildren<Renderer>();
        var boxes = _enemy.GetComponentsInChildren<BoxCollider>();
        Assert.AreEqual(6, boxes.Length);
        foreach (string region in new[] { "Head", "Body", "Legs" })
        {
            var aim = Array.Find(boxes, b => b.name == region + " Aim");
            var damage = Array.Find(boxes, b => b.name == region + " Damage");
            Assert.IsTrue(aim && aim.isTrigger && damage && !damage.isTrigger);
            Assert.IsNull(Call(enemy, "AimArmor", damage));
            var selected = Call(enemy, "AimArmor", aim);
            if (region == "Legs")
            {
                Assert.IsNull(selected);
                continue;
            }
            Assert.IsNotNull(selected);
            Call(enemy, "SelectArmor", selected);
            Call(target, "Target");
            yield return new WaitForSeconds(.23f);
            int lit = 0;
            foreach (var r in surfaces)
            {
                bool expected = region == "Head" ? r.name == "05_C Helm" :
                    r.name == "05_C Cuirass" || r.name.EndsWith("Shoulder") && r.name.StartsWith("05_C");
                Assert.AreEqual(expected, (r.renderingLayerMask & mask) != 0, r.name);
                if (expected) lit++;
            }
            Assert.AreEqual(region == "Head" ? 1 : 3, lit);
            Assert.AreEqual(_enemy.GetComponent<Rigidbody>().worldCenterOfMass, Call(target, "get_AimPoint"));
        }
    }

    [UnityTest]
    public IEnumerator StraightCoinKillsExposedZoneAndRestartRearms()
    {
        _enemy = Spawn(k_Kit + "Imp Archer", s_origin);
        var enemy = Part(_enemy, "EnemyCombat");
        Assert.IsTrue((bool)Call(enemy, "Protected", s_origin));
        Assert.IsFalse((bool)Call(enemy, "Protected", s_origin + Vector3.up * .6f));
        var start = s_origin + Vector3.forward * 4 + Vector3.up * .55f;
        _coin = Spawn("Assets/_Project/Prefabs/PushPullTargets/Coin", start);
        Call(Part(_coin, "Coin"), "Launch", Vector3.back * 40, 0f, null);
        yield return new WaitForFixedUpdate();
        Assert.That(_coin.GetComponent<Rigidbody>().linearVelocity.y, Is.EqualTo(0).Within(.001f));
        yield return new WaitForSeconds(.2f);
        Assert.IsFalse(_enemy.activeSelf);
        Assert.IsTrue(!_coin || !_coin.activeSelf);
        Call(enemy, "RestoreInitialState");
        Assert.IsTrue(_enemy.activeSelf);
        Assert.IsTrue((bool)Call(enemy, "get_Armed"));
    }

    [UnityTest]
    public IEnumerator OverlappingHeadAndChestConsumeCoinWithoutKilling()
    {
        _player = Spawn("Assets/_Project/Prefabs/Player", s_origin - Vector3.up);
        _enemy = Spawn(k_Kit + "Imp Archer", s_origin + Vector3.forward * 6);
        _enemy.GetComponent<Rigidbody>().useGravity = false;
        var chest = _enemy.transform.Find("Body Damage").GetComponent<BoxCollider>();
        var head = _enemy.transform.Find("Head Damage").GetComponent<BoxCollider>();
        // Force simultaneous contacts at the same depth with an exposed head and armored body.
        head.transform.localPosition = chest.transform.localPosition;
        head.size = chest.size;
        _coin = Spawn("Assets/_Project/Prefabs/PushPullTargets/Coin", s_origin + Vector3.forward);
        Call(Part(_coin, "Coin"), "Launch", Vector3.forward * 40, 0f, null);
        yield return new WaitForSeconds(.25f);
        Assert.IsTrue(_enemy.activeSelf);
        Assert.IsTrue(!_coin);
        Assert.IsTrue((bool)Call(Part(_enemy, "EnemyMotor"), "get_Down"));
    }

    [UnityTest]
    public IEnumerator ArmorTransfersShotToKnockdownThenRecovers()
    {
        _player = Spawn("Assets/_Project/Prefabs/Player", s_origin - Vector3.up);
        _enemy = Spawn(k_Kit + "Imp Archer", s_origin + Vector3.forward * 6);
        _enemy.GetComponent<Rigidbody>().useGravity = false;
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        try
        {
            floor.layer = 3;
            floor.transform.position = s_origin + Vector3.down * 1.33f;
            floor.transform.localScale = new Vector3(80, 1, 80);
            _coin = Spawn("Assets/_Project/Prefabs/PushPullTargets/Coin", s_origin + Vector3.forward);
            Call(Part(_coin, "Coin"), "Launch", Vector3.forward * 40, 0f, null);
            yield return new WaitForSeconds(.25f);
            Assert.IsTrue(_enemy.activeSelf);
            Assert.IsTrue(!_coin);
            Assert.IsTrue((bool)Call(Part(_enemy, "EnemyMotor"), "get_Down"));
            Assert.Greater(_enemy.GetComponent<Rigidbody>().linearVelocity.z, 1);
            yield return new WaitForSeconds(1.9f);
            Assert.IsFalse((bool)Call(Part(_enemy, "EnemyMotor"), "get_Down"));
            Assert.Greater(_enemy.transform.up.y, .99f);
        }
        finally { Object.DestroyImmediate(floor); }
    }

    [UnityTest]
    public IEnumerator KillRefreshIsImmediateButSoulEnergyIsDelayed()
    {
        _player = Spawn("Assets/_Project/Prefabs/Player", s_origin);
        _enemy = Spawn(k_Kit + "Imp Archer", s_origin + Vector3.forward * 6);
        var energy = Part(_player, "PlayerEnergy");
        var shooter = Part(_player, "CoinShooter");
        yield return null;
        Call(energy, "TrySpendInstant", 40f);
        Call(energy, "BlockRegen", 5f);
        float before = (float)Call(energy, "get_Current");
        shooter.GetType().GetField("_nextShotTime", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(shooter, Time.time + 5);
        Assert.Less((float)Call(shooter, "get_CooldownProgress"), 1);
        Call(Part(_enemy, "EnemyCombat"), "Die");
        Assert.AreEqual(1f, Call(shooter, "get_CooldownProgress"));
        Assert.AreEqual(before, Call(energy, "get_Current"));
        yield return new WaitForSeconds(1);
        Assert.AreEqual(before + 20, Call(energy, "get_Current"));
    }

    [UnityTest]
    public IEnumerator FallingAndTouchingHazardsBothKill()
    {
        _enemy = Spawn(k_Kit + "Orc Raider", s_origin);
        _enemy.GetComponent<Rigidbody>().linearVelocity = Vector3.down * 50;
        yield return new WaitForSeconds(.35f);
        Assert.IsFalse(_enemy.activeSelf);
        Call(Part(_enemy, "EnemyCombat"), "RestoreInitialState");
        _coin = GameObject.CreatePrimitive(PrimitiveType.Cube);
        _coin.transform.position = s_origin;
        _coin.GetComponent<Collider>().isTrigger = true;
        _coin.AddComponent(Type.GetType("Hazard, Assembly-CSharp", true));
        yield return new WaitForFixedUpdate();
        yield return null;
        Assert.IsFalse(_enemy.activeSelf);
    }

    [UnityTest]
    public IEnumerator BurstThenGraceProtectsAgainstContact()
    {
        _player = Spawn("Assets/_Project/Prefabs/Player", s_origin);
        var combat = Part(_player, "PlayerCombat");
        _player.GetComponent<Rigidbody>().linearVelocity = Vector3.up * 40;
        yield return new WaitForFixedUpdate();
        Assert.IsTrue((bool)Call(combat, "get_Burning"));
        _player.GetComponent<Rigidbody>().linearVelocity = Vector3.zero;
        _enemy = Spawn(k_Kit + "Sky Shaman", _player.transform.position + Vector3.up);
        yield return new WaitForFixedUpdate();
        yield return null;
        Assert.IsFalse(_enemy.activeSelf);
        Assert.IsFalse((bool)Call(combat, "get_Dead"));
    }

    [UnityTest]
    public IEnumerator PushDisarmsAndReturnShotKillsItsShooter()
    {
        _player = Spawn("Assets/_Project/Prefabs/Player", s_origin - Vector3.up);
        _enemy = Spawn(k_Kit + "Imp Archer", s_origin + Vector3.forward * 8);
        _enemy.GetComponent<Rigidbody>().useGravity = false;
        var enemy = Part(_enemy, "EnemyCombat");
        var power = Part(_player, "PlayerPushPull");
        var held = (Component)enemy.GetType().GetField("_held", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(enemy);
        yield return new WaitForFixedUpdate();
        Call(power, "ChangeTarget", Part(held.gameObject, "PushPullTarget"));
        power.GetType().GetField("_acquiredAimDirection", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(power, Vector3.right);
        Call(power, "PushImpulse", Vector3.right);
        Assert.IsFalse((bool)Call(enemy, "get_Armed"));
        Assert.IsFalse(held.GetComponent<Rigidbody>().isKinematic);

        _coin = Spawn(k_Root + "Projectiles/Steel Arrow", s_origin + Vector3.forward * 3);
        var arrow = Part(_coin, "CombatItem");
        Call(arrow, "Fire", _enemy.GetComponent<Collider>(), s_origin + Vector3.forward * 3 + Vector3.up * .55f, Vector3.back * 15);
        yield return new WaitForFixedUpdate();
        Call(power, "ChangeTarget", Part(_coin, "PushPullTarget"));
        power.GetType().GetField("_acquiredAimDirection", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(power, Vector3.forward);
        Call(power, "PushImpulse", Vector3.forward);
        Assert.IsFalse((bool)Call(arrow, "get_Hostile"));
        yield return new WaitForSeconds(.15f);
        Assert.IsFalse(_enemy.activeSelf, $"Enemy {_enemy.transform.position}, arrow {_coin.transform.position}, " +
            $"speed {_coin.GetComponent<Rigidbody>().linearVelocity}, bow {held.transform.position}");
        Assert.IsFalse(_coin.activeSelf);
    }

    [UnityTest]
    public IEnumerator DisarmedMetalCanKillPlayer()
    {
        _player = Spawn("Assets/_Project/Prefabs/Player", s_origin);
        _coin = Spawn(k_Root + "Weapons/Iron Axe", s_origin + Vector3.up + Vector3.forward * 3);
        var item = Part(_coin, "CombatItem");
        Call(item, "Redirect", true);
        _coin.GetComponent<Rigidbody>().linearVelocity = Vector3.back * 35;
        yield return new WaitForSeconds(.16f);
        Assert.IsTrue((bool)Call(Part(_player, "PlayerCombat"), "get_Dead"));
    }
}
#endif
