using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using static UnityEngine.Vector3;
namespace Altitude
{
    // Reflect only local objects in the plane of the road at the player's
    // wheels. The chase view still owns exposure, fog, rain and the HUD.
    public sealed class RainMirror : IDisposable
    {
        public const int Detail=9;
        readonly Camera eye,mirror,canopy;
        readonly Transform vehicle;
        readonly RenderTexture rear;
        readonly RenderTexture reflection;
        readonly bool inspect;
        static readonly int vpID=Shader.PropertyToID("_RoadMirrorVP");
        static readonly int mapID=Shader.PropertyToID("_RoadMirrorMap");
        static readonly int weightID=Shader.PropertyToID("_RoadMirror");
        public string Mode=>mirror?inspect?"inspect":"active":RunEvidence.Arg("-altMirror")=="off"?"off":"unavailable";
        public string Coat=>canopy?"rear":"sky";
        public RainMirror(Studio s,Transform car)
        {
            eye=s.Cam;vehicle=car;
            string choice=RunEvidence.Arg("-altMirror");
            if(choice=="off")return;
            inspect=choice=="inspect";
            // Reserve layer 9 locally for the geometry that can catch a puddle.
            foreach(var mesh in s.Root.GetComponentsInChildren<MeshRenderer>(true)){
                var material=mesh.sharedMaterial;
                if(!material||!material.shader)continue;
                if(material.shader.name=="Altitude/Alpine"||material.shader.name=="Altitude/Forest")
                    mesh.gameObject.layer=mesh.transform.IsChildOf(car)?Detail+1:Detail;
            }
            reflection=new RenderTexture(1280,720,24,RenderTextureFormat.ARGBHalf){
                name="Rain • reflected road furniture",filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp,
                anisoLevel=4,useMipMap=true,autoGenerateMips=true
            };
            if(!reflection.Create()){
                Debug.LogWarning("ALTITUDE mirror unavailable");return;
            }
            mirror=Geometry.Node(s.Root,"Road reflection").gameObject.AddComponent<Camera>();
            mirror.targetTexture=reflection;
            mirror.cullingMask=(1<<Detail)|(1<<(Detail+1));
            mirror.allowMSAA=false;mirror.allowHDR=true;
            mirror.clearFlags=CameraClearFlags.SolidColor;
            mirror.backgroundColor=Geometry.C(0x283952);
            mirror.nearClipPlane=.13f;mirror.farClipPlane=220;
            mirror.depth=eye.depth-2;
            var extra=mirror.GetUniversalAdditionalCameraData();
            extra.SetRenderer(1);extra.volumeLayerMask=0;
            extra.renderShadows=false;extra.renderPostProcessing=false;
            extra.requiresColorOption=CameraOverrideOption.Off;
            extra.requiresDepthOption=CameraOverrideOption.Off;
            if(RunEvidence.Arg("-altCoat")=="off")return;
            // A small rearward capture samples the cliffs actually behind the car.
            // The car itself only appears in the pavement pass. No self feedback.
            rear=new RenderTexture(640,448,16,RenderTextureFormat.ARGBHalf){
                name="Rain • rear panorama",filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp,
                anisoLevel=2,useMipMap=true,autoGenerateMips=true
            };
            if(!rear.Create())return;
            canopy=Geometry.Node(s.Root,"Coachwork reflection").gameObject.AddComponent<Camera>();
            canopy.targetTexture=rear;canopy.cullingMask=1<<Detail;
            canopy.allowMSAA=false;canopy.allowHDR=true;
            canopy.clearFlags=CameraClearFlags.Skybox;canopy.backgroundColor=mirror.backgroundColor;
            canopy.fieldOfView=103;canopy.aspect=640f/448;
            canopy.nearClipPlane=.45f;canopy.farClipPlane=140;
            canopy.depth=eye.depth-3;
            extra=canopy.GetUniversalAdditionalCameraData();
            extra.SetRenderer(1);extra.volumeLayerMask=0;
            extra.renderShadows=false;extra.renderPostProcessing=false;
            extra.requiresColorOption=CameraOverrideOption.Off;
            extra.requiresDepthOption=CameraOverrideOption.Off;
        }
        public void Track(Vector3 point,Vector3 normal)
        {
            if(!mirror){Shader.SetGlobalFloat(weightID,0);return;}
            if(canopy){
                var back=-vehicle.forward;
                canopy.transform.SetPositionAndRotation(point+normal*1.16f+back*1.65f,
                    Quaternion.LookRotation(back+normal*.85f,normal));
                Shader.SetGlobalMatrix("_CoatVP",canopy.projectionMatrix*canopy.worldToCameraMatrix);
                Shader.SetGlobalTexture("_CoatPan",rear);
                Shader.SetGlobalFloat("_CoatOn",1);
            }
            var t=eye.transform;
            var origin=t.position-2*Dot(t.position-point,normal)*normal;
            mirror.transform.SetPositionAndRotation(origin,Quaternion.LookRotation(
                Reflect(t.forward,normal),-Reflect(t.up,normal)));
            mirror.fieldOfView=eye.fieldOfView;mirror.aspect=eye.aspect;
            mirror.ResetProjectionMatrix();
            var view=mirror.worldToCameraMatrix;
            var n=view.MultiplyVector(normal);
            var p=view.MultiplyPoint3x4(point+normal*.026f);
            var plane=new Vector4(n.x,n.y,n.z,-Dot(n,p));
            mirror.cullingMatrix=mirror.projectionMatrix*view;
            mirror.projectionMatrix=mirror.CalculateObliqueMatrix(plane);
            Shader.SetGlobalMatrix(vpID,mirror.projectionMatrix*view);
            Shader.SetGlobalTexture(mapID,reflection);
            Shader.SetGlobalFloat(weightID,inspect?2:1);
        }
        public static void Clear(){Shader.SetGlobalFloat(weightID,0);Shader.SetGlobalFloat("_CoatOn",0);}
        public void Dispose()
        {
            Clear();
            if(mirror){mirror.enabled=false;mirror.targetTexture=null;}
            if(reflection){reflection.Release();UnityEngine.Object.Destroy(reflection);}
            if(canopy){canopy.enabled=false;canopy.targetTexture=null;}
            if(rear){rear.Release();UnityEngine.Object.Destroy(rear);}
        }
    }
}
