using System.Collections.Generic;
using UnityEngine;

// The shared URP pass draws only the visible LOD and leaves source materials intact.
[ExecuteAlways, DisallowMultipleComponent]
public sealed class DestructibleVisuals : MonoBehaviour
{
    internal const string LayerName = "Destructible Fractures";

    [System.Serializable]
    public sealed class Settings
    {
        [Header("Fractures")]
        [Tooltip("Higher density produces smaller, more numerous fractures. Scaled to each mesh.")]
        [Range(.5f, 10)] public float crackDensity = 1.85f;
        [Range(0, 1)] public float coverage = .56f;
        [Range(.0005f, .03f)] public float crackWidth = .005f;
        [Range(0, .45f)] public float jaggedness = .19f;
        [Range(0, 1)] public float edgeContrast = .56f;
        [Range(0, 100)] public int seed = 7;
        [Header("Light")]
        public Color tint = new Color(.396f,1,.816f);
        [Tooltip("Fraction of the pattern surrounded by a luminous halo.")]
        [Range(0, 1)] public float glowDensity = .7f;
        [Range(0, 5)] public float brightness = .8f;
        [Range(.001f, .1f)] public float spread = .017f;

        public void Apply(MaterialPropertyBlock block, float scale, Settings local = null, Overrides use = default)
        {
            block.SetFloat("_FractureScale", scale);
            block.SetColor("_FractureTint", use.tint ? local.tint : tint);
            block.SetFloat("_FractureDensity", use.crackDensity ? local.crackDensity : crackDensity);
            block.SetFloat("_FractureWidth", use.crackWidth ? local.crackWidth : crackWidth);
            block.SetFloat("_FractureCoverage", use.coverage ? local.coverage : coverage);
            block.SetFloat("_FractureWarp", use.jaggedness ? local.jaggedness : jaggedness);
            block.SetFloat("_FractureSeed", use.seed ? local.seed : seed);
            block.SetFloat("_FractureGlow", use.brightness ? local.brightness : brightness);
            block.SetFloat("_FractureSpread", use.spread ? local.spread : spread);
            block.SetFloat("_FractureGlowDensity", use.glowDensity ? local.glowDensity : glowDensity);
            block.SetFloat("_FractureContrast", use.edgeContrast ? local.edgeContrast : edgeContrast);
        }
    }

    [System.Serializable]
    public struct Overrides
    {
        public bool crackDensity, coverage, crackWidth, jaggedness, edgeContrast, seed;
        public bool tint, glowDensity, brightness, spread;
    }

    [SerializeField] private Overrides overrides;
    [SerializeField] private Settings look = new Settings();
    private readonly List<Renderer> meshes = new();
    private readonly List<Material> slots = new();
    private MaterialPropertyBlock block;
    private bool dirty;
    private uint mask;
    private int appliedRevision;

    private void OnEnable()
    {
        mask = RenderingLayerMask.GetMask(LayerName);
        block ??= new MaterialPropertyBlock();
        Refresh();
#if UNITY_EDITOR
        // ExecuteAlways.Update can stay idle when only a ScriptableObject changes.
        if (!Application.IsPlaying(gameObject)) UnityEditor.EditorApplication.update += RefreshEditor;
#endif
    }

#if UNITY_EDITOR
    private void RefreshEditor()
    {
        if (!dirty && appliedRevision == DestructibleVisualConfig.Revision) return;
        Refresh();
        UnityEditor.SceneView.RepaintAll();
    }
#endif

    private void OnValidate() => dirty = true;
    private void OnTransformChildrenChanged() => dirty = true;

    private void Update()
    {
        if (dirty || appliedRevision != DestructibleVisualConfig.Revision) Refresh();
    }

    private void OnDisable()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.update -= RefreshEditor;
#endif
        foreach (var mesh in meshes)
            if (mesh) mesh.renderingLayerMask &= ~mask;
        meshes.Clear();
    }

    private void Refresh()
    {
        dirty = false;
        var config = DestructibleVisualConfig.Global;
        var defaults = config ? config.look : look;
        appliedRevision = DestructibleVisualConfig.Revision;
        foreach (var old in meshes)
            if (old) old.renderingLayerMask &= ~mask;
        GetComponentsInChildren(true, meshes);
        for (int i = meshes.Count - 1; i >= 0; i--)
        {
            var mesh = meshes[i];
            if (!(mesh is MeshRenderer || mesh is SkinnedMeshRenderer) ||
                mesh.GetComponentInParent<DestructibleVisuals>(true) != this)
            {
                meshes.RemoveAt(i);
                continue;
            }

            mesh.renderingLayerMask |= mask;
            // Match the preview's 2.15-unit framing regardless of mesh size.
            Vector3 size = Vector3.Scale(mesh.localBounds.size, mesh.transform.lossyScale);
            float scale = 2.15f / Mathf.Max(.001f, Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
            mesh.GetPropertyBlock(block);
            defaults.Apply(block, scale, look, overrides);
            mesh.SetPropertyBlock(block);
            mesh.GetSharedMaterials(slots);
            for (int slot = 0; slot < slots.Count; slot++)
            {
                mesh.GetPropertyBlock(block, slot);
                if (block.isEmpty) continue;
                defaults.Apply(block, scale, look, overrides);
                mesh.SetPropertyBlock(block, slot);
            }
        }
        slots.Clear();
    }
}
