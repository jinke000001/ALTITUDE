using UnityEngine.Rendering.Universal;

namespace Altitude
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class TargetSize : ScriptableRendererFeature
    {
        public static int Width,Height;
        public override void Create(){}
        public override void AddRenderPasses(ScriptableRenderer renderer,ref RenderingData data)
        {
            if(data.cameraData.cameraType!=UnityEngine.CameraType.Game||data.cameraData.camera.targetTexture)return;
            var desc=data.cameraData.cameraTargetDescriptor;
            Width=desc.width;
            Height=desc.height;
        }
    }
}
