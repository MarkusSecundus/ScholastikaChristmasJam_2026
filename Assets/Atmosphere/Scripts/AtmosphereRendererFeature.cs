using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Draws <see cref="WaterSurface"/>, <see cref="HeightFog"/> and <see cref="LocalFogVolume"/> as one full screen pass.
/// Does nothing in scenes that contain none of them.
/// </summary>
public class AtmosphereRendererFeature : ScriptableRendererFeature
{
    [SerializeField] Shader compositeShader;
    [SerializeField] Shader depthShader;

    [SerializeField, Tooltip("Sprites on these layers are fogged by their own distance.")]
    LayerMask spriteDepthLayers = ~0;

    [SerializeField, Range(0.01f, 0.99f), Tooltip("Sprite pixels more transparent than this are fogged like whatever is behind them.")]
    float alphaCutoff = 0.5f;

    [SerializeField, Tooltip("Also controlled by the fog toggle of the Scene view.")]
    bool showInSceneView = true;

    Material _composite, _depth;
    Texture2D _clear;
    AtmospherePass _pass;
    BackgroundPass _background;

    public override void Create()
    {
        if (!compositeShader) compositeShader = Shader.Find("Hidden/Atmosphere/Composite");
        if (!depthShader) depthShader = Shader.Find("Hidden/Atmosphere/Depth");
        _pass = new AtmospherePass { renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing };
        _pass.ConfigureInput(ScriptableRenderPassInput.Depth);
        _pass.requiresIntermediateTexture = true;
        _background = new BackgroundPass { renderPassEvent = RenderPassEvent.BeforeRenderingTransparents };
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (!WaterSurface.Active && !HeightFog.Active && LocalFogVolume.All.Count == 0) return;

        var camera = renderingData.cameraData.camera;
        var type = renderingData.cameraData.cameraType;
        if (type == CameraType.Preview || type == CameraType.Reflection) return;
        if (type == CameraType.SceneView && (!showInSceneView || !CoreUtils.IsSceneViewFogEnabled(camera))) return;
        if (renderingData.cameraData.renderType == CameraRenderType.Overlay) return;

        if (!compositeShader || !depthShader) return;
        if (!_composite) _composite = CoreUtils.CreateEngineMaterial(compositeShader);
        if (!_depth) _depth = CoreUtils.CreateEngineMaterial(depthShader);
        if (!_clear)
        {
            // Sprite renderers bring their own texture. Everything else samples this one and is skipped.
            _clear = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            _clear.SetPixel(0, 0, Color.clear);
            _clear.Apply();
        }
        _depth.SetTexture("_MainTex", _clear);

        Shader.SetGlobalFloat("_AtmosphereAlphaCutoff", alphaCutoff);
        _pass.Setup(_composite, _depth, spriteDepthLayers);
        _pass.UploadSettings(camera);
        if (WaterSurface.Active)
        {
            _background.material = _composite;
            renderer.EnqueuePass(_background);
        }
        renderer.EnqueuePass(_pass);
    }

    protected override void Dispose(bool disposing)
    {
        CoreUtils.Destroy(_composite);
        CoreUtils.Destroy(_depth);
        CoreUtils.Destroy(_clear);
        _composite = _depth = null;
        _clear = null;
    }

    /// <summary>Paints the empty background (and the sky above water) before the transparent objects draw.</summary>
    class BackgroundPass : ScriptableRenderPass
    {
        class Data
        {
            public Material material;
        }

        public Material material;

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            var resources = frameData.Get<UniversalResourceData>();
            if (resources.isActiveTargetBackBuffer) return;

