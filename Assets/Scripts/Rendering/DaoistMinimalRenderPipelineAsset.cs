using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Homm3.Rendering
{
    /// <summary>
    /// Ultra-lightweight Scriptable Render Pipeline Asset for Unity 7 WebGL / Mobile / PC.
    /// Avoids multi-megabyte URP shader bloat (keeping MiniGame initial package <= 1.5 MiB)
    /// while cleanly clearing the camera framebuffer and rendering all ScreenSpaceOverlay UGUI canvases.
    /// </summary>
    [CreateAssetMenu(menuName = "Homm3/Minimal Render Pipeline Asset")]
    public sealed class DaoistMinimalRenderPipelineAsset : RenderPipelineAsset<DaoistMinimalRenderPipeline>
    {
        protected override RenderPipeline CreatePipeline() => new DaoistMinimalRenderPipeline();
    }

    public sealed class DaoistMinimalRenderPipeline : RenderPipeline
    {
        private readonly CommandBuffer _cmd = new CommandBuffer { name = "Homm3ClearAndUI" };

        protected override void Render(ScriptableRenderContext context, List<Camera> cameras)
        {
            BeginContextRendering(context, cameras);
            for (int i = 0; i < cameras.Count; i++)
            {
                var cam = cameras[i];
                if (cam == null) continue;
                BeginCameraRendering(context, cam);
                context.SetupCameraProperties(cam);

                _cmd.Clear();
                _cmd.SetRenderTarget(BuiltinRenderTextureType.CameraTarget);
                _cmd.ClearRenderTarget(true, true, cam.backgroundColor);
                context.ExecuteCommandBuffer(_cmd);

                // Renders ScreenSpaceOverlay UGUI Canvas (Lobby, Conscience Store, Overworld, 11x7 Hex Board)
                context.DrawUIOverlay(cam);
                EndCameraRendering(context, cam);
            }
            context.Submit();
            EndContextRendering(context, cameras);
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            _cmd.Release();
        }
    }
}
