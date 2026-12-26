using System;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;
namespace Altitude
{
    static partial class Bench
    {
        static readonly MountainPath echo=new MountainPath();
        static readonly EastPath pass=new EastPath(echo);
        static void Tape(string folder,string zone,float s)
        {
            var car=new RallyCar();car.Reset(s);
            int n=0;float error=0,x=0,v=0;
            foreach(var line in File.ReadLines(Path.Combine(folder,zone,"axes.csv"))){
                if(line.StartsWith("run,"))continue;
                var c=line.Split(',');
                float F(int j)=>float.Parse(c[j]);
                if(F(14)>0)car.ClearInput();
                float at=car.S;
                car.Bank=pass.Bank(at);car.Step(dt,F(3),F(4),F(5),F(12)>0,pass.Curvature(at),pass.Grade(at),4.8f);
                error=Max(error,Abs(car.S-F(8)));x=Max(x,Abs(car.Offset-F(9)));v=Max(v,Abs(car.Speed-F(10)));n++;
            }
            Require(n>0&&error<.002f&&x<.002f&&v<.002f,"rally tape divergence");
            Console.WriteLine($"0.1.35 {zone} {n} loaded s={car.S:F2}m max errors {error:F6}/{x:F6}/{v:F6}.");
        }
        static void Rally(bool lon,string mode,bool key)
        {
            var car=new RallyCar();car.Reset();
            var path=lon?(IRoadLine)pass:echo;
            var driver=new EastDriver(pass);
            float length=lon?EastRoute.Length:EchoRoute.Length;
            int tick=0,hits=0;float t=0,g=0,b=0,p=0,v=0;
            int ticks=(lon?1040:210)*120;
            int span=key?12:1;
            for(;tick<ticks&&car.S<length;tick++){
                if(tick%span==0){
                    if(lon){
                        if(key)EastDriver.React(driver.Observe(car),out t,out g,out b,true);
                        else driver.Read(car,out t,out g,out b);
                    }else{
                        EchoPilot.Read(car,out t,out g,out b);
                        if(key){t=Abs(t)>.22f?Sign(t):0;g=g>.23f?1:0;b=b>.24f?1:0;}
                    }
                    Filter(mode,ref t,ref p,ref g,ref b);
                }
                float a=car.S;
                car.Bank=path.Bank(a);car.Step(dt,t,g,b,key,path.Curvature(a),path.Grade(a),4.8f);
                v=Max(v,car.Speed);if(car.Impact>.04f)hits++;
            }
            Result("rally",lon,mode,key,false,car.S>=length?"finish":"limit",car.S,tick,hits,0,0,hits,v);
        }
    }
}
