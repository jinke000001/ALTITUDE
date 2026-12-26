// Isolated .NET instrumentation for the locked 0.1.9 and 0.1.11 builds.
// Refer to arch_review.py for the pinned game sources used to compile this fixture.
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using UnityEngine;
using static System.MathF;

namespace Altitude {
 public struct Axes { public float Turn,Gas,Brake,Pitch; public bool Keys,Clear; }
 public class RallyCar { public float S,Offset,Speed,AppliedSteer,Impact; }
 public class RunEvidence {
    public static string File,Group;
    public bool Auto=>true;
    public string Command=>"rally";
    public static string Arg(string s,string x=null)=>s=="-altReplay"?File:Group;
    public void Event(string key,string message){ if(key=="replay-perf")Console.WriteLine("dotnet_inner "+message); }
 }
 public class FixedArch {
    static Vector3 Rotate(Vector3 f,Vector3 local,float roll){
        var r=Vector3.Cross(Vector3.up,f).normalized;
        var u=Vector3.Cross(f,r).normalized;
        var q=Quaternion.AngleAxis(roll,new Vector3(0,0,1))*local;
        return r*q.x+u*q.y+f*q.z;
    }
    static void Tape(string file,string group,int expected){
        RunEvidence.Group=group;
        RunEvidence.File=file;
        for(int replay=0;replay<3;replay++){
            long allocated=GC.GetAllocatedBytesForCurrentThread();
            var timer=Stopwatch.StartNew();
            var tape=InputTape.Read(new RunEvidence());
            timer.Stop();
            long count=GC.GetAllocatedBytesForCurrentThread()-allocated;
            if(tape.Count!=expected)throw new Exception("unexpected replay sample count");
            Console.WriteLine($"dotnet_only run={replay+1} input={tape.Count} elapsed_ms={timer.Elapsed.TotalMilliseconds:F3} managed_allocated_bytes={count}");
        }
    }
    static void Main(string[] argv){
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        var survey=Source.Line();
        float speed=survey.Length/60;
        Console.WriteLine($"course_m={survey.Length:F3} speed={speed:F3}");
        if(Abs(survey.Length-2897.4f)>.09f)throw new Exception("route changed");
        int crosses=0;
        float initial=0,end=0,bottom=999,roof=999,wingRoof=999,side=999;
        bool inside=false;
        float lastArchCenter=0,maxBank=0;
        Vector3 prior=survey.At(0);
        for(int tick=1;tick<=7200;tick++){
            float t=tick*(1f/120),d=speed*t;
            var p=survey.At(d);
            var f=survey.Direction(d,7.5f);
            float bank=Atan(survey.Curvature(d,36)*speed*speed/9.81f)*Mathf.Rad2Deg*.71f;
            var eye=p+Rotate(survey.Direction(d-5,17),new Vector3(0,3.17f,-16.66f),0);
            var aim=p+Rotate(f,new Vector3(0,2.28f-.03f*Abs(bank),8.6f),0);
            var look=(aim-eye).normalized;
            var up=Rotate(look,Vector3.up,-bank*.10f);
            var rt=Rotate(look,Vector3.right,-bank*.10f);
            var center=new Vector3(0,Source.Soffit(0)-1.33f,0)-eye;
            float h=Vector3.Dot(center,look)*Tan(19.2f*Mathf.Deg2Rad);
            if(Abs(Vector3.Dot(center,up))<=h && Abs(Vector3.Dot(center,rt))<=h*16/9)lastArchCenter=t;

            bool overlaps=false;
            // Broad-phase conservative airframe box in local space.
            // Includes fuselage, 10.8 m wings, tail and all three wheels at neutral trim.
            if(Abs(p.z)<20) {
                float high=-999,low=999,far=-999,near=999,span=0;
                foreach(float x in new[]{-5.5f,5.5f})
                foreach(float y in new[]{-1.7f,1.8f})
                foreach(float z in new[]{-5.2f,2.7f}){
                    var a=p+Rotate(f,new Vector3(x,y,z),-bank);
                    span=Max(span,Abs(a.x));high=Max(high,a.y);low=Min(low,a.y);
                    near=Min(near,a.z);far=Max(far,a.z);
                }
                // piers begin beyond x=116 m. Use |z|<=8.5 m throughout.
                overlaps=far>=-8.5f && near<=8.5f;
                if(overlaps){
                    if(!inside) initial=t;
                    end=t;
                    // The arch is piecewise straight in 8.5 m sections.
                    // 2 m accounts for its lower trim, struts, and chord sag.
                    roof=Min(roof,Source.Soffit(span)-2-high);
                    bottom=Min(bottom,low);
                    side=Min(side,116-span);
                    maxBank=Max(maxBank,Abs(bank));
                    foreach(float s in new[]{-1f,1f}){
                        var tip=p+Rotate(f,new Vector3(s*5.4f,.85f,.0786f),-bank);
                        wingRoof=Min(wingRoof,Source.Soffit(tip.x)-2-tip.y);
                    }
                }
            }
            if((p.z<0)!=(prior.z<0)){
                float alpha=-prior.z/(p.z-prior.z);
                var crossing=prior+(p-prior)*alpha;
                float sub=(tick-1+alpha)/120;
                Console.WriteLine($"cross={++crosses} tick={tick} logged_s={t:F3} continuous_s={sub:F4} x={crossing.x:F3} y={crossing.y:F3} bank_deg={bank:F2} last_center_in_camera_s={lastArchCenter:F3} hidden_before_plane_s={sub-lastArchCenter:F3}");
            }
            if(!overlaps&&inside){
                Console.WriteLine($"swept_window_s={initial:F3}..{end:F3} box_to_arch_m={roof:F3} box_to_water_m={bottom:F3} box_to_pier_x_m={side:F3} wingtip_to_arch_m={wingRoof:F3} peak_bank_deg={maxBank:F2}");
                if(roof<0||bottom<0||side<0)throw new Exception("check interference");
                side=roof=bottom=wingRoof=999;maxBank=0;
            }
            prior=p;inside=overlaps;
        }
        if(crosses!=2)throw new Exception("unexpected gate count");
        if(argv.Length>0)Tape(argv[0],argv[1],int.Parse(argv[2]));
    }
 }
}
namespace UnityEngine { public static class Debug { public static void Log(string s){} } }
