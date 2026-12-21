#if UNITY_EDITOR
using System;
using UnityEditor;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public sealed class LevelCompletionTests
{
    private const BindingFlags k_PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private float _initialTimeScale;
    private GameObject _level;

    [UnitySetUp]
    public IEnumerator CreateLevel()
    {
        _initialTimeScale = Time.timeScale;
        _level = new GameObject("Test level");
        const string prefabs = "Assets/_Project/Prefabs/";
        var checkpoint = AssetDatabase.LoadAssetAtPath<GameObject>(prefabs + "Pickups/Checkpoint.prefab");
        Object.Instantiate(checkpoint, Vector3.right * 100f, Quaternion.identity, _level.transform);
        Object.Instantiate(checkpoint, Vector3.left * 100f, Quaternion.identity, _level.transform);
        Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(prefabs + "LevelRig.prefab"), _level.transform);
        yield return null;
    }

    [UnityTest]
    public IEnumerator FirstMovementStartsRunAndLastUniqueCheckpointFinishesUntilRestart()
    {
        var run = FindComponent("LevelRunManager");
        var checkpointManager = FindComponent("CheckpointManager");
        var restart = FindComponent("RestartLevelManager");
        var motor = FindComponent("KineticPlayerMotor");
        var playerCollider = motor.GetComponent<Collider>();
        var resultPanel = FindComponent("LevelRunUI").transform.Find("LevelComplete").gameObject;
        var definition = Field(checkpointManager, "checkpointPickupDefinition").GetValue(checkpointManager);
        var pickupType = GameType("Pickup");
        var getDefinition = pickupType.GetMethod("GetSODefinition");
        var pickups = _level.GetComponentsInChildren(pickupType)
            .OfType<Component>()
            .Where(pickup => ReferenceEquals(getDefinition.Invoke(pickup, null), definition))
            .ToArray();

        Assert.That(pickups.Length, Is.GreaterThan(1));
        Assert.That(Read<int>(run, "TotalCheckpoints"), Is.EqualTo(pickups.Length));
        Assert.That(resultPanel.activeSelf, Is.False);
        yield return new WaitForSeconds(0.08f);
        Assert.That(Read<double>(run, "ElapsedSeconds"), Is.Zero);

        SimulateMovement(motor);
        Assert.That(Read<object>(run, "State").ToString(), Is.EqualTo("Running"));
        yield return new WaitForSeconds(0.08f);
        Assert.That(Read<double>(run, "ElapsedSeconds"), Is.GreaterThan(0d));

        var trigger = pickupType.GetMethod("OnTriggerEnter", k_PrivateInstance);
        trigger.Invoke(pickups[0], new object[] { playerCollider });
        checkpointManager.GetType().GetMethod("HandleCheckpointReached", k_PrivateInstance)
            .Invoke(checkpointManager, new object[] { pickups[0] });
        Assert.That(Read<int>(run, "CheckpointsReached"), Is.EqualTo(1));
        Assert.That(Read<object>(run, "State").ToString(), Is.EqualTo("Running"));

        for (int i = 1; i < pickups.Length; i++)
            trigger.Invoke(pickups[i], new object[] { playerCollider });

        Assert.That(Read<object>(run, "State").ToString(), Is.EqualTo("Complete"));
        Assert.That(Time.timeScale, Is.Zero);
        double finalTime = Read<double>(run, "ElapsedSeconds");
        yield return new WaitForSecondsRealtime(0.1f);
        Assert.That(Read<double>(run, "ElapsedSeconds"), Is.EqualTo(finalTime));
        Assert.That(resultPanel.activeSelf, Is.True);
        var displayedResult = resultPanel.transform.Find("ResultFrame/ResultCard/FinalTime");
        var displayedTimer = resultPanel.transform.parent.Find("RunClock/Timer");
        Assert.That(displayedTimer.gameObject.activeInHierarchy, Is.False);
        Assert.That(ReadText(displayedResult), Is.EqualTo(ReadText(displayedTimer)));
        Assert.That(ReadText(displayedResult), Is.Not.EqualTo("00:00.000"));

        restart.GetType().GetMethod("RestartLevel").Invoke(restart, null);
        yield return new WaitForSecondsRealtime(0.1f);
        Assert.That(Time.timeScale, Is.EqualTo(_initialTimeScale));
        Assert.That(Read<object>(run, "State").ToString(), Is.EqualTo("Waiting"));
        Assert.That(Read<double>(run, "ElapsedSeconds"), Is.Zero);
        Assert.That(Read<int>(run, "CheckpointsReached"), Is.Zero);
        Assert.That(resultPanel.activeSelf, Is.False);
        Assert.That(displayedTimer.gameObject.activeInHierarchy, Is.True);
        Assert.That(pickups.All(pickup => pickup.gameObject.activeSelf), Is.True);

        SimulateMovement(motor);
        Assert.That(Read<object>(run, "State").ToString(), Is.EqualTo("Running"));
    }

    [UnityTearDown]
    public IEnumerator DestroyLevel()
    {
        Object.Destroy(_level);
        yield return null;
        Time.timeScale = _initialTimeScale;
    }

    [UnityTest]
    public IEnumerator ControlLockCancelsQueuedPowersAndCoinUntilRecovery()
    {
        var motor = FindComponent("KineticPlayerMotor");
        var powers = FindComponent("PlayerPushPull");
        var shooter = FindComponent("CoinShooter");
        var shoot = shooter.GetType().GetMethod("Shoot");
        var request = Field(shooter, "_shotQueued");
        shoot.Invoke(shooter, null);
        Assert.That(request.GetValue(shooter), Is.True);
        Field(powers, "_pushHeld").SetValue(powers, true);
        Field(powers, "_pullPressedThisFrame").SetValue(powers, true);
        motor.GetType().GetMethod("LockControls").Invoke(motor, new object[] { 0.2f });
        yield return new WaitForFixedUpdate();

        Assert.That(Field(powers, "_pushHeld").GetValue(powers), Is.False);
        Assert.That(Field(powers, "_pullPressedThisFrame").GetValue(powers), Is.False);
        Assert.That(Field(shooter, "_currentCoin").GetValue(shooter), Is.Null);
        Assert.That(request.GetValue(shooter), Is.False);
        shoot.Invoke(shooter, null);
        Assert.That(request.GetValue(shooter), Is.False);
        yield return new WaitForSeconds(0.25f);
        Assert.That(Read<bool>(motor, "ControlsLocked"), Is.False);
        shoot.Invoke(shooter, null);
        Assert.That(request.GetValue(shooter), Is.True);
        shooter.GetType().GetMethod("CancelShotRequest", k_PrivateInstance).Invoke(shooter, null);
    }

    [UnityTest]
    public IEnumerator SolidHazardShowsGameOverUntilRestart() => HazardShowsGameOverUntilRestart(false);

    [UnityTest]
    public IEnumerator TriggerHazardShowsGameOverUntilRestart() => HazardShowsGameOverUntilRestart(true);

    [UnityTest]
    public IEnumerator StaticLavaKillsAtSurfaceAndRestarts()
    {
        const string path = "Assets/_Project/Prefabs/Environment/Hazards/Static Lava.prefab";
        var death = FindComponent("PlayerDeathController");
        var player = death.GetComponent<Collider>();
        var lava = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path), _level.transform);
        lava.transform.localScale = new Vector3(3f, 0.5f, 2f);
        lava.transform.position = player.bounds.center - Vector3.up * (player.bounds.extents.y + 1f);
        Physics.SyncTransforms();

        var volume = lava.GetComponentInChildren<BoxCollider>();
        var visible = lava.GetComponentInChildren<Renderer>().bounds;
        Assert.That(volume.isTrigger, Is.True);
        Assert.That(volume.bounds.max.y, Is.EqualTo(lava.transform.position.y).Within(0.001f));
        Assert.That((volume.bounds.center - visible.center).sqrMagnitude, Is.LessThan(1e-6f));
        Assert.That((volume.bounds.extents - visible.extents).sqrMagnitude, Is.LessThan(1e-6f));
        yield return new WaitForFixedUpdate();
        Assert.That(Read<bool>(death, "IsDead"), Is.False);

        // Let the rig fall into the pool and leave the pool in place through restart.
        yield return VerifyLavaDeathAndRestart();
        Assert.That(volume.enabled && volume.gameObject.activeInHierarchy, Is.True);
    }

    private IEnumerator HazardShowsGameOverUntilRestart(bool isTrigger)
    {
        var hazard = new GameObject("Test Hazard");
        hazard.transform.SetParent(_level.transform);
        hazard.AddComponent<BoxCollider>().isTrigger = isTrigger;
        var contact = hazard.AddComponent(GameType("Hazard"));
        var cause = Field(contact, "_cause");
        cause.SetValue(contact, Enum.Parse(cause.FieldType, "Lava"));
        hazard.transform.position = FindComponent("PlayerDeathController").GetComponent<Collider>().bounds.center;
        Physics.SyncTransforms();
        yield return VerifyLavaDeathAndRestart(hazard);
    }

    private IEnumerator VerifyLavaDeathAndRestart(GameObject hazardAtSpawn = null)
    {
        var run = FindComponent("LevelRunManager");
        var death = FindComponent("PlayerDeathController");
        var restart = FindComponent("RestartLevelManager");
        var panel = FindComponent("LevelRunUI").transform.Find("LevelComplete");
        var card = panel.Find("ResultFrame/ResultCard");

        float deadline = Time.realtimeSinceStartup + 2f;
        while (!panel.gameObject.activeSelf && Time.realtimeSinceStartup < deadline)
            yield return null;

        Assert.That(Read<bool>(death, "IsDead"), Is.True);
        Assert.That(Read<object>(run, "State").ToString(), Is.EqualTo("Failed"));
        Assert.That(Time.timeScale, Is.Zero);
        Assert.That(panel.gameObject.activeSelf, Is.True);
        Assert.That(ReadText(card.Find("Heading")), Is.EqualTo("GAME OVER"));
        Assert.That(ReadText(card.Find("FinalTime")), Is.EqualTo("Touched lava"));

        if (hazardAtSpawn != null) hazardAtSpawn.SetActive(false);
        restart.GetType().GetMethod("RestartLevel").Invoke(restart, null);
        yield return new WaitForSecondsRealtime(0.1f);

        Assert.That(Time.timeScale, Is.EqualTo(_initialTimeScale));
        Assert.That(Read<bool>(death, "IsDead"), Is.False);
        Assert.That(Read<object>(run, "State").ToString(), Is.EqualTo("Waiting"));
        Assert.That(panel.gameObject.activeSelf, Is.False);
    }

    private static void SimulateMovement(Component motor)
    {
        FieldInfo field = Field(motor, "_state");
        object state = field.GetValue(motor);
        state.GetType().GetField("MoveInput").SetValue(state, Vector2.up);
        field.SetValue(motor, state);
        motor.GetType().GetMethod("FixedUpdate", k_PrivateInstance).Invoke(motor, null);
    }

    private static Type GameType(string name) => Type.GetType(name + ", Assembly-CSharp", true);

    private Component FindComponent(string name) => _level.GetComponentInChildren(GameType(name));

    private static FieldInfo Field(Component component, string name) => component.GetType().GetField(name, k_PrivateInstance);

    private static T Read<T>(Component component, string name) => (T)component.GetType().GetProperty(name).GetValue(component);

    private static string ReadText(Transform label) =>
        Read<string>(label.GetComponents<Component>().Single(component => component.GetType().FullName == "UnityEngine.UI.Text"), "text");
}
#endif