            using var builder = renderGraph.AddRasterRenderPass<Data>("Atmosphere Background", out var data);
            data.material = material;
            builder.SetRenderAttachment(resources.activeColorTexture, 0);
            builder.SetRenderAttachmentDepth(resources.activeDepthTexture, AccessFlags.ReadWrite);
            builder.SetRenderFunc(static (Data d, RasterGraphContext context) =>
                context.cmd.DrawProcedural(Matrix4x4.identity, d.material, 1, MeshTopology.Triangles, 3));
        }
    }

    class AtmospherePass : ScriptableRenderPass
    {
        static readonly List<ShaderTagId> s_spriteTags = new List<ShaderTagId>
        {
            new ShaderTagId("SRPDefaultUnlit"),
            new ShaderTagId("Universal2D"),
            new ShaderTagId("UniversalForward"),
            new ShaderTagId("UniversalForwardOnly"),
        };
        static readonly int s_depthId = Shader.PropertyToID("_AtmosphereDepth");

        Material _composite, _depth;
        LayerMask _layers;

        readonly List<LocalFogVolume> _sorted = new List<LocalFogVolume>();
        readonly Matrix4x4[] _matrices = new Matrix4x4[LocalFogVolume.MaxVisible];
        readonly Vector4[] _colors = new Vector4[LocalFogVolume.MaxVisible];
        readonly Vector4[] _params = new Vector4[LocalFogVolume.MaxVisible];
        readonly Vector4[] _drifts = new Vector4[LocalFogVolume.MaxVisible];

        class DepthData
        {
            public Material material;
            public TextureHandle cameraDepth;
            public RendererListHandle sprites;
        }

        class CompositeData
        {
            public Material material;
            public TextureHandle color, depth;
        }

        public void Setup(Material composite, Material depth, LayerMask layers)
        {
            _composite = composite;
            _depth = depth;
            _layers = layers;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            var resources = frameData.Get<UniversalResourceData>();
            if (resources.isActiveTargetBackBuffer) return;
            var cameraData = frameData.Get<UniversalCameraData>();
            var renderingData = frameData.Get<UniversalRenderingData>();
            var lightData = frameData.Get<UniversalLightData>();

            var color = resources.activeColorTexture;

            var colorDesc = renderGraph.GetTextureDesc(color);
            colorDesc.name = "_AtmosphereSource";
            colorDesc.msaaSamples = MSAASamples.None;
            colorDesc.clearBuffer = false;
            colorDesc.depthBufferBits = DepthBits.None;
            var colorCopy = renderGraph.CreateTexture(colorDesc);
            renderGraph.AddBlitPass(color, colorCopy, Vector2.one, Vector2.zero, passName: "Atmosphere Copy Color");

            var depthDesc = colorDesc;
            depthDesc.name = "_AtmosphereDepth";
            depthDesc.format = GraphicsFormat.D32_SFloat;
            depthDesc.filterMode = FilterMode.Point;
            depthDesc.clearBuffer = true;
            var depth = renderGraph.CreateTexture(depthDesc);

            // Scene depth + transparent sprites, which do not write depth on their own.
            using (var builder = renderGraph.AddRasterRenderPass<DepthData>("Atmosphere Depth", out var data))
            {
                data.material = _depth;
                data.cameraDepth = resources.cameraDepthTexture;

                var drawing = RenderingUtils.CreateDrawingSettings(s_spriteTags, renderingData, cameraData, lightData, SortingCriteria.CommonTransparent);
                // overrideShader would keep each sprite's texture by itself, but does not draw sprite renderers.
                drawing.overrideMaterial = _depth;
                drawing.overrideMaterialPassIndex = 1;
                var filtering = new FilteringSettings(RenderQueueRange.transparent, _layers);
                data.sprites = renderGraph.CreateRendererList(new RendererListParams(renderingData.cullResults, drawing, filtering));

                builder.UseTexture(data.cameraDepth);
                builder.UseRendererList(data.sprites);
                builder.SetRenderAttachmentDepth(depth, AccessFlags.Write);
                builder.SetRenderFunc(static (DepthData d, RasterGraphContext context) =>
                {
                    Blitter.BlitTexture(context.cmd, d.cameraDepth, new Vector4(1, 1, 0, 0), d.material, 0);
                    context.cmd.DrawRendererList(d.sprites);
                    foreach (var renderer in FogDepth.All)
                        if (renderer && renderer.enabled)
                            context.cmd.DrawRenderer(renderer, d.material, 0, 2);
                });
            }

            using (var builder = renderGraph.AddRasterRenderPass<CompositeData>("Atmosphere Composite", out var data))
            {
                data.material = _composite;
                data.color = colorCopy;
                data.depth = depth;

                builder.UseTexture(data.color);
                builder.UseTexture(data.depth);
                builder.AllowGlobalStateModification(true);
                builder.SetRenderAttachment(color, 0, AccessFlags.Write);
                builder.SetRenderFunc(static (CompositeData d, RasterGraphContext context) =>
                {
                    context.cmd.SetGlobalTexture(s_depthId, d.depth);
                    Blitter.BlitTexture(context.cmd, d.color, new Vector4(1, 1, 0, 0), d.material, 0);
                });
            }
        }

        public void UploadSettings(Camera camera)
        {
            _composite.SetFloat("_AtmosphereTime", WaterSurface.CurrentTime);

            var water = WaterSurface.Active;
            _composite.SetFloat("_WaterEnabled", water ? 1 : 0);
            if (water) water.Apply(_composite);

            var fog = HeightFog.Active;
            if (fog) fog.Apply(_composite);
            else _composite.SetVector("_HeightFog", Vector4.zero);

            // Farthest first, so that nearer volumes are composited on top.
            var eye = camera.transform.position;
            _sorted.Clear();
            _sorted.AddRange(LocalFogVolume.All);
            _sorted.Sort((a, b) => (b.transform.position - eye).sqrMagnitude.CompareTo((a.transform.position - eye).sqrMagnitude));
            if (_sorted.Count > LocalFogVolume.MaxVisible)
                _sorted.RemoveRange(0, _sorted.Count - LocalFogVolume.MaxVisible);

            for (int i = 0; i < _sorted.Count; ++i)
            {
                var v = _sorted[i];
                _matrices[i] = v.transform.worldToLocalMatrix;
                var c = WaterSurface.Linear(v.color);
                _colors[i] = new Vector4(c.x, c.y, c.z, v.density);
                _params[i] = new Vector4((int)v.shape, v.edgeSoftness, v.noiseStrength, v.noiseScale);
                _drifts[i] = v.drift;
            }

            _composite.SetInt("_LocalFogCount", _sorted.Count);
            _composite.SetMatrixArray("_LocalFogWorldToLocal", _matrices);
            _composite.SetVectorArray("_LocalFogColor", _colors);
            _composite.SetVectorArray("_LocalFogParams", _params);
            _composite.SetVectorArray("_LocalFogDrift", _drifts);
        }
    }
}
