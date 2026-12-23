#if UNITY_EDITOR
using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class OverdriveTests
{
    private const BindingFlags k_Private = BindingFlags.NonPublic | BindingFlags.Instance;

    [Test]
    public void VerticalSpeedUnlocksOneTimedBoostAndRestartClearsIt()
    {
        var rig = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/LevelRig.prefab"));
        try
        {
            Component Part(string name) => rig.GetComponentInChildren(Type.GetType(name + ", Assembly-CSharp", true));
            var power = Part("PlayerOverdrive");
            var input = Part("InputManager");
            var hud = Part("MomentumMeterUI");
            var key = (Behaviour)new SerializedObject(hud).FindProperty("_key").objectReferenceValue;
            var fx = Part("OverdriveVfx");
            var energy = Part("PlayerEnergy");
            var body = power.GetComponent<Rigidbody>();
            var pushPull = Part("PlayerPushPull");
            float range = new SerializedObject(pushPull).FindProperty("maxRange").floatValue;
            var camera = rig.transform.Find("Main Camera").GetComponent<Camera>();
            var metal = GameObject.CreatePrimitive(PrimitiveType.Cube);
            metal.transform.SetParent(rig.transform);
            metal.transform.position = camera.transform.position + camera.transform.forward * (range * 1.25f);
            metal.layer = LayerMask.NameToLayer("PushPullGround");
            metal.AddComponent(Type.GetType("PushPullTarget, Assembly-CSharp", true));
            Physics.SyncTransforms();
            bool CanReach() => (bool)pushPull.GetType().GetMethod("TryGetBestTarget").Invoke(pushPull, new object[] { null });
            object Read(Component c, string name) => c.GetType().GetProperty(name,
                k_Private | BindingFlags.Public).GetValue(c);
            void Tick() => power.GetType().GetMethod("FixedUpdate", k_Private).Invoke(power, null);
            void Press() => input.GetType().GetMethod("OverdrivePerformed", k_Private).Invoke(input, new object[] { null });
            void Draw() => hud.GetType().GetMethod("LateUpdate", k_Private).Invoke(hud, null);
            void Charge()
            {
                body.linearVelocity = Vector3.up * 50f;
                for (int i = 0; i < 500 && !(bool)Read(power, "Ready"); i++) Tick();
                body.linearVelocity = Vector3.zero;
                Tick();
                Draw();
            }

            Press();
            Assert.That(Read(power, "Active"), Is.False);
            Charge();
            Assert.That(CanReach(), Is.False);
            Assert.That(key.enabled, Is.True);
            Assert.That(Read(key, "text"), Is.EqualTo(Read(input, "OverdriveKey")));
            energy.GetType().GetMethod("TrySpendInstant").Invoke(energy, new object[] { 30f });
            Press();
            Draw();
            Assert.That(key.enabled, Is.False);
            Assert.That(Read(fx, "IsActive"), Is.True);
            Assert.That(CanReach(), Is.True);
            Assert.That(Read(energy, "Current"), Is.EqualTo(Read(energy, "Max")));
            Assert.That((float)Read(power, "AirFactor"), Is.LessThan(1f));
            Assert.That((float)Read(power, "SlideFactor"), Is.LessThan(1f));
            foreach (bool pull in new[] { false, true })
                Assert.That((float)power.GetType().GetMethod("ForceFactor", k_Private)
                    .Invoke(power, new object[] { pull }), Is.GreaterThan(1f));
            for (int i = 0; i < 1000 && (bool)Read(power, "Active"); i++) Tick();
            Assert.That(Read(power, "Fill"), Is.EqualTo(0f));
            Assert.That(Read(fx, "IsActive"), Is.False);
            Assert.That(Read(power, "SlideFactor"), Is.EqualTo(1f));
            Assert.That(CanReach(), Is.False);
            Charge();
            Press();
            float before = Time.timeScale;
            fx.GetType().GetField("_activatedAt", k_Private).SetValue(fx, Time.time - 0.23f);
            fx.GetType().GetMethod("LateUpdate", k_Private).Invoke(fx, null);
            Assert.That(Time.timeScale, Is.Zero);
            power.GetType().GetMethod("RestoreInitialState").Invoke(power, null);
            Assert.That(Time.timeScale, Is.EqualTo(before));
            Assert.That(Read(power, "Fill"), Is.EqualTo(0f));
            Assert.That(Read(fx, "IsActive"), Is.False);
        }
        finally { Object.DestroyImmediate(rig); }
    }

    [Test]
    public void CatchRestoresArmAndPowerBoltsReverseBetweenGestures()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/LevelRig.prefab");
        var rig = Object.Instantiate(prefab);
        var metal = new GameObject("Contact");
        try
        {
            var fx = rig.GetComponentInChildren(Type.GetType("OverdriveVfx, Assembly-CSharp", true));
            var feedback = fx.GetComponent("PlayerPushPullVisualSound");
            var sources = fx.GetComponents<AudioSource>();
            AudioSource Sound(string name) => sources.Single(s => s.clip && s.clip.name == name);
            var loop = Sound("electricity_loop");
            var thunder = Sound("thunder_bolt");
            var player = new SerializedObject(feedback).FindProperty("playerPushPull").objectReferenceValue;
            var view = fx.transform;
            var world = view.parent.GetComponent<Camera>();
            var overlay = view.parent.Find("Hands Camera").GetComponent<Camera>();
            world.fieldOfView = overlay.fieldOfView + 18f;
            var bones = view.GetComponentsInChildren<Transform>();
            var wrist = bones.Single(t => t.name == "hand.R");
            var lines = view.GetComponentsInChildren<LineRenderer>();
            var link = lines.Single(l => l.name == "Power bolt");
            var sky = lines.Single(l => l.name == "Sky strike");
            var palm = lines.Single(l => l.name == "Palm strike");
            var arm = lines.Single(l => l.name == "Elbow strike");
            var blink = view.Find("Overdrive blink/Flash").GetComponent("Image") as Behaviour;
            var arcs = lines.Where(l => l.name == "Glove arc").ToArray();
            var glows = view.GetComponentsInChildren<Light>().Where(l => l.name.EndsWith("hand glow")).ToArray();
            Assert.That(glows.Length, Is.EqualTo(2));
            void CheckGlow(Color tint)
            {
                foreach (var glow in glows)
                {
                    Assert.That(glow.enabled && glow.intensity > 0f, Is.True);
                    // LineRenderer stores its endpoint colors at byte precision.
                    Assert.That((Color32)glow.color, Is.EqualTo((Color32)tint));
                    Assert.That(glow.cullingMask, Is.EqualTo(overlay.cullingMask));
                }
            }
            void Toggle(bool on) => fx.GetType().GetMethod("SetActive").Invoke(fx, new object[] { on });
            void Tick() => fx.GetType().GetMethod("LateUpdate", k_Private).Invoke(fx, null);
            void Age(float age) => fx.GetType().GetField("_activatedAt", k_Private).SetValue(fx, Time.time - age);

            Vector3 rest = wrist.position;
            Toggle(true);
            float speed = Time.timeScale;
            Assert.That(loop.loop && loop.isPlaying, Is.True);
            Assert.That(thunder.isPlaying, Is.False);
            var settings = new SerializedObject(fx);
            float reach = settings.FindProperty("_reachTime").floatValue;
            float strike = settings.FindProperty("_strikeTime").floatValue;
            var index = bones.Single(t => t.name == "f_index.02.R");
            var little = bones.Single(t => t.name == "f_pinky.02.R");
            var thumb = bones.Single(t => t.name == "thumb.02.R");
            Quaternion indexRest = index.localRotation;
            Quaternion littleRest = little.localRotation;
            Quaternion thumbRest = thumb.localRotation;
            void SampleCatch(float time)
            {
                fx.GetType().GetMethod("Update", k_Private).Invoke(fx, null);
                Age(time);
                Tick();
            }

            SampleCatch(reach * 0.5f);
            float indexBend = Quaternion.Angle(indexRest, index.localRotation);
            Assert.That(indexBend, Is.GreaterThan(5f));
            Assert.That(Quaternion.Angle(littleRest, little.localRotation), Is.GreaterThan(indexBend));
            Assert.That(Quaternion.Angle(thumbRest, thumb.localRotation), Is.GreaterThan(5f));
            SampleCatch(reach + 0.0001f);
            Assert.That(thunder.isPlaying && loop.isPlaying, Is.True);
            Quaternion indexGrip = index.localRotation;
            Quaternion thumbGrip = thumb.localRotation;
            Assert.That(Quaternion.Angle(indexRest, indexGrip), Is.GreaterThan(indexBend));
            Assert.That(Time.timeScale, Is.Zero);
            Assert.That(blink.enabled && palm.enabled && arm.enabled, Is.True);
            Assert.That((sky.GetPosition(sky.positionCount - 1) - palm.GetPosition(0)).sqrMagnitude, Is.LessThan(0.00001f));
            Assert.That((palm.GetPosition(palm.positionCount - 1) - arm.GetPosition(0)).sqrMagnitude, Is.LessThan(0.00001f));
            Assert.That((arm.GetPosition(arm.positionCount - 1) - wrist.parent.position).magnitude, Is.LessThan(0.1f));
            Assert.That(view.InverseTransformPoint(wrist.position).y, Is.Positive);
            Assert.That(sky.enabled && sky.GetPosition(0).y > sky.GetPosition(sky.positionCount - 1).y, Is.True);
            Assert.That(arcs.Count(l => l.enabled), Is.GreaterThanOrEqualTo(2));
            Assert.That(arcs.First(l => l.enabled).startColor.g, Is.GreaterThan(0.5f));
            CheckGlow(arcs.First(l => l.enabled).startColor);
            fx.GetType().GetField("_impactAt", k_Private).SetValue(fx, Time.unscaledTime - 0.5f);
            SampleCatch(reach + strike * 0.8f);
            Assert.That(Time.timeScale, Is.EqualTo(speed));
            Assert.That(blink.enabled, Is.False);
            Assert.That(Quaternion.Angle(indexGrip, index.localRotation), Is.LessThan(0.1f));
            Assert.That(Quaternion.Angle(thumbGrip, thumb.localRotation), Is.LessThan(0.1f));
            SampleCatch(reach + strike + 0.01f);
            Assert.That(sky.enabled || palm.enabled || arm.enabled, Is.False);
            Toggle(false);
            Assert.That((rest - wrist.position).magnitude, Is.LessThan(0.001f));
            Assert.That(loop.isPlaying || thunder.isPlaying, Is.False);
            Assert.That(sky.enabled || arcs.Any(l => l.enabled), Is.False);

            Toggle(true);
            Age(reach + 0.001f);
            Tick();
            Toggle(false);
            Assert.That(Time.timeScale, Is.EqualTo(speed));
            Assert.That(blink.enabled || arm.enabled, Is.False);
            Toggle(true);
            Age(1f);
            Tick();
            var skin = view.GetComponentInChildren<SkinnedMeshRenderer>();
            var pose = new Mesh();
            try
            {
                skin.BakeMesh(pose, true);
                var vertices = pose.vertices.Select(v => skin.transform.TransformPoint(v)).ToArray();
                var active = arcs.Where(l => l.enabled).ToArray();
                Assert.That(active.Length, Is.GreaterThanOrEqualTo(2));
                foreach (string side in new[] { ".L", ".R" })
                {
                    var elbow = bones.Single(t => t.name == "forearm" + side);
                    var hand = bones.Single(t => t.name == "hand" + side);
                    var knuckle = bones.Single(t => t.name == "f_middle.01" + side);
                    bool Near(Vector3 point, float distance) =>
                        active.Any(l => (l.GetPosition(0) - point).sqrMagnitude < distance * distance);
                    Assert.That(Near(knuckle.position, 0.16f), Is.True, "Hand " + side);
                    Assert.That(Near(hand.position, 0.11f), Is.True, "Wrist " + side);
                    Assert.That(Near(elbow.position, 0.16f), Is.True, "Elbow " + side);
                    Assert.That(Near(elbow.parent.position, 0.24f), Is.True, "Upper arm " + side);
                }
                foreach (var arc in active)
                {
                    Vector3 root = arc.GetPosition(0);
                    bool attached = vertices.Any(v => (v - root).sqrMagnitude < 1e-8f);
                    bool fork = active.Any(parent => parent != arc &&
                        (parent.GetPosition(parent.positionCount / 2) - root).sqrMagnitude < 1e-8f);
                    Assert.That(attached || fork, Is.True, "A zap must start on the glove or a visible parent arc.");
                    for (int i = 1; i < arc.positionCount; i++)
                        foreach (var joint in bones.Where(t => t.name.StartsWith("hand.") || t.name.StartsWith("f_")))
                            Assert.That((arc.GetPosition(i) - joint.position).sqrMagnitude, Is.GreaterThan(0.01f * 0.01f));
                }
            }
            finally { Object.Destroy(pose); }
            metal.transform.position = view.TransformPoint(0f, 0f, 8f);
            var target = metal.AddComponent(Type.GetType("PushPullTarget, Assembly-CSharp", true));
            player.GetType().GetField("_currentTarget", k_Private).SetValue(player, target);
            foreach (bool pull in new[] { false, true })
            {
                feedback.GetType().GetMethod(pull ? "HandlePull" : "HandlePush", k_Private)
                    .Invoke(feedback, new object[] { true });
                var original = (AudioSource)new SerializedObject(feedback)
                    .FindProperty(pull ? "pullAudioSource" : "pushAudioSource").objectReferenceValue;
                Assert.That(original.isPlaying && Sound(pull ? "spark_short_reverse" : "spark_short").isPlaying, Is.True);
                feedback.GetType().GetMethod("LateUpdate", k_Private).Invoke(feedback, null);
                feedback.GetType().GetProperty("GestureStart", k_Private).SetValue(feedback, Time.time - 0.15f);
                Tick();
                Assert.That(link.enabled, Is.True);
                Assert.That(link.startColor.b > link.startColor.r, Is.EqualTo(pull));
                Assert.That(arcs.First(l => l.enabled).startColor, Is.EqualTo(link.startColor));
                CheckGlow(link.startColor);
                int last = link.positionCount - 1;
                Assert.That((link.GetPosition(pull ? 0 : last) - metal.transform.position).magnitude, Is.LessThan(0.001f));
                var knuckle = bones.Single(t => t.name == (pull ? "f_middle.01.R" : "f_middle.01.L"));
                Vector3 projected = world.WorldToViewportPoint(link.GetPosition(pull ? last : 0));
                Assert.That((projected - overlay.WorldToViewportPoint(knuckle.position)).magnitude, Is.LessThan(0.001f));
                feedback.GetType().GetMethod(pull ? "HandleStopPull" : "HandleStopPush", k_Private)
                    .Invoke(feedback, null);
                Tick();
                Assert.That(link.enabled, Is.True, "A tap should finish its bolt.");
                feedback.GetType().GetProperty("GestureStart", k_Private).SetValue(feedback, Time.time - 1f);
                Tick();
                Assert.That(link.enabled, Is.False);
                Assert.That(arcs.First(l => l.enabled).startColor.g, Is.GreaterThan(0.5f));
            }
            Toggle(false);
            Assert.That(link.enabled, Is.False);
            Assert.That(glows.Any(l => l.enabled), Is.False);
            Assert.That(loop.isPlaying || Sound("spark_short").isPlaying || Sound("spark_short_reverse").isPlaying, Is.False);
        }
        finally
        {
            Object.DestroyImmediate(rig);
            Object.DestroyImmediate(metal);
        }
    }
}
#endif
