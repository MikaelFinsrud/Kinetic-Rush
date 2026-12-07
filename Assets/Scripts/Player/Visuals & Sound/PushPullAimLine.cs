using System;
using UnityEngine;
using UnityEngine.Rendering;

internal sealed class PushPullAimLine : IDisposable
{
    // Start offscreen so the visible line enters through the bottom edge.
    private const float k_ViewportStartHeight = -0.08f;
    private const float k_NearClipPadding = 0.05f;

    private readonly LineRenderer _line;
    private readonly Material _material;

    private PushPullAimLine(LineRenderer line, Material material)
    {
        _line = line;
        _material = material;
    }

    public static PushPullAimLine Create(Transform parent, float width)
    {
        if (width <= 0f)
            return null;

        // The project already includes the sprite shader, which uses the line's vertex colors.
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null)
        {
            Debug.LogError("The push/pull aim line needs the Sprites/Default shader.", parent);
            return null;
        }

        var lineObject = new GameObject("Push/Pull Aim Line");
        lineObject.transform.SetParent(parent, false);
        var material = new Material(shader);
        var line = lineObject.AddComponent<LineRenderer>();
        line.sharedMaterial = material;
        line.positionCount = 2;
        line.useWorldSpace = true;
        line.widthMultiplier = width;
        // Keep the end nearest the camera thin under perspective projection.
        line.widthCurve = AnimationCurve.Linear(0f, 0.08f, 1f, 1f);
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.enabled = false;
        return new PushPullAimLine(line, material);
    }

    public void Show(Camera camera, Vector3 end, Color color)
    {
        Vector3 start = camera.ViewportToWorldPoint(
            new Vector3(0.5f, k_ViewportStartHeight, camera.nearClipPlane + k_NearClipPadding));
        _line.SetPosition(0, start);
        _line.SetPosition(1, end);
        _line.startColor = color;
        _line.endColor = color;
        _line.enabled = true;
    }

    public void Hide()
    {
        if (_line != null)
            _line.enabled = false;
    }

    public void Dispose()
    {
        if (_line != null)
            UnityEngine.Object.Destroy(_line.gameObject);
        UnityEngine.Object.Destroy(_material);
    }
}
