using System.Collections.Generic;
using KineticRush.Physics;
using UnityEngine;

[DefaultExecutionOrder(200)]
public sealed partial class Portal : MonoBehaviour
{
    public enum Tint { Blue, Red }
    [SerializeField] private Tint color;
    [SerializeField] private Portal partner;
    [SerializeField, Min(0.01f), Tooltip("Crossing radius in local units. Does not resize the portal effect.")]
    private float hitboxRadius = 1f;
    [SerializeField, Tooltip("Dynamic Rigidbody layers allowed to enter here. Player traversal is independent.")]
    private LayerMask objectLayers = (1 << 7) | (1 << 8) | (1 << 9); // PushPullGround, PushPullNoGround, CoinPhysics
    [SerializeField] private bool liveView = true;
    [SerializeField, HideInInspector] private GameObject blue, red;
    [SerializeField, HideInInspector] private MeshRenderer window;

    private static readonly List<Portal> Active = new();
    private Camera view;
    private float boundsDepth;
    private RenderTexture texture;
    private readonly Plane[] planes = new Plane[6];

    public float HitboxRadius => hitboxRadius;
    public Portal Partner => partner;
    private bool Connected => partner && partner != this && partner.isActiveAndEnabled && partner.partner == this;
    private Quaternion Rotation => PortalMapping.Rotation(transform.rotation, partner.transform.rotation);
    private Vector3 Map(Vector3 point) => partner.transform.position + Rotation * (point - transform.position);

    public void RefreshColor()
    {
        if (blue) blue.SetActive(color == Tint.Blue);
        if (red) red.SetActive(color == Tint.Red);
    }

    private void OnEnable()
    {
        RefreshColor();
        Active.Add(this);
        StartCoroutine(AfterPhysics());
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        Active.Remove(this);
        if (Active.Count == 0) Starts.Clear();
        if (window) window.enabled = false;
        if (view) Destroy(view.gameObject);
        if (texture) Destroy(texture);
    }

    internal static Portal FirstCrossing(Vector3 from, Vector3 to, int objectLayer = -1)
    {
        Portal first = null;
        float nearest = float.PositiveInfinity;
        foreach (var portal in Active)
        {
            if (!portal.Connected) continue;
            if (objectLayer >= 0 && !portal.Accepts(objectLayer)) continue;
            var frame = portal.transform;
            if (PortalMapping.Crosses(frame.InverseTransformPoint(from), frame.InverseTransformPoint(to),
                    out float t, portal.hitboxRadius) && t < nearest)
            {
                nearest = t;
                first = portal;
            }
        }
        return first;
    }

    internal void Traverse(KineticPlayerMotor player, Vector3 center)
    {
        player.ExitPortal(Map(center), Rotation);
    }

    private void LateUpdate()
    {
        if (!window) return;
        window.enabled = false;
        var source = Camera.main;
        if (!liveView || !Connected || !source || !source.isActiveAndEnabled) return;
        // Keep the quad in both the CPU visibility test and Unity's render culling
        // until the eye crosses it. The shader handles near-plane clipping.
        float depth = source.nearClipPlane / Mathf.Abs(window.transform.lossyScale.z);
        if (!Mathf.Approximately(depth, boundsDepth))
        {
            boundsDepth = depth;
            var bounds = window.localBounds;
            bounds.extents = new Vector3(bounds.extents.x, bounds.extents.y, depth);
            window.localBounds = bounds;
        }
        GeometryUtility.CalculateFrustumPlanes(source, planes);
        if (!GeometryUtility.TestPlanesAABB(planes, window.bounds)) return;

        if (!view)
        {
            view = new GameObject("Portal view", typeof(Camera)).GetComponent<Camera>();
            view.enabled = false;
            view.gameObject.hideFlags = HideFlags.HideAndDontSave;
        }
        int width = Mathf.Max(1, source.pixelWidth / 2);
        int height = Mathf.Max(1, source.pixelHeight / 2);
        if (!texture || texture.width != width || texture.height != height)
        {
            if (texture) Destroy(texture);
            texture = new RenderTexture(width, height, 24);
            var properties = new MaterialPropertyBlock();
            properties.SetTexture("_MainTex", texture);
            window.SetPropertyBlock(properties);
        }

        view.CopyFrom(source);
        view.enabled = false;
        view.targetTexture = texture;
        view.useOcclusionCulling = false;
        var eye = Map(source.transform.position);
        view.transform.SetPositionAndRotation(eye, Rotation * source.transform.rotation);
        var exit = partner.transform;
        var normal = exit.forward * Mathf.Sign(Vector3.Dot(exit.position - eye, exit.forward));
        var n = view.worldToCameraMatrix.MultiplyVector(normal);
        var p = view.worldToCameraMatrix.MultiplyPoint(exit.position + normal * 0.01f);
        view.projectionMatrix = view.CalculateObliqueMatrix(new Vector4(n.x, n.y, n.z, -Vector3.Dot(n, p)));

        // No recursive views. Hide other windows during this camera's render.
        foreach (var portal in Active)
            if (portal.window) portal.window.forceRenderingOff = true;
        try
        {
            view.Render();
            window.enabled = true;
        }
        finally
        {
            foreach (var portal in Active)
                if (portal.window) portal.window.forceRenderingOff = false;
        }
    }
}
