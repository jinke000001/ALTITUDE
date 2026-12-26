// Measure the original SkiView and two-link leg solver under rigid transforms.
// Unity import matrices, rendering and frame performance must be checked separately.
using System;
using System.IO;
using System.Text.Json;
using System.Collections.Generic;
using System.Globalization;
using static System.MathF;
using UnityEngine;

namespace Altitude {
    public class Studio {
        public Transform Root=new(); public Camera Cam=new();
        public Material Material(string name,string tag)=>new();
    }
    public class Highlands { public readonly Highlands land; public readonly SnowBowl Snow=new(); public Highlands(){land=this;} }
    public sealed partial class SnowBowl { public void MoveLift(float dt){} }
    public struct Axes { public float Turn,Pitch,Gas,Brake; public bool Keys,Clear; }
    public class RunEvidence {
        public static string Branch;
        public static string Arg(string name,string f)=>name=="-altBranch"?Branch??f:f;
        public void Event(string a,string b){}
    }
    public class FieldAudio {
        public FieldAudio(Transform parent,string name,bool loop=true){}
        public void Level(float volume,float pitch,float dt,float response=12){}
        public void Play(float volume,float pitch){}
    }
    public class SportRig {
        public static readonly Dictionary<string,Transform> bones=new();
        public SportRig(Studio s,Transform actor,string file,string a,string b,float v){
            using var doc=JsonDocument.Parse(File.ReadAllText("Models/Gliders/Alpine.json"));
            foreach(var p in doc.RootElement.GetProperty("parts").EnumerateArray()){
                var name=p.GetProperty("name").GetString();
                var link=p.GetProperty("parent").GetString();
                var pos=p.GetProperty("origin_m");
                var j=new Transform(link==null?actor:bones[link]);
                j.position=new Vector3(pos[0].GetSingle(),pos[2].GetSingle(),pos[1].GetSingle());
                bones[name]=j;
            }
        }
        public Transform Part(string name)=>bones[name];
    }
    public abstract class Discipline {
        public Transform actor=new();
        protected readonly RunEvidence proof;
        public float Distance,Offset,Speed,Applied,Metric,Hit;
        public bool Finished;
        public int Sector;
        public string Notice;
        public Vector3 eye,target;
        public float fov,roll;
        protected Discipline(Studio s,Highlands h,RunEvidence log,bool survey){proof=log;}
        public virtual string MetricTitle=>null;
        public virtual string MetricText=>null;
        public virtual string FinalSection=>null;
        public virtual string Hint=>null;
        public virtual string MetricUnit=>null;
        public virtual string SplitName(int n)=>null;
        public abstract void Reset(bool rescue);
        public abstract void Clear();
        public abstract Axes Assist();
        public abstract void Step(float dt,Axes a,int tick);
        public abstract void Place(float dt,bool snap,float menu,float after,bool active);
        protected void SetCamera(Vector3 eye,Vector3 target,float fov,float roll) {
            this.eye=eye;this.target=target;this.fov=fov;this.roll=roll;
        }
    }
    static class Pose {
        static int failed,n;
        static bool checkWake;
        static readonly Highlands valley=new();
        static string dst;
        static void Check(bool pass,string what){
            n++;if(!pass)failed++;
            Console.WriteLine($"{(pass?"PASS":"FAIL")} {what}");
        }
        static void Walk(string style) {
            var snow=valley.Snow;
            RunEvidence.Branch=style;
            var studio=new Studio();var sim=new Skiing(studio,valley,new RunEvidence(),false);
            sim.Reset(false);
            int tick=0;
            float legErr=0,maxRoll=0,headMin=1,headMax=0,tipMax=0,poleMin=10,poleMax=-10,minEye=10,ankleLo=10,ankleHi=-10;
            float last=0,maxRate=0;
            var bones=SportRig.bones;
            using var log=new StreamWriter(Path.Combine(dst,style+".csv"));
            log.WriteLine("tick,s,x,head_y,feet_y,edge_clear_m,pole_clear_m,eye_clear_m,yaw,roll");
            for(;tick<24000&&!sim.Finished;tick++){
                var controls=sim.Assist();
                if(style=="edge"){
                    controls=new Axes{Turn=Sign(Sin(tick*.015f)),Gas=1,Pitch=-.8f};
                    if(tick%1197>1040)controls.Brake=1;
                }else if(style=="hold"){
                    controls=new Axes{Turn=tick<2000?0:1,Gas=1,Keys=true};
                }else if(style=="brake"){
                    controls=new Axes{Gas=1,Turn=.57f*Sin(tick*.022f),Brake=tick%1200<101?1:0};
                }
                sim.Step(1f/120,controls,tick);
                if(tick%2!=0)continue;
                sim.Place(1f/60,tick==0,-1,0,true);
                var aimed=sim.target-sim.eye;
                var lens=Quaternion.LookRotation(aimed,Vector3.up)*Quaternion.AngleAxis(sim.roll,Vector3.forward);
                studio.Cam.transform.rotation=lens;var heading=Atan2(aimed.x,aimed.z)*Mathf.Rad2Deg;
                if(tick>0)maxRate=Max(maxRate,Abs((heading-last+900)%360-180)*60);
                last=heading;
                float Y(Vector3 p){
                    var q=Quaternion.Inverse(lens)*(p-sim.eye);
                    return .5f-q.y/(2*q.z*Tan(sim.fov*.5f*Mathf.Deg2Rad));
                }
                var skull=bones["Helmet"].TransformPoint(new Vector3(0,.121f,.066f));
                float head=Y(skull),feet=0,edge=1,pole=3;
                for(int k=-1;k<=1;k+=2){
                    string label=k<0?"_L":"_R";
                    var boot=bones["Ski"+label];
                    var stick=bones["Pole"+label];
                    var knee=bones["Shin"+label];
                    var tip=boot.TransformPoint(new Vector3(0,-.165f,-.756f));
                    feet=Max(feet,Y(tip));
                    float Clearance(float side)=>sim.actor.InverseTransformPoint(boot.TransformPoint(new Vector3(side,-.166f,0))).y;
                    edge=Min(edge,Min(Clearance(-.059f),Clearance(.059f)));
                    var poleEnd=stick.TransformPoint(new Vector3(k*.20872f,-.815581f,-.819293f));
                    pole=Min(pole,sim.actor.InverseTransformPoint(poleEnd).y);
                    legErr=Max(legErr,Abs((boot.position-knee.position).magnitude-.42565f));
                }
                float s=sim.Distance;
                var off=sim.eye-snow.At(s);
                float ds=Vector3.Dot(off,snow.Down(s)),x=Vector3.Dot(off,snow.Right(s));
                float clear=sim.eye.y-snow.At(s+ds,x).y;
                if(!float.IsFinite(head+feet+edge+clear+pole))throw new InvalidDataException("nonfinite");
                log.WriteLine($"{tick},{s:F3},{sim.Offset:F3},{head:F4},{feet:F4},{edge:F5},{pole:F4},{clear:F4},{heading:F4},{sim.roll:F3}");
                headMin=Min(headMin,head);headMax=Max(headMax,head);tipMax=Max(tipMax,feet);
                poleMin=Min(poleMin,pole);poleMax=Max(poleMax,pole);
                ankleLo=Min(ankleLo,edge);ankleHi=Max(ankleHi,edge);
                minEye=Min(minEye,clear);maxRoll=Max(maxRoll,Abs(sim.roll));
            }
            if(checkWake)CheckWake(style,sim);
            Check(sim.Finished,$"{style} reached finish at {tick/120f:F2}s");
            Check(legErr<.0015f&&ankleLo>-.016f&&ankleHi<.016f,$"{style} rigid calf max error {legErr:F5}m, ankle clearance in athlete frame {ankleLo:F5}..{ankleHi:F5}m");
            Check(poleMin>-.04f,$"{style} pole tip {poleMin:F3}..{poleMax:F3}m");
            Check(headMin>.23f&&headMax<.67f&&tipMax<.99f,$"{style} head screen y {headMin:F3}..{headMax:F3}, low ski {tipMax:F3}");
            Check(minEye>.9f&&maxRate<98&&maxRoll<3,$"{style} camera clearance {minEye:F3}m, peak yaw rate {maxRate:F2}deg/s, roll {maxRoll:F2} deg");
        }
        static void CheckWake(string style,Skiing sim) {
            int before=Mesh.live,max=0,mid=0,atRest=0;
            int paused=Mesh.uploads;
            for(int k=0;k<12;k++)sim.Place(1f/60,false,-1,0,false);
            Check(before>0&&paused==Mesh.uploads,$"{style} frozen while inactive at line");
            int hz=style switch {"pilot"=>60,"edge"=>30,"wide"=>120,"hold"=>24,_=>45};
            for(int k=1;k<=hz*2;k++){
                sim.Place(1f/hz,false,-1,k/(float)hz,false);
                max=Math.Max(max, Mesh.live);
                if(k==hz/5)mid=Mesh.live;
                if(k==hz)atRest=Mesh.uploads;
            }
            Check(max>0&&mid>0&&Mesh.live==0&&atRest==Mesh.uploads,
                $"{style} result at {hz} Hz, nonzero quads start {before}, peak {max}, ~0.2s {mid}, 2s {Mesh.live}, uploads in final second {Mesh.uploads-atRest}");
        }
        public static int Main(string[] args) {
            CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;dst=args[0];checkWake=args.Length>1&&args[1]=="--wake";
            Console.WriteLine("Numerical pose probe. C# controller and SkiView against identity bind rotations from authored Alpine local axes. Import, clipping, cloth and shading still need actual Unity output.");
            foreach(string style in new[]{"pilot","wide","edge","hold","brake"})Walk(style);
            Console.WriteLine($"{n-failed}/{n} passed");
            return failed==0?0:1;
        }
    }
}
