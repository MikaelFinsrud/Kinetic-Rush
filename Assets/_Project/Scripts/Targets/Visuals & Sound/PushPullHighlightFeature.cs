using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

public sealed class PushPullHighlightFeature : ScriptableRendererFeature
{
    internal const string k_LayerName = "Push Pull Highlight";

    [SerializeField] private Shader _shader;
    private Material _material;
    private HighlightPass _pass;

    public override void Create()
    {
        CoreUtils.Destroy(_material);
        _material = _shader ? CoreUtils.CreateEngineMaterial(_shader) : null;
        _pass = new HighlightPass(_material);
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (_material != null && !renderingData.cameraData.isPreviewCamera)
            renderer.EnqueuePass(_pass);
    }

    protected override void Dispose(bool disposing) => CoreUtils.Destroy(_material);

    private sealed class HighlightPass : ScriptableRenderPass
    {
        private readonly Material _material;
        private readonly uint _mask = RenderingLayerMask.GetMask(k_LayerName);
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

        public HighlightPass(Material material)
        {
            _material = material;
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

            using var builder = graph.AddRasterRenderPass<PassData>("Push/pull highlights", out var data);
            var filter = new FilteringSettings(RenderQueueRange.opaque, camera.camera.cullingMask, _mask);
            draw.overrideMaterialPassIndex = 0;
            data.Opaque = graph.CreateRendererList(new RendererListParams(rendering.cullResults, draw, filter));
            filter.renderQueueRange = RenderQueueRange.transparent;
            draw.overrideMaterialPassIndex = 1;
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
