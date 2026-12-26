// Offline pose and viewport tests against the actual authored vertex clouds.
// Never compile into Unity. In this harness the Camera is a measurement device only.
using System;
using System.IO;
using System.Collections.Generic;
using System.Text.Json;
using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;

namespace Altitude
{
    static class Probe
    {
        static string output;
        static bool strict;
        static readonly Dictionary<string,Vector3[]> meshes=new();
        static readonly Dictionary<string,Vector3> standard=new();

        static float[] xyz(Vector3 v)=>new[]{v.x,v.y,v.z};
        struct Bounds
        {
            public float l=99,r=-99,b=99,t=-99,z=99,y=99;
            public Bounds(){}
            public float Width=>r-l;
            public float Height=>t-b;
            public float X=>(r+l)*.5f;
            public float Y=>(t+b)*.5f;
            public float Margin=>Min(Min(l,b),Min(1-r,1-t));
            public void Grow(float h,float v,float d,float ground)
            {
                l=Min(l,h);r=Max(r,h);b=Min(b,v);t=Max(t,v);
                z=Min(z,d);y=Min(y,ground);
            }
        }
        readonly struct Part
        {
            public readonly Vector3 p,x,y,z;
            public readonly bool visible=true;
            public Part(Transform tr,Vector3 offset,bool mirror)
            {
                var q=Quaternion.Inverse(tr.rest);
                p=tr.position-offset;
                x=tr.TransformVector(q*right)*(mirror?-1:1);
                y=tr.TransformVector(q*up);
                z=tr.TransformVector(q*forward);
                for(var t=tr;t!=null;t=t.parent)if(!t.activeSelf)visible=false;
            }
            public Vector3 At(Vector3 v)=>p+x*v.x+y*v.y+z*v.z;
            public Vector3 At(float a,float b,float c)=>p+x*a+y*b+z*c;
            public object Dump()=>new{p=xyz(p),x=xyz(x),y=xyz(y),z=xyz(z),visible};
        }
        static void Analyze(string label,float aspect,int variant,bool digital,bool stress,int skip,int stride)
        {
            bool abuse=label.StartsWith("load");
            bool course=label.StartsWith("course");
            var camera=new Studio{variant=variant};camera.Cam.aspect=aspect;
            var actor=new Transform("Actor");
            var view=new WingView(camera,actor);
            var pilot=new WingPilot();
            var b=new WingMotion();
            var M=camera.nodes;
            if(stress)b.Reset(new(0,750,0),new(0,-16,-40));
            else b.Launch(new(542,690,1170),new(-330,-240,-466));
            float maxTurn=0,maxDelta=0,minMargin=1,minChute=1,minFoot=99,maxFoot=-99,errLine=0,maxY=0,maxGrip=0;
            float w=0,h=0,wmin=1,wmax=0,twist=0,move=0,yawPeak=0,minFov=99,maxFov=0;
            int samples=0,steps=0,post=-1;
            using var csv=new StreamWriter(Path.Combine(output,label+".csv"));
            csv.WriteLine("seconds,after,bank,turn,pitch,deploy,brake,speed,fov,yawDelta,roll,camRelDelta,actorX,actorY,actorW,actorH,actorBottom,canopyTop,canopyW,footLeft,footRight,grip,ankleSeparation,bridgeX,bridgeY,wristSpeed,offsetHarness,clothGround,plantDrift,skyFrac,gateX,gateY,gateGap,gateDistance,viewDown");
            float launchMin=1,launchMax=0,skyMin=1,under=1,menuX=0;
            float worstLink=-99,maxWristSpeed=0,maxFootDrift=0,minClothGround=99,groundPatch=99,minDepth=99;
            Vector3 oldRight=zero,oldLeft=zero,plant=zero;
            int lastFrame=-1;
            var recorded=new HashSet<string>();
            var pieces=new Dictionary<string,Part>();
            Vector3 oldEye=zero,oldView=zero,oldHand=zero;
            void Frame(int i,float menu,string index)
            {
                float after=Max(post,0)/120f;
                bool active=post<0&&menu<0;
                view.Render(b,skip/120f,i<=0,menu,after,active,out Vector3 eye,out Vector3 aim,out float fov,out float roll);
                Vector3 ahead=(aim-eye).normalized;
                Quaternion cant=Quaternion.AngleAxis(roll,ahead);
                Vector3 side=cant*Cross(up,ahead).normalized;
                Vector3 high=Cross(ahead,side).normalized;
                float factor=1/(2*Tan(.5f*fov*Deg2Rad));
                eye-=b.Position;
                float delta=i<=0?0:Distance(eye,oldEye);
                float yaw=i<=0?0:Angle(ahead,oldView);
                maxDelta=Max(maxDelta,delta*120/skip); yawPeak=Max(yawPeak,yaw*120/skip);
                oldEye=eye;oldView=ahead;
                void Event(string s,bool condition){if(condition&&recorded.Add(s))index=s;}
                if(stress){
                    Event("bank",i>=66);
                    Event("dive",i>=480);
                    Event("opening",b.Deploy>.4f);Event("loaded",b.Canopy);
                    Event("reverse",i>=705);
                }else{
                    Event("takeoff",i==0);
                    Event("drop",i>=370);
                    Event("glide",i>=1320);
                    Event("bend",i>=1350&&Abs(b.Bank)>13);
                    Event("snatch",b.Deploy>=.13f);
                    Event("inflate",b.Deploy>=.39f);
                    Event("rotate",b.Deploy>=.63f);
                    Event("catch",b.Deploy>=.88f);
                    Event("loaded",b.Canopy);
                    Event("canopy",b.Canopy&&b.Elapsed>43);
                    Event("flare",b.Canopy&&b.Position.y<69);
                    Event("touch",b.Landed);
                    Event("squat",after>=.2);
                    Event("result",after>=2.5);Event("down",after>=3.25);Event("unlock",after>.75);
                }
                bool take=index!=null;
                if(!take&&i%stride!=0&&post<0&&!b.Opening)return;
                Bounds body=new(),cloth=new();
                float l=99,r=99;
                foreach(var (key,t) in M){
                    var part=new Part(t,b.Position,variant==2);
                    pieces[key]=part;
                    if(!part.visible)continue;
                    if(take&&!digital&&!stress&&!course){
                        int j=0;
                        foreach(var v in new[]{part.p,part.x,part.y,part.z}){
                            string code=index+key+(j++);
                            if(variant==0)standard.Add(code,v);
                            else if(variant==1||variant==3)twist=Max(twist,Distance(standard[code],v));
                        }
                    }
                    bool chute=key=="Canopy"||key=="Lines";
                    ref Bounds box=ref (chute?ref cloth:ref body);
                    float low=99;
                    foreach(var v in meshes[key]){
                        var pos=part.At(v);
                        var d=pos-eye;
                        float depth=Dot(d,ahead);
                        float inv=factor/depth;
                        box.Grow(.5f+Dot(d,side)*inv/aspect,.5f+Dot(d,high)*inv,depth,pos.y);
                        low=Min(low,pos.y);
                    }
                    if(key=="Shin_L")l=low+.96f;
                    if(key=="Shin_R")r=low+.96f;
                }
                var pack=pieces["Pack"];
                var lines=pieces["Lines"];
                float grip=0;
                if(lines.visible){
                    float dl=ProjectOnPlane(lines.p-pack.p,pack.y.normalized).magnitude;
                    if(post>=0){minClothGround=Min(minClothGround,cloth.y+.96f);groundPatch=cloth.y+.96f;}
                    minDepth=Min(minDepth,cloth.z);
                    worstLink=Max(worstLink,Dot(lines.p-pack.p,pack.y.normalized)+.11f*Abs(Dot(lines.x,pack.y.normalized)));
                    errLine=Max(errLine,dl);
                    minChute=Min(minChute,cloth.Margin);
                    if(cloth.z<.15f)throw new Exception("cloth through camera");
                }
                float sep=0,handSpeed=0,drift=0;
                for(int j=-1;j<=1;j+=2){
                    var arm=pieces[j<0?"ForeArm_L":"ForeArm_R"];
                    var wrist=arm.At(j*.341f,-.083f,-.281f);
                    if(lastFrame>=0){
                        var old=j>0?oldRight:oldLeft;
                        handSpeed=Max(handSpeed,Distance(old,wrist)*120/(i-lastFrame));
                        maxWristSpeed=Max(maxWristSpeed,handSpeed);
                    }
                    if(j>0)oldRight=wrist;else oldLeft=wrist;
                    if(j==1){
                        if(i>=skip&&b.Opening)move=Max(move,Distance(oldHand,wrist));
                        oldHand=wrist;
                    }
                    if(b.Canopy){
                        var a=lines.At(j*.193f,.407f,.032f);var c=lines.At(j*.152f,.185f,-.052f);
                        var q=c-a;
                        float dist=Distance(wrist,a+q*Clamp01(Dot(wrist-a,q)/q.sqrMagnitude));
                        grip=Max(grip,dist);
                    }
                    var foot=pieces[j<0?"Shin_L":"Shin_R"].At(j*.127f,.041f,-.537f);
                    sep+=j*Dot(foot,actor.TransformDirection(right));
                    if(j==1&&post>=0){
                        if(plant.sqrMagnitude<.0001f)plant=foot;
                        drift=Distance(foot,plant);
                        maxFootDrift=Max(maxFootDrift,drift);
                    }
                }
                lastFrame=i;
                if(post>=0){
                    minFoot=Min(minFoot,Min(l,r));
                    maxFoot=Max(maxFoot,Max(l,r));
                }
                if(menu<0){
                    if(post<0&&b.Canopy)maxGrip=Max(maxGrip,grip);
                    minMargin=Min(minMargin,body.Margin);
                    maxTurn=Max(maxTurn,Abs(b.Bank));
                    minFov=Min(minFov,fov);maxFov=Max(maxFov,fov);
                    maxY=Max(maxY,body.t);
                    if(b.Deploy==0){
                        w+=body.Width;h+=body.Height;
                        wmin=Min(wmin,body.Width);wmax=Max(wmax,body.Width);
                        samples++;
                    }
                }
                Vector3 bridge=new Vector3(-20,185,0)-b.Position-eye;
                float bridgeZ=Dot(bridge,ahead);
                float bridgeX=.5f+Dot(bridge,side)*factor/aspect/bridgeZ;
                float bridgeY=.5f+Dot(bridge,high)*factor/bridgeZ;
                Vector3 way=b.Position.z>704?new(212,450,704):b.Position.z>388?new(97,329,388):b.Position.z>0?new(-20,185,0):new(-270,65,-165);
                Vector3 projected=way-b.Position-eye;
                float gateDepth=Dot(projected,ahead);
                float gateX=.5f+Dot(projected,side)*factor/aspect/gateDepth;
                float gateY=.5f+Dot(projected,high)*factor/gateDepth;
                float sky=.5f+ahead.y*factor/high.y;
                float down=-Asin(Clamp(ahead.y,-1,1))*Rad2Deg;
                if(menu>=0)menuX=body.X;
                if(course&&menu<0){
                    if(b.Elapsed<5){launchMin=Min(launchMin,gateY);launchMax=Max(launchMax,gateY);}
                    if(b.Elapsed>15&&b.Elapsed<24){
                        skyMin=Min(skyMin,sky);
                        if(gateDepth>45)under=Min(under,gateY-body.t);
                    }
                }
                if(body.z<=.1f||!float.IsFinite(body.Height))throw new Exception("actor through camera");
                if(take){
                    if(variant==0){
                        var instance=new Dictionary<string,object>();
                        foreach(var (key,v) in pieces)instance.Add(key,v.Dump());
                        var scene=new{label,index,fov,aspect,eye=xyz(eye),side=xyz(side),high=xyz(high),ahead=xyz(ahead),b.Landed,instance};
                        File.WriteAllText(Path.Combine(output,label+"-"+index+".json"),JsonSerializer.Serialize(scene));
                        if(!digital&&!course)Console.WriteLine($"  {index,-9} t={b.Elapsed,6:F2} d={b.Deploy:F2} bank={b.Bank,5:F1}° center={body.X:F3}/{body.Y:F3} w/h={body.Width:F3}/{body.Height:F3} min={body.b:F3} top={(cloth.t<0?body.t:cloth.t):F3} foot={Min(l,r):F3} grip={grip:F3} sep={sep:F3}");
                    }
                }
                csv.WriteLine($"{b.Elapsed:F4},{after:F4},{b.Bank:F3},{b.Turn:F3},{b.Pitch:F3},{b.Deploy:F4},{b.Brake:F4},{b.Speed:F2},{fov:F3},{yaw:F4},{roll:F3},{delta:F5},{body.X:F5},{body.Y:F5},{body.Width:F5},{body.Height:F5},{body.b:F5},{cloth.t:F5},{cloth.Width:F5},{l:F4},{r:F4},{grip:F4},{sep:F4},{bridgeX:F4},{bridgeY:F4},{handSpeed:F4},{worstLink:F4},{groundPatch:F4},{drift:F4},{sky:F4},{gateX:F4},{gateY:F4},{gateY-body.t:F4},{gateDepth:F2},{down:F2}");
                steps++;
            }
            Frame(-skip,.3f,"menu");
            view.Reset();Frame(0,-1,null);
            int length=stress?120*13:120*85;
            for(int i=1;i<=length;i++){
                if(!b.Finished){
                    float turn,pitch,gas,brake;
                    bool unlocked=abuse||b.Position.z<0;
                    if(stress){
                        turn=i<85?.41f:i<370?1:i<655?-1:i<970?1:-1;
                        pitch=i<100?0:i<510?-1:i<940?1:-1;
                        brake=i>1340?1:0;gas=0;
                        if(abuse){
                            turn=(i/230)%2==0?1:-1;
                            brake=(i/120)%2;
                            pitch=(i/190)%2==0?-1:1;
                            gas=i>105?1:0;
                            if(digital){turn=-turn;pitch=-pitch;}
                        }
                    }else pilot.Read(b,unlocked,digital,out turn,out pitch,out gas,out brake);
                    if(course){
                        float z=b.Position.z;
                        b.SetWind(up*(1.5f*SmoothStep(0,1,InverseLerp(1160,1090,z))*SmoothStep(0,1,InverseLerp(730,810,z))));
                    }
                    b.Step(1f/120,turn,pitch,gas,brake,unlocked,digital);
                    if(!stress&&b.Position.y<=65.96f){
                        b.Touch(new(b.Position.x,65.96f,b.Position.z),up,true);post=0;
                    }
                }else post++;
                if(i%skip==0)Frame(i,-1,null);
                if(post>420)break;
            }
            Console.WriteLine($"{label} {steps} samples {120/skip}Hz  t={b.Elapsed:F3}s landed={b.Landed} bMax={maxTurn:F2}°  actor mean={w/samples:F3}x{h/samples:F3} width={wmin:F3}–{wmax:F3} yMax={maxY:F3} edge={minMargin:F4} chuteEdge={minChute:F4} fov={minFov:F1}–{maxFov:F1}°");
            Console.WriteLine($"  Anchor err={errLine:F5}m grip err={maxGrip:F4}m soles={minFoot:F4}..{maxFoot:F4}m cameraRel={maxDelta:F2}m/s pan={yawPeak:F1}°/s axis err={twist:F6} maxSampledWristDelta={move:F3}m");
            Console.WriteLine($"  WorstLink={worstLink:F4}m wristSpeed={maxWristSpeed:F3}m/s groundDrift={maxFootDrift:F4}m clothClear={minClothGround:F3}m depth={minDepth:F3}m");
            if(course)Console.WriteLine($"  Launch y={launchMin:F3}..{launchMax:F3} horizon air={skyMin:F3} gate gap={under:F3}");
            if(strict){
                if(Abs(menuX-.72f)>.04f||minMargin<.034f||minChute<.034f)throw new Exception("framing");
                if(maxGrip>.001f||worstLink>.054f)throw new Exception("harness");
                if(b.Landed&&(minFoot<-.001f||maxFoot>.001f||maxFootDrift>.002f||minClothGround<-.001f||minClothGround>.012f))
                    throw new Exception("plant");
                if(course&&(skyMin<.125f||under<.04f||launchMin<.45f||launchMax>.73f))throw new Exception("gate/horizon");
            }
            if(!stress&&!b.Landed)throw new Exception("expected canopy touchdown");
            if(twist>.002f||errLine>.001f)throw new Exception("axis or attachment");
        }
        static void StateTransitions()
        {
            var stage=new Studio();
            var actor=new Transform("Root");
            var view=new WingView(stage,actor);
            var b=new WingMotion();
            Vector3 eye=zero,aim=zero;float fov=0,roll=0;
            void Frame(bool play=true,float dt=1f/60)
            {
                view.Render(b,dt,false,-1,0,play,out eye,out aim,out fov,out roll);
            }
            Vector3[] Capture(){
                var p=new List<Vector3>{eye,aim,new Vector3(fov,roll,0)};
                foreach(var m in stage.nodes.Values){
                    var pose=new Part(m,b.Position,false);if(!pose.visible)continue;
                    p.Add(pose.p);p.Add(pose.x);p.Add(pose.y);p.Add(pose.z);
                }
                return p.ToArray();
            }
            float Compare(Vector3[] previous){
                var current=Capture();float worst=0;
                if(current.Length!=previous.Length)throw new Exception("stale canopy");
                for(int k=0;k<current.Length;k++)worst=Max(worst,Distance(current[k],previous[k]));
                return worst;
            }
            void Launch(){ b.Launch(new(542,690,1170),new(-330,-240,-466));view.Reset();Frame(); }
            Launch();var initial=Capture();float pause=0,reset=0;
            foreach(int cutoff in new[]{48,193,420}){
                b.Reset(new(14,131,5),new(-22,-13,-34));view.Reset();
                for(int tick=0;tick<cutoff;tick++){
                    b.Step(1f/120,.8f,.3f,tick>70?1:0,.62f,true);
                    if(tick%2==1)Frame();
                }
                // If the cut is between render frames, sample its final physics
                // tick before freezing. This keeps both sides at the same time.
                if((cutoff&1)!=0)Frame(true,1f/120);
                var frozen=Capture();b.Clear();
                for(int k=0;k<40;k++)Frame(false);
                pause=Max(pause,Compare(frozen));Launch();
                reset=Max(reset,Compare(initial));
            }
            b.Reset(new(0,210,100),new(.1f,-18,-37));view.Reset();Frame();
            var before=(aim-eye).normalized;
            b.Reset(new(0,210,100),new(-.1f,-18,-37));Frame();
            float seam=Angle(before,(aim-eye).normalized);
            Console.WriteLine($"Pause x3={pause:F6}, reset x3={reset:F6}, ±180 seam={seam:F3}°");
            if(Max(pause,reset)>.0005f||seam>1f)throw new Exception("pause/reset/heading");
        }
        public static void Main(string[] args)
        {
            Studio.dir=args[0];output=args[1];strict=args.Length>2&&args[2]=="Release";
            foreach(var file in Directory.GetFiles(Studio.dir,"*.pts")){
                using var rd=new BinaryReader(File.OpenRead(file));
                var arr=new Vector3[rd.BaseStream.Length/12];
                for(int j=0;j<arr.Length;j++)arr[j]=new(rd.ReadSingle(),rd.ReadSingle(),rd.ReadSingle());
                meshes.Add(Path.GetFileNameWithoutExtension(file),arr);
            }
            Analyze("axis",16f/9,0,false,false,2,2);
            Analyze("basis",16f/9,1,false,false,2,24);
            Analyze("mirror",16f/9,2,false,false,2,24);
            Analyze("keys",16f/10,0,true,false,4,8);
            Analyze("stress",21f/9,0,false,true,1,1);
            Analyze("load",16f/9,0,false,true,1,1);
            Analyze("load2",4f/3,0,true,true,2,2);
            Analyze("course",16f/9,0,false,false,2,2);
            Analyze("courseKeys",16f/10,0,true,false,4,4);
            if(strict){
                Analyze("doubleFlip",16f/9,3,false,false,2,24);
                StateTransitions();
                Console.WriteLine("PASS mesh, grip, plant, launch, horizon, pause and reset windows");
            }
        }
    }
}
