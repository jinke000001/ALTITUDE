using System;
using System.IO;
using UnityEngine;
using Altitude;
using static System.MathF;
static class Probe
{
    static readonly Vector3 start=new(542,690,1170),one=new(212,450,704),span=new(-20,185,0),pad=new(-270,65,-165);
    static readonly Vector3 axis1=new(-.44f,0,-.898f),axis2=new(-.267f,0,-.964f);
    const float dt=1f/120;
    static Surface surface;
    static string dir;
    static int Main(string[] args)
    {
        dir=args[0];surface=new Surface(args[1]);
        foreach(var two in new[]{new Vector3(-4,320,381),new Vector3(41,320,381),new Vector3(97,329,388)})
        foreach(bool keys in new[]{false,true})
            Flight(two,keys);
        if(args[2]=="full"){Field.Run(surface,dir);Entry.Run(dir);Simple.Run(surface,dir);Response.Run(dir);}
        return Checks.Run(dir,args[3]);
    }
    static bool Across(Vector3 a,Vector3 b,Vector3 g,Vector3 axis,out Vector3 delta)
    {
        float da=Vector3.Dot(a-g,axis),db=Vector3.Dot(b-g,axis);
        if(da<0&&db>=0){delta=a+(b-a)*(-da/(db-da))-g;return true;}
        delta=default;return false;
    }
    static float Horizontal(Vector3 v)=>Sqrt(v.x*v.x+v.z*v.z);
    static float Lateral(Vector3 v,Vector3 axis)=>Vector3.Dot(v,Vector3.Cross(Vector3.up,axis.normalized));
    static void Flight(Vector3 two,bool keys)
    {
        string id=$"{two.x:F0}-{(keys?"keys":"axis")}";
        using var csv=new StreamWriter(Path.Combine(dir,id+".csv"));
        csv.WriteLine("t,x,y,z,v,vx,vy,vz,bank,turn,pitch,gas,brake,armed,deploy,clearance,range");
        var b=new WingMotion();
        b.Launch(start,one-start);
        var pilot=new WingPilot();
        pilot.Course(one,two,span,pad);
        int step=0,stage=0;
        float minH=1000,maxSpeed=0,range=0;
        while(step<120*128&&!b.Finished){
            bool unlocked=stage>=3;
            pilot.Read(b,unlocked,keys,out var t,out var p,out var gas,out var brake);
            Vector3 a=b.Position;
            b.Step(dt,t,p,gas,brake,unlocked,keys);
            var q=b.Position;
            float y=surface.Ground(q,pad), height=q.y-y;
            range=Horizontal(q-pad);
            maxSpeed=Max(maxSpeed,b.Speed);
            if(stage<3)minH=Min(minH,height);
            if(stage==0&&Across(a,q,one,axis1,out var e1)&&Abs(Lateral(e1,axis1))<39&&e1.y>=-50&&e1.y<=48){stage++;Console.Write($"{id} gate 1 {Lateral(e1,axis1):F1}/{e1.y:F1}  ");}
            if(stage==1&&Across(a,q,two,axis2,out var e2)&&Abs(Lateral(e2,axis2))<39&&e2.y>=-50&&e2.y<=48){stage++;Console.Write($"gate 2 {Lateral(e2,axis2):F1}/{e2.y:F1}  ");}
            if(stage==2&&Across(a,q,span,new(0,0,-1),out var d)&&Abs(d.x+span.x)<118&&d.y+span.y>74){stage++;Console.Write($"bridge {d.x+span.x:F1}/{d.y+span.y:F1}  ");}
            if(step%12==0||height<=0)csv.WriteLine($"{step*dt:F3},{q.x:F2},{q.y:F2},{q.z:F2},{b.Speed:F2},{b.Velocity.x:F2},{b.Velocity.y:F2},{b.Velocity.z:F2},{b.Bank:F2},{t:F3},{p:F3},{gas:F3},{brake:F3},{b.Armed},{b.Deploy:F3},{height:F2},{range:F2}");
            if(height<=0)b.Touch(new(q.x,y,q.z),Vector3.up,range<42);
            step++;
        }
        Console.WriteLine($"t={step*dt:F2} x={b.Position.x:F2} z={b.Position.z:F2} range={range:F2} sink={b.TouchSink:F1} maxV={maxSpeed:F1} clearance={minH:F1} landed={b.Landed}");
    }
}
