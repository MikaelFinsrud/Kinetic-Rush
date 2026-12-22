using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

public sealed class PushPullHighlightFeature : ScriptableRendererFeature
{
    internal const string k_LayerName = "Push Pull Highlight";

    [SerializeField] private Shader _shader;
    [SerializeField] private Shader _fractureShader;
    private Material _fractureMaterial;
    private HighlightPass _fractures;
    private Material _material;
    private HighlightPass _pass;

    public override void Create()
    {
        CoreUtils.Destroy(_material);
        _material = _shader ? CoreUtils.CreateEngineMaterial(_shader) : null;
        _pass = new HighlightPass(_material, k_LayerName, 1);
        CoreUtils.Destroy(_fractureMaterial);
        _fractureMaterial = _fractureShader ? CoreUtils.CreateEngineMaterial(_fractureShader) : null;
        _fractures = new HighlightPass(_fractureMaterial, DestructibleVisuals.LayerName, 0);
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (_fractureMaterial != null && !renderingData.cameraData.isPreviewCamera)
            renderer.EnqueuePass(_fractures);
        if (_material != null && !renderingData.cameraData.isPreviewCamera)
            renderer.EnqueuePass(_pass);
    }

    protected override void Dispose(bool disposing)
    {
        CoreUtils.Destroy(_material);
        CoreUtils.Destroy(_fractureMaterial);
    }

    private sealed class HighlightPass : ScriptableRenderPass
    {
        private readonly Material _material;
        private readonly uint _mask;
        private readonly string _label;
        private readonly int _transparentPass;
        private readonly List<ShaderTagId> _tags = new()
        {
            new ShaderTagId("UniversalForward"), new ShaderTagId("UniversalForwardOnly"),
            new ShaderTagId("SRPDefaultUnlit"), new ShaderTagId("UniversalGBuffer")
        };

        private sealed class PassData
        {
            public RendererListHandle Opaque;
            public RendererListHandle Transparent;
        }

        public HighlightPass(Material material, string layer, int transparentPass)
        {
            _material = material;
            _mask = RenderingLayerMask.GetMask(layer);
            _label = layer;
            _transparentPass = transparentPass;
            renderPassEvent = RenderPassEvent.AfterRenderingTransparents;
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
        {
            var resources = frameData.Get<UniversalResourceData>();
            var rendering = frameData.Get<UniversalRenderingData>();
            var camera = frameData.Get<UniversalCameraData>();
            var lights = frameData.Get<UniversalLightData>();
            var draw = RenderingUtils.CreateDrawingSettings(_tags, rendering, camera, lights, SortingCriteria.None);
            draw.overrideMaterial = _material;
            draw.perObjectData = PerObjectData.None;

            using var builder = graph.AddRasterRenderPass<PassData>(_label, out var data);
            var filter = new FilteringSettings(RenderQueueRange.opaque, camera.camera.cullingMask, _mask);
            draw.overrideMaterialPassIndex = 0;
            data.Opaque = graph.CreateRendererList(new RendererListParams(rendering.cullResults, draw, filter));
            filter.renderQueueRange = RenderQueueRange.transparent;
            draw.overrideMaterialPassIndex = _transparentPass;
            data.Transparent = graph.CreateRendererList(new RendererListParams(rendering.cullResults, draw, filter));
            builder.UseRendererList(data.Opaque);
            builder.UseRendererList(data.Transparent);
            builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
            builder.SetRenderAttachmentDepth(resources.activeDepthTexture, AccessFlags.Read);
            builder.SetRenderFunc(static (PassData pass, RasterGraphContext context) =>
            {
                context.cmd.DrawRendererList(pass.Opaque);
                context.cmd.DrawRendererList(pass.Transparent);
            });
        }
    }
}
