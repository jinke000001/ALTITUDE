// Diagnostic geometry only. No scene, file access or mod runtime.
using System;
using ValRally.Core;
using UnityEngine;
namespace UnityEngine {
    public struct Quaternion(float x,float y,float z,float w) {
        public float x=x,y=y,z=z,w=w;
        public static Quaternion identity=>new(0,0,0,1);
    }
    public struct Vector3(float x,float y,float z) {
        public float x=x,y=y,z=z;
        public static Vector3 zero=>default;
        public static Vector3 Lerp(Vector3 a,Vector3 b,float t)=>new(a.x+(b.x-a.x)*t,a.y+(b.y-a.y)*t,a.z+(b.z-a.z)*t);
        public static float Distance(Vector3 a,Vector3 b) =>
            MathF.Sqrt((a.x-b.x)*(a.x-b.x)+(a.y-b.y)*(a.y-b.y)+(a.z-b.z)*(a.z-b.z));
    }
    public static class Mathf {
        public static float Abs(float x)=>MathF.Abs(x);
        public static float Sqrt(float x)=>MathF.Sqrt(x);
        public static int FloorToInt(float x)=>(int)MathF.Floor(x);
    }
}
static class GhostProbe {
    static StageTimer Race() {
        var r=new StageTimer();
        var course=new StageRoute{Start=default,Finish=new(0,20,40)};
        course.Checkpoints.Add(new Vector3(0,20,20));
        r.SetRoute(course);
        r.Update(default,0,0);
        r.Update(new(0,0,2),6,1);
        return r;
    }
    static void Main() {
        var ground=Race();
        Console.WriteLine("Under a 20 m high bridge: "+ground.Update(new(0,0,20),50,2)+" "+ground.Update(new(0,0,40),50,3));
        var gap=Race();
        Console.WriteLine("Cross checkpoint plane from -10 to +10 m: "+gap.Update(new(0,20,10),75,2)+" "+gap.Update(new(0,20,30),75,3));
        Console.WriteLine("Enter from the wrong side: "+gap.Update(new(0,20,20),75,4));
        var tape=new GhostRecorder();
        tape.Begin(.1f);
        tape.Record(0,default,Quaternion.identity);
        tape.Record(.35f,new(0,0,10.5f),Quaternion.identity);
        Console.WriteLine("Uniform 30 m/s, render gap 350 ms");
        foreach(float t in new[]{.1f,.2f,.3f}){
            tape.Run.Sample(t,out var pos,out _);
            Console.WriteLine($"at {t:F1} s ghost={pos.z:F1} m expected={30*t:F1} m");
        }
        Console.WriteLine("Sampling each 12th simulation tick");
        var fixedTape=new GhostRun();
        for(int tick=0;tick<=42;tick+=12) {
            fixedTape.Positions.Add(new Vector3(0,0,tick*30f/120f));
            fixedTape.Rotations.Add(Quaternion.identity);
        }
        foreach(float t in new[]{.1f,.2f,.3f}) {
            fixedTape.Sample(t,out var pos,out _);
            if(MathF.Abs(pos.z-30*t)>.0001f)throw new Exception("fixed tick mismatch");
            Console.WriteLine($"at {t:F1} s ghost={pos.z:F1} m expected={30*t:F1} m");
        }
    }
}
