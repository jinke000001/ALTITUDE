using System;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering;

namespace Altitude
{
    public sealed partial class AltitudeGame
    {
        readonly List<float> shotTimes=new List<float>();
        int shotId,tellId,captureSport=-1,lastCapturedRun;
        bool repeatShots;
        int studySamples=1;
        ScreenState captured=ScreenState.Play;
        bool tell,captureMap,captureLength,shotByMarker;
        void InitCaptures()
        {
            if(log.StudioRun){
                Time.captureDeltaTime=1f/60;
                chase.aspect=16f/9;
                // URP reads MSAA from the target when a camera renders to texture.
                // Request the selected pipeline's value for offscreen readback too.
                if(GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset pipeline)
                    studySamples=pipeline.msaaSampleCount;
                if(RunEvidence.Arg("-altSamples")=="1")studySamples=1;
                log.Event("readbackSamples","requested="+studySamples);
                log.Event("offscreen","simulated 60Hz / 1920x1080 / no HUD / not a performance sample");
            }
            if(string.IsNullOrEmpty(log.Folder))return;
            string marks=log.Auto?RunEvidence.Arg("-altMetres"):"";
            shotByMarker=!string.IsNullOrEmpty(marks);
            foreach(var t in (shotByMarker?marks:RunEvidence.Arg("-altShots")).Split(','))
                if(float.TryParse(t,NumberStyles.Float,CultureInfo.InvariantCulture,out var s))shotTimes.Add(s);
            shotTimes.Sort();
            tell=RunEvidence.Arg("-altTell")=="1";
            repeatShots=log.Auto&&RunEvidence.Arg("-altRepeatShots")=="1";
        }
        void Capture()
        {
            if(showCode)return;
            if(tell&&(captured!=state||captureSport!=sport||captureMap!=showingMap||captureLength!=Full)&&clockInState>(tellId==0&&state==ScreenState.Menu?1.62f:.68f)){
                captured=state;captureSport=sport;captureMap=showingMap;captureLength=Full;
                if(state!=ScreenState.Play){
                    string ui=$"ui-{tellId++:D3}-{Phase}.png";
                    log.Event("ui",ui);
                    SaveView(ui);
                }
            }
            if(demoPace&&log.Run==1&&log.Loops>1)return;
            // A fresh lap has a distinct rNN file prefix. Normal long-run
            // profiling stays free of extra readbacks unless requested.
            if(repeatShots&&lastCapturedRun!=log.Run){
                lastCapturedRun=log.Run;
                shotId=0;
            }
            if(shotId>=shotTimes.Count||state!=ScreenState.Play||(shotByMarker?Metres:elapsed)<shotTimes[shotId])return;
            string file=$"r{log.Run:D2}-{shotId++:D3}-{Mathf.RoundToInt(elapsed*1000):D6}.png";
            bool study=log.Auto&&log.StudioRun&&RunEvidence.Arg("-altLots")=="1";
            if(study)file="survey-"+file;
            log.Event("shot",file+" "+Metres.ToString("F1"));
            if(study)StationStudy(shotId-1,file);
            else{
                if(log.Auto&&sport==Rally)valley.trees.Project(chase,Path.Combine(log.Folder,file+".trees.csv"));
                SaveView(file);
            }
        }
        // QA-only scouting views. Store a distinct file name and pose so
        // diagnostic frames cannot enter replay movies or performance tests.
        void StationStudy(int n,string file)
        {
            var tr=chase.transform;
            var before=tr.position;
            var rotation=tr.rotation;
            float fov=chase.fieldOfView;
            (Vector3 p,Vector3 centre,float angle) shot=n switch{
                0=>(new Vector3(-265,329,-65),new Vector3(-265,62,-65),37),
                1=>(new Vector3(-195,103,-181),new Vector3(-267,64,-49),41),
                2=>(new Vector3(-262,82,-146),new Vector3(-246,68,-34),35),
                3=>(new Vector3(-324,124,-137),new Vector3(-296,62,-61),45),
                4=>(new Vector3(-149,74,-6),new Vector3(-238,65,-41),35),
                5=>(new Vector3(-250,71,-10),new Vector3(-292,67,-59),48),
                6=>(new Vector3(-266,73,-31),new Vector3(-304,66,-80),51),
                7=>(new Vector3(-302,71,-64),new Vector3(-337,66,-114),61),
                8=>(new Vector3(-375,152,-39),new Vector3(-299,63,-59),49),
                10=>(new Vector3(-321,74,-87),new Vector3(-329,67,-100),59),
                11=>(new Vector3(-346,85,-123),new Vector3(-329,64,-100),54),
                12=>(new Vector3(-331,61,-115),new Vector3(-334,65,-92),64),
                _=>(new Vector3(-271,145,79),new Vector3(-252,66,-37),48)
            };
            try{
                tr.SetPositionAndRotation(shot.p,Quaternion.LookRotation(shot.centre-shot.p,n==0?Vector3.forward:Vector3.up));
                chase.fieldOfView=shot.angle;
                log.Event("inspection","village "+n);
                if(sport==Rally)valley.trees.Project(chase,Path.Combine(log.Folder,file+".trees.csv"));
                SaveView(file);
            }finally{
                tr.SetPositionAndRotation(before,rotation);
                chase.fieldOfView=fov;
            }
        }
        void SaveView(string name)
        {
            var path=Path.Combine(log.Folder,name);
            if(log.Auto&&RunEvidence.Arg("-altSight")=="1"){
                var eye=chase.transform;
                var p=eye.position;var f=eye.forward;var u=eye.up;
                float size=chase.orthographic?-chase.orthographicSize:chase.fieldOfView;
                log.Event("sight",FormattableString.Invariant($"{name} {p.x:R} {p.y:R} {p.z:R} {f.x:R} {f.y:R} {f.z:R} {u.x:R} {u.y:R} {u.z:R} {size:R} {chase.aspect:R} {chase.farClipPlane:R}"));
            }
            if(!log.StudioRun){ScreenCapture.CaptureScreenshot(path);return;}
            // A locked display can't present or run IMGUI. Only request the
            // underlying cameras, in the same order as the live render.
            var before=RenderTexture.active;
            var target=RenderTexture.GetTemporary(1920,1080,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,studySamples);
            RenderTexture resolved=null;
            Texture2D pixels=null;
            try{
                var layers=Camera.allCameras;
                Array.Sort(layers,(a,b)=>a.depth.CompareTo(b.depth));
                foreach(var cam in layers){
                    if(cam==chase||!cam.targetTexture||cam.depth>=chase.depth)continue;
                    RenderPipeline.SubmitRenderRequest(cam,new RenderPipeline.StandardRequest{destination=cam.targetTexture});
                }
                RenderPipeline.SubmitRenderRequest(chase,new RenderPipeline.StandardRequest{destination=target});
                if(target.antiAliasing>1){
                    resolved=RenderTexture.GetTemporary(target.width,target.height,0,target.format,RenderTextureReadWrite.sRGB);
                    Graphics.Blit(target,resolved);
                }
                RenderTexture.active=resolved?resolved:target;
                log.Event("readbackTarget",name+" "+target.antiAliasing+"x");
                pixels=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
                pixels.ReadPixels(new Rect(0,0,target.width,target.height),0,0,false);
                File.WriteAllBytes(path,pixels.EncodeToPNG());
            }catch(Exception e){
                log.Event("captureFailed",e.GetType().Name);
                Debug.LogException(e);enabled=false;Application.Quit(6);
            }finally{
                RenderTexture.active=before;
                if(resolved)RenderTexture.ReleaseTemporary(resolved);
                RenderTexture.ReleaseTemporary(target);
                if(pixels)Destroy(pixels);
            }
        }
    }
}
