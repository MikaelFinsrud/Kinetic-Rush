using System;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class SlideGloveTests
{
    [Test]
    public void LevelRigDrawsGlovesOnceAfterClearingWorldDepth()
    {
        var rig = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/LevelRig.prefab");
        var main = rig.transform.Find("Main Camera").GetComponent<Camera>();
        var hands = main.transform.Find("Hands Camera").GetComponent<Camera>();
        var mesh = main.GetComponentInChildren<SkinnedMeshRenderer>();
        int layer = LayerMask.NameToLayer("FirstPerson");
        Assert.That(layer, Is.GreaterThanOrEqualTo(0));
        Assert.That(mesh.gameObject.layer, Is.EqualTo(layer));
        Assert.That(main.cullingMask & (1 << layer), Is.Zero);
        Assert.That(hands.cullingMask, Is.EqualTo(1 << layer));
        Assert.That(hands.nearClipPlane, Is.LessThan(0.03f));
        Assert.That(hands.fieldOfView, Is.EqualTo(65f));
        var data = new SerializedObject(hands.GetComponent("UniversalAdditionalCameraData"));
        Assert.That(data.FindProperty("m_CameraType").intValue, Is.EqualTo(1));
        Assert.That(data.FindProperty("m_ClearDepth").boolValue, Is.True);
        var baseData = new SerializedObject(main.GetComponent("UniversalAdditionalCameraData"));
        var stack = baseData.FindProperty("m_Cameras");
        Assert.That(stack.GetArrayElementAtIndex(0).objectReferenceValue, Is.Not.Null);
        Assert.That(stack.GetArrayElementAtIndex(stack.arraySize - 1).objectReferenceValue, Is.EqualTo(hands));
    }

    [Test]
    public void DragStaysInFrameAndYieldsToEitherGesture()
    {
        const string path = "Assets/_Project/Prefabs/Camera/Main Camera.prefab";
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var animator = root.GetComponentInChildren<Animator>();
            Transform view = animator.transform;
            const string clips = "Assets/_Project/Animation/Player/Hands/";
            var left = AssetDatabase.LoadAssetAtPath<AnimationClip>(clips + "Left Idle.anim");
            var right = AssetDatabase.LoadAssetAtPath<AnimationClip>(clips + "Right Idle.anim");
            var type = Type.GetType("SlideGloves, Assembly-CSharp", true);
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var gloves = Activator.CreateInstance(type, flags, null, new object[] { view }, null);
            var pose = type.GetMethod("Pose", flags);
            var tip = type.GetProperty("Tip", flags);
            Vector3 Tip() => view.InverseTransformPoint((Vector3)tip.GetValue(gloves));
            bool Sample(bool leftFree, bool rightFree, float age = 0.4f, float dt = 0.2f)
            {
                left.SampleAnimation(view.gameObject, 0);
                right.SampleAnimation(view.gameObject, 0);
                return (bool)pose.Invoke(gloves, new object[] { true, leftFree, rightFree,
                    Vector3.forward * 18f, age, 0f, 0f, 0f, dt });
            }

            Assert.That(Sample(false, false), Is.False);
            Vector3 idle = Tip();
            var wrist = view.Find("Main/Black Gloves/ArmsRig/root/shoulder.L/upper_arm.L/forearm.L/hand.L");
            float idleElbowX = view.InverseTransformPoint(wrist.parent.position).x;
            float previousX = view.InverseTransformPoint(wrist.position).x;
            for (int frame = 1; frame <= 6; frame++)
            {
                Sample(true, true, frame * 0.02f, 0.02f);
                float x = view.InverseTransformPoint(wrist.position).x;
                Assert.That(x, Is.LessThan(previousX));
                Assert.That(view.InverseTransformPoint(wrist.parent.position).x, Is.LessThanOrEqualTo(idleElbowX + 0.01f));
                previousX = x;
            }
            Assert.That(Sample(true, true), Is.True);
            Vector3 drag = Tip();
            Vector3 reach = view.InverseTransformPoint(wrist.position);
            Vector3 direction = (drag - reach).normalized;
            Assert.That(reach.x, Is.LessThan(-0.65f));
            Assert.That(reach.z, Is.LessThan(0.72f));
            Assert.That(direction.x, Is.LessThan(-0.55f), direction.ToString());
            Assert.That(direction.z, Is.InRange(0.5f, 0.8f), direction.ToString());
            Vector3 forearm = view.InverseTransformDirection(wrist.position - wrist.parent.position);
            Assert.That(Vector3.Angle(forearm, direction), Is.LessThan(30f));
            var thumb = wrist.Find("palm.01.L/thumb.01.L/thumb.02.L/thumb.03.L");
            Assert.That(view.InverseTransformPoint(thumb.position).y, Is.GreaterThan(drag.y + 0.05f));
            Assert.That(drag.x / drag.z, Is.GreaterThan(-1.13f), drag.ToString());
            Assert.That(drag.z, Is.GreaterThan(0.3f));
            Assert.That(drag.y / drag.z, Is.InRange(-0.63f, -0.3f), drag.ToString());
            Assert.That(Sample(true, false), Is.True);
            Assert.That((Tip() - drag).sqrMagnitude, Is.LessThan(0.00001f));
            Assert.That(Sample(false, true), Is.False);
            Assert.That((Tip() - idle).sqrMagnitude, Is.LessThan(0.00001f));
            Assert.That(Sample(true, true, 0.1f), Is.True);
            Vector3 entryElbow = wrist.parent.position;
            Assert.That(Sample(true, true), Is.True);
            Assert.That((wrist.parent.position - entryElbow).sqrMagnitude, Is.LessThan(0.06f * 0.06f));
            Assert.That(Sample(true, true), Is.True);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }
}
