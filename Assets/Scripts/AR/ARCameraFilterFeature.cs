using Mothlight.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace Mothlight.AR
{
    public class ARCameraFilterFeature : ScriptableRendererFeature
    {
        private sealed class FilterPass : ScriptableRenderPass
        {
            private static readonly int NightFactorId = Shader.PropertyToID("_NightFactor");
            private static readonly int LanternGlowId = Shader.PropertyToID("_LanternGlow");

            private readonly Material material;
            private readonly int targetWidth;
            private readonly bool upscaleToFull;

            public FilterPass(Material material, RenderPassEvent passEvent, int targetWidth, bool upscaleToFull)
            {
                this.material = material;
                this.targetWidth = targetWidth;
                this.upscaleToFull = upscaleToFull;
                renderPassEvent = passEvent;
                requiresIntermediateTexture = true;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                if (material == null)
                {
                    return;
                }

                var resourceData = frameData.Get<UniversalResourceData>();
                if (resourceData.isActiveTargetBackBuffer)
                {
                    return;
                }

                TextureHandle source = resourceData.activeColorTexture;
                if (!source.IsValid())
                {
                    return;
                }

                GameManager game = GameManager.Instance;
                float nightFactor = game != null && game.Sky != null ? game.Sky.Current.NightFactor : 0.5f;
                material.SetFloat(NightFactorId, nightFactor);
                material.SetFloat(LanternGlowId, AREnvironmentLight.Active != null ? AREnvironmentLight.Active.LanternGlow : 0f);

                TextureDesc sourceDesc = renderGraph.GetTextureDesc(source);
                TextureDesc smallDesc = sourceDesc;
                int shortSide = Mathf.Min(smallDesc.width, smallDesc.height);
                int targetShort = Mathf.Clamp(targetWidth, 120, 480);
                if (shortSide > targetShort)
                {
                    float scale = (float)targetShort / shortSide;
                    smallDesc.width = Mathf.Max(64, Mathf.RoundToInt(smallDesc.width * scale));
                    smallDesc.height = Mathf.Max(64, Mathf.RoundToInt(smallDesc.height * scale));
                }

                smallDesc.name = "ARCameraFilterSmall";
                smallDesc.clearBuffer = false;
                smallDesc.depthBufferBits = 0;
                smallDesc.msaaSamples = MSAASamples.None;
                smallDesc.filterMode = FilterMode.Point;

                TextureHandle small = renderGraph.CreateTexture(smallDesc);
                renderGraph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(source, small, material, 0), "MothlightARCameraFilter");

                if (upscaleToFull)
                {
                    TextureDesc fullDesc = sourceDesc;
                    fullDesc.name = "ARCameraFilterColor";
                    fullDesc.clearBuffer = false;
                    fullDesc.depthBufferBits = 0;
                    TextureHandle dest = renderGraph.CreateTexture(fullDesc);
                    renderGraph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(small, dest, material, 1), "MothlightARCameraFilterUpscale");
                    resourceData.cameraColor = dest;
                }
                else
                {
                    resourceData.cameraColor = small;
                }
            }
        }

        [SerializeField] private Material filterMaterial;
        [SerializeField] private int targetPixelWidth = 240;

        private FilterPass beforeOpaquesPass;
        private FilterPass postPass;

        public override void Create()
        {
            beforeOpaquesPass = new FilterPass(filterMaterial, RenderPassEvent.BeforeRenderingOpaques + 1, targetPixelWidth, true);
            postPass = new FilterPass(filterMaterial, RenderPassEvent.BeforeRenderingPostProcessing, Mathf.Max(targetPixelWidth, 360), false);
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (filterMaterial == null || beforeOpaquesPass == null || postPass == null)
            {
                return;
            }

            if (renderingData.cameraData.cameraType != CameraType.Game)
            {
                return;
            }

            if (GameManager.Instance != null && GameManager.Instance.IsTerrariumMode)
            {
                return;
            }

            Camera cam = renderingData.cameraData.camera;
            if (cam == null || !cam.TryGetComponent(out ARCameraBackground bg))
            {
                return;
            }

            renderer.EnqueuePass(bg.currentRenderingMode == XRCameraBackgroundRenderingMode.BeforeOpaques
                ? beforeOpaquesPass
                : postPass);
        }
    }
}
