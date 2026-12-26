using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static Altitude.Geometry;

namespace Altitude
{
    public sealed class Studio : IDisposable
    {
        public readonly Transform Root;
        public readonly Camera Cam;
        public readonly Light Sun;
        public readonly Material matte, metal, armco, paint, glass, amber, tail, sign, cliff, granite, bark, trail, wood, snow;
        readonly List<UnityEngine.Object> owned=new List<UnityEngine.Object>();
        public readonly bool Night;
        public void Keep(Texture2D asset)=>owned.Add(asset);
        public Material Material(string shader,string label)
        {
            var a=Resources.Load<Shader>("Weather/"+shader);
            if(a==null)throw new InvalidOperationException("Missing shader "+shader);
            var m=new Material(a){name=label};
            owned.Add(m);return m;
        }
        public Material Finish(string name,float gloss=0,float glow=0,int type=0,string texture=null,float detail=0)
        {
            Material m=Material("Alpine",name);
            if(texture!=null){
                m.SetTexture("_BaseMap",Resources.Load<Texture2D>("Surfaces/"+texture));
                if(detail>0)m.SetTexture("_Normal",Resources.Load<Texture2D>("Surfaces/"+texture+"N"));
            }
            m.SetVector("_Tuning",new Vector4(detail,gloss,glow,type));
            return m;
        }
        public Studio(Transform parent,Camera cam,bool night)
        {
            Night=night;
            Shader.SetGlobalVector("_RidgeFrame",Vector4.zero);
            Root=Node(parent,"Folded Cloud • Mountain");
            Cam=cam;
            Cam.nearClipPlane=.07f;Cam.farClipPlane=14600;
            Cam.allowHDR=true;Cam.allowMSAA=true;
            Cam.clearFlags=CameraClearFlags.SolidColor;
            Cam.backgroundColor=C(night?0x415775:0x99C9ED);
            Cam.GetUniversalAdditionalCameraData().renderPostProcessing=true;
            Sun=Node(Root,"Key light").gameObject.AddComponent<Light>();
            Sun.type=LightType.Directional;
            Sun.color=C(night?0xB8D0FA:0xFFE3BA);
            Sun.intensity=night?.62f:4.25f;
            Sun.transform.rotation=Quaternion.Euler(night?33:25,night?112:127,0);
            Sun.shadows=LightShadows.Soft;
            Sun.shadowStrength=night?.92f:.88f; Sun.shadowBias=.45f; Sun.shadowNormalBias=.35f;
            SetLight();
            var vol=Node(Root,"Lens response").gameObject.AddComponent<Volume>();
            vol.isGlobal=true;
            var profile=ScriptableObject.CreateInstance<VolumeProfile>();owned.Add(profile);vol.sharedProfile=profile;
            var bloom=profile.Add<Bloom>(true);bloom.threshold.Override(night?.86f:1.32f);
            bloom.intensity.Override(night?.35f:.13f);bloom.scatter.Override(night?.68f:.58f);
            var vignette=profile.Add<Vignette>(true);vignette.intensity.Override(night?.24f:.135f);
            vignette.smoothness.Override(.44f);
            var tone=profile.Add<Tonemapping>(true);tone.mode.Override(TonemappingMode.ACES);
            var grade=profile.Add<ColorAdjustments>(true);
            grade.postExposure.Override(night?.18f:.18f);
            grade.contrast.Override(night?10.5f:8.5f);
            grade.saturation.Override(night?4.5f:3.5f);
            var ao=profile.Add<ScreenSpaceAmbientOcclusionVolumeOverride>(true);
            ao.mode=ScreenSpaceAmbientOcclusionMode.SSAO;
            ao.quality=ScreenSpaceAmbientOcclusionQuality.Custom;
            ao.depthSource=ScreenSpaceAmbientOcclusionDepthSource.Depth;
            ao.normalQuality=ScreenSpaceAmbientOcclusionNormalQuality.High;
            ao.sampleCount=ScreenSpaceAmbientOcclusionSampleCount.Medium;
            ao.blurQuality=ScreenSpaceAmbientOcclusionBlurQuality.High;
            ao.method=ScreenSpaceAmbientOcclusionNoiseMethod.InterleavedGradient;
            ao.afterOpaque=false;
            ao.downsample=false;
            ao.intensity=night?1.30f:.95f;
            ao.radius=.52f;
            ao.directLightingStrength=.26f;
            ao.falloffDistance=120f;
            matte=Finish("Basalt");
            metal=Finish("Anodized steel",.59f);
            armco=night?Finish("Wet zinc",.43f,0,8):metal;
            paint=Finish("Clearcoat",.52f,0,1);
            glass=Finish("Smoked glazing",.25f,0,2);
            amber=Finish("Marker",0,5.4f);
            tail=Finish("Stop lamp",0,5.9f,4);
            sign=Finish("Reflective vinyl",.06f,0,3);
            cliff=Finish("Fractured granite",night?.052f:.042f,0,night?9:0,"Cliff",1.35f);
            granite=Finish("Lichen",.04f,0,0,"Granite",1.4f);
            bark=Finish("Pine",0,0,0,"Bark");
            trail=Finish("Loam",.01f,0,0,"Trail",.9f);
            wood=Finish("Deck",.06f,0,0,"Wood");
            snow=Finish("Corduroy",.12f,0,0,"Snow",.41f);
        }
        Texture2D visibility,farVisibility;
        Vector4 ridgeFrame,farFrame;
        public Material Sky { get; set; }
        public void SetRidge(Texture2D map,Vector4 frame,bool outer=false)
        {
            Keep(map);
            if(outer){
                farVisibility=map;farFrame=frame;
                Shader.SetGlobalVector("_FarFrame",farFrame);
                Shader.SetGlobalTexture("_FarVisibility",farVisibility);
                return;
            }
            visibility=map;ridgeFrame=frame;
            Shader.SetGlobalTexture("_RidgeVisibility",visibility);
            Shader.SetGlobalVector("_RidgeFrame",ridgeFrame);
        }
        public void Enter()
        {
            Root.gameObject.SetActive(true);
            Cam.clearFlags=Sky?CameraClearFlags.Skybox:CameraClearFlags.SolidColor;
            Cam.backgroundColor=C(Night?0x415775:0x99C9ED);
            RenderSettings.skybox=Sky;
            SetLight();
        }
        void SetLight()
        {
            Shader.SetGlobalVector("_RidgeFrame",ridgeFrame);
            if(visibility)Shader.SetGlobalTexture("_RidgeVisibility",visibility);
            Shader.SetGlobalVector("_FarFrame",farFrame);
            if(farVisibility)Shader.SetGlobalTexture("_FarVisibility",farVisibility);
            RainMirror.Clear();
            Shader.SetGlobalVector("_RoadEye",Vector4.zero);
            RenderSettings.sun=Sun;
            Shader.SetGlobalTexture("_DirtMap",Resources.Load<Texture2D>("Surfaces/Granite"));
            Shader.SetGlobalTexture("_Pepper",Resources.Load<Texture2D>("Surfaces/RoadN"));
            if(Night)Shader.SetGlobalTexture("_CoatSky",Resources.Load<Texture2D>("Surfaces/Twilight"));
            RenderSettings.ambientMode=AmbientMode.Flat;
            RenderSettings.ambientLight=C(Night?0x667C9E:0xA9C1D0);
            Shader.SetGlobalVector("_AirLow",Night?new Vector4(.164f,.220f,.344f,0):new Vector4(.385f,.495f,.705f,0));
            Shader.SetGlobalVector("_AirHigh",Night?new Vector4(.40f,.56f,.93f,0):new Vector4(.98f,1.19f,1.64f,0));
            Shader.SetGlobalVector("_Mist",Night?new Vector4(.076f,.124f,.242f,.00110f):new Vector4(.276f,.467f,.763f,.000277f));
            Shader.SetGlobalVector("_PilotFoot",Vector4.zero);
            Shader.SetGlobalVector("_SkiBoots",Vector4.zero);
            Shader.SetGlobalVector("_TyreTrack",Vector4.zero);
            Shader.SetGlobalVector("_CarPos",Vector4.zero);
            Shader.SetGlobalVector("_CarAim",Vector3.forward);
            Shader.SetGlobalVector("_CarSide",Vector3.right);
            Shader.SetGlobalFloat("_StopAmount",0);
        }
        // Capture only the objects created by a layer builder, including its
        // detached spray, split markers and near-field vegetation.
        public GameObject Layer(string name,Action make)
        {
            var root=Node(Root,name);
            int index=Root.childCount;
            try{make();}
            finally{
                while(Root.childCount>index)Root.GetChild(index).SetParent(root,false);
            }
            return root.gameObject;
        }

        public void Dispose()
        {
            if(Root){
                Root.gameObject.SetActive(false);
                var meshes=new HashSet<Mesh>();
                foreach(var mf in Root.GetComponentsInChildren<MeshFilter>(true))
                    if(mf.sharedMesh && meshes.Add(mf.sharedMesh)) UnityEngine.Object.Destroy(mf.sharedMesh);
                UnityEngine.Object.Destroy(Root.gameObject);
            }
            foreach(var item in owned) if(item)UnityEngine.Object.Destroy(item);
            owned.Clear();
        }
    }
}
