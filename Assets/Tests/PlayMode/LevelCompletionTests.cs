using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public sealed class LevelCompletionTests
{
    private const BindingFlags k_PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private float _initialTimeScale;

    [UnityTest]
    public IEnumerator FirstMovementStartsRunAndLastUniqueCheckpointFinishesUntilRestart()
    {
        _initialTimeScale = Time.timeScale;
        yield return SceneManager.LoadSceneAsync("SampleScene", LoadSceneMode.Single);
        yield return null;

        var run = FindComponent("LevelRunManager");
        var checkpointManager = FindComponent("CheckpointManager");
        var restart = FindComponent("RestartLevelManager");
        var motor = FindComponent("KineticPlayerMotor");
        var playerCollider = motor.GetComponent<Collider>();
        var resultPanel = GameObject.Find("LevelRunHUD").transform.Find("LevelComplete").gameObject;
        var definition = Field(checkpointManager, "checkpointPickupDefinition").GetValue(checkpointManager);
        var pickupType = GameType("Pickup");
        var getDefinition = pickupType.GetMethod("GetSODefinition");
        var pickups = Object.FindObjectsByType(pickupType, FindObjectsInactive.Exclude)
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
    public IEnumerator UnloadSampleScene()
    {
        var sample = SceneManager.GetSceneByName("SampleScene");
        if (sample.isLoaded)
        {
            var empty = SceneManager.CreateScene("Level Completion Cleanup");
            SceneManager.SetActiveScene(empty);
            yield return SceneManager.UnloadSceneAsync(sample);
        }

        Time.timeScale = _initialTimeScale;
    }

    [UnityTest]
    public IEnumerator SolidHazardShowsGameOverUntilRestart() => HazardShowsGameOverUntilRestart(false);

    [UnityTest]
    public IEnumerator TriggerHazardShowsGameOverUntilRestart() => HazardShowsGameOverUntilRestart(true);

    private IEnumerator HazardShowsGameOverUntilRestart(bool isTrigger)
    {
        _initialTimeScale = Time.timeScale;
        yield return SceneManager.LoadSceneAsync("SampleScene", LoadSceneMode.Single);
        yield return null;

        var run = FindComponent("LevelRunManager");
        var death = FindComponent("PlayerDeathController");
        var restart = FindComponent("RestartLevelManager");
        var panel = GameObject.Find("LevelRunHUD").transform.Find("LevelComplete");
        var card = panel.Find("ResultFrame/ResultCard");

        var hazard = new GameObject("Test Hazard");
        var collider = hazard.AddComponent<BoxCollider>();
        collider.isTrigger = isTrigger;
        var contact = hazard.AddComponent(GameType("ContactHazard"));
        var cause = Field(contact, "_cause");
        cause.SetValue(contact, Enum.Parse(cause.FieldType, "Lava"));
        hazard.transform.position = death.GetComponent<Collider>().bounds.center;
        Physics.SyncTransforms();

        float deadline = Time.realtimeSinceStartup + 2f;
        while (!panel.gameObject.activeSelf && Time.realtimeSinceStartup < deadline)
            yield return null;

        Assert.That(Read<bool>(death, "IsDead"), Is.True);
        Assert.That(Read<object>(run, "State").ToString(), Is.EqualTo("Failed"));
        Assert.That(Time.timeScale, Is.Zero);
        Assert.That(panel.gameObject.activeSelf, Is.True);
        Assert.That(ReadText(card.Find("Heading")), Is.EqualTo("GAME OVER"));
        Assert.That(ReadText(card.Find("FinalTime")), Is.EqualTo("Touched lava"));

        hazard.SetActive(false);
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

    private static Component FindComponent(string name) => (Component)Object.FindAnyObjectByType(GameType(name));

    private static FieldInfo Field(Component component, string name) => component.GetType().GetField(name, k_PrivateInstance);

    private static T Read<T>(Component component, string name) => (T)component.GetType().GetProperty(name).GetValue(component);

    private static string ReadText(Transform label) =>
        Read<string>(label.GetComponents<Component>().Single(component => component.GetType().FullName == "UnityEngine.UI.Text"), "text");
}
