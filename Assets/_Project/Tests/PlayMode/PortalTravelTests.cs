#if UNITY_EDITOR
using NUnit.Framework;
using UnityEditor;
using Unity.Cinemachine;
using UnityEngine;

public class PortalTravelTests
{
    [UnityEngine.TestTools.UnityTest]
    public System.Collections.IEnumerator CoinAndCustomLayerCrossOnceWithRotatedMomentum()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Environment/Interactables/Portal.prefab");
        var a = Object.Instantiate(prefab);
        var b = Object.Instantiate(prefab, Vector3.right * 20, Quaternion.Euler(0, 90, 0));
        var coin = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/_Project/Prefabs/PushPullTargets/Coin.prefab"), Vector3.back, Quaternion.identity);
        var prop = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        try
        {
            Link(a, b);
            Link(b, a);
            var shot = coin.GetComponent<Rigidbody>();
            shot.linearVelocity = Vector3.forward * 100;
            shot.angularVelocity = Vector3.right * 4;
            prop.transform.localScale = Vector3.one * .2f;
            prop.transform.position = Vector3.back + Vector3.down * .75f;
            var body = prop.AddComponent<Rigidbody>();
            body.useGravity = false;
            body.linearVelocity = Vector3.forward * 100;
            yield return new WaitForFixedUpdate();
            yield return null;
            Assert.That(shot.position.x, Is.LessThan(20).And.GreaterThan(5));
            Assert.That(shot.linearVelocity.x, Is.EqualTo(-100).Within(.01f));
            Assert.That(shot.angularVelocity.z, Is.EqualTo(4).Within(.01f));
            Assert.That(body.position.x, Is.EqualTo(0).Within(.001f));
            Assert.That(body.position.z, Is.Positive);

            var data = new SerializedObject(a.GetComponent("Portal"));
            data.FindProperty("objectLayers").intValue = 1 << prop.layer;
            data.ApplyModifiedPropertiesWithoutUndo();
            body.position = Vector3.forward;
            body.linearVelocity = Vector3.back * 100;
            yield return new WaitForFixedUpdate();
            yield return null;
            Assert.That(body.position.x, Is.GreaterThan(20));
            Assert.That(body.linearVelocity.x, Is.EqualTo(100).Within(.01f));
        }
        finally
        {
            Object.DestroyImmediate(prop);
            Object.DestroyImmediate(coin);
            Object.DestroyImmediate(a);
            Object.DestroyImmediate(b);
        }
    }

    [Test]
    public void LiveViewRendersFromOtherEnd()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Environment/Interactables/Portal.prefab");
        var a = Object.Instantiate(prefab);
        var b = Object.Instantiate(prefab, Vector3.right * 20, Quaternion.Euler(0, 90, 0));
        var camera = new GameObject("Viewer", typeof(Camera)).GetComponent<Camera>();
        camera.tag = "MainCamera";
        camera.transform.position = Vector3.back * 3;
        camera.targetTexture = new RenderTexture(128, 128, 24);
        try
        {
            Link(a, b);
            Link(b, a);
            a.SendMessage("LateUpdate");
            var window = a.GetComponentInChildren<MeshRenderer>();
            Assert.IsTrue(window.enabled);
            Assert.IsTrue(window.sharedMaterial.shader.isSupported);
            var properties = new MaterialPropertyBlock();
            window.GetPropertyBlock(properties);
            var target = properties.GetTexture("_MainTex") as RenderTexture;
            Assert.IsTrue(target && target.IsCreated());
            var view = System.Array.Find(Resources.FindObjectsOfTypeAll<Camera>(), c => c.targetTexture == target);
            Assert.That(Vector3.Distance(view.transform.position, Vector3.right * 23), Is.LessThan(.001f));
            Assert.That(Vector3.Dot(view.transform.forward, Vector3.left), Is.GreaterThan(.999f));

            camera.nearClipPlane = .3f;
            camera.transform.position = Vector3.back * .01f;
            a.SendMessage("LateUpdate");
            Assert.IsTrue(window.enabled, "The exit view must survive inside the near clip distance.");
            Assert.That(view.transform.position.x, Is.EqualTo(20.01f).Within(.001f));
        }
        finally
        {
            var texture = camera.targetTexture;
            camera.targetTexture = null;
            Object.DestroyImmediate(texture);
            Object.DestroyImmediate(camera.gameObject);
            Object.DestroyImmediate(a);
            Object.DestroyImmediate(b);
        }
    }

    [Test]
    public void PairTransportsPlayerBothWaysWithoutImmediateReentry()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Environment/Interactables/Portal.prefab");
        var a = Object.Instantiate(prefab);
        var b = Object.Instantiate(prefab, Vector3.right * 20, Quaternion.Euler(0, 90, 0));
        var player = new GameObject("Traveller");
        var rig = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/_Project/Prefabs/Camera/VCam_Player.prefab"));
        try
        {
            var motor = player.AddComponent(System.Type.GetType("KineticPlayerMotor, Assembly-CSharp"));
            var root = new GameObject("Camera root").transform;
            root.SetParent(player.transform, false);
            root.localPosition = Vector3.up;
            var data = new SerializedObject(motor);
            data.FindProperty("cameraRoot").objectReferenceValue = root;
            data.ApplyModifiedPropertiesWithoutUndo();
            var camera = rig.GetComponent<CinemachineCamera>();
            camera.Follow = root;
            camera.InternalUpdateCameraState(Vector3.up, -1f);
            var body = player.GetComponent<Rigidbody>();
            body.position = Vector3.forward;
            body.linearVelocity = new Vector3(2, 0, -20);
            motor.SendMessage("CheckPortal");
            body.position = Vector3.back;
            motor.SendMessage("CheckPortal");
            Assert.AreEqual(Vector3.back, body.position);

            Link(a, b);
            Link(b, a);
            body.position = Vector3.forward;
            body.linearVelocity = -body.linearVelocity;
            motor.SendMessage("CheckPortal");
            Assert.That(Vector3.Distance(body.position, Vector3.right * 19), Is.LessThan(.001f));
            Assert.That(Vector3.Distance(rig.transform.position, root.position), Is.LessThan(.001f));
            Assert.That(Quaternion.Angle(rig.transform.rotation, root.rotation), Is.LessThan(.1f));
            Assert.That(body.linearVelocity.magnitude, Is.EqualTo(Mathf.Sqrt(404)).Within(.001f));
            motor.SendMessage("CheckPortal");
            Assert.That(body.position.x, Is.EqualTo(19).Within(.001f));
            body.position = Vector3.right * 21;
            body.linearVelocity = -body.linearVelocity;
            motor.SendMessage("CheckPortal");
            Assert.That(Vector3.Distance(body.position, Vector3.back), Is.LessThan(.001f));
            Assert.That(Vector3.Distance(rig.transform.position, root.position), Is.LessThan(.001f));
            root.localPosition += Vector3.up;
            camera.InternalUpdateCameraState(Vector3.up, 1f / 60);
            Assert.That(Vector3.Distance(rig.transform.position, root.position), Is.InRange(.001f, .999f));
            Assert.That(Vector3.Distance(body.linearVelocity, new Vector3(2, 0, -20)), Is.LessThan(.001f));
        }
        finally
        {
            Object.DestroyImmediate(rig);
            Object.DestroyImmediate(player);
            Object.DestroyImmediate(a);
            Object.DestroyImmediate(b);
        }
    }

    private static void Link(GameObject a, GameObject b)
    {
        var data = new SerializedObject(a.GetComponent("Portal"));
        data.FindProperty("partner").objectReferenceValue = b.GetComponent("Portal");
        data.ApplyModifiedPropertiesWithoutUndo();
    }
}
#endif
