using System;
using System.IO;
using UnityEngine;
using Altitude;
using static System.MathF;
static class Entry
{
    static readonly Vector3 start=new(542,690,1170),gate=new(212,450,704),axis=new(-.44f,0,-.898f);
    const float dt=1f/120;
    public static void Run(string dir)
    {
        using var log=new StreamWriter(Path.Combine(dir,"entry.csv"));
        log.WriteLine("mode,onset,length,pitch,t,xOffset,yOffset,speed,inside");
        foreach(string mode in new[]{"single","two","drift","lift","lift2","lift3"})
        foreach(float command in mode=="single"?new[]{1f,.36f}:new[]{1f})
        for(int i=0;i<=(mode is "single" or "two"?34:12);i++)
        for(int j=0;j<=(command==1?18:40);j++){
            float onset=1+i*.5f,length=j*.1f;
            var b=new WingMotion();b.Launch(start,gate-start);
            bool crossed=false;
            for(int step=0;step<120*50;step++){
                var p=b.Position;
                float t=step*dt;
                float lift=mode switch{"lift"=>1.5f,"lift2"=>2.5f,"lift3"=>3.5f,_=>0};
                float fade=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1160,1090,p.z))*Mathf.SmoothStep(0,1,Mathf.InverseLerp(730,810,p.z));
                b.SetWind(Vector3.up*(lift*fade));
                bool second=mode=="two"&&t>=3&&t<3.85f;
                bool tapping=mode=="drift"&&t>=onset&&t<onset+9&&((step%120)*dt)<length*.25f;
                bool active=mode=="drift"?tapping:t>=onset&&t<onset+length;
                b.Step(dt,0,active||second?command:0,0,0,false);
                var q=b.Position;
                float a=Vector3.Dot(p-gate,axis),c=Vector3.Dot(q-gate,axis);
                if(!(a<0&&c>=0))continue;
                var offset=p+(q-p)*(-a/(c-a))-gate;
                float x=Vector3.Dot(offset,Vector3.Cross(Vector3.up,axis.normalized));
                bool inside=Abs(x)<39&&offset.y>=-50&&offset.y<=48;
                log.WriteLine($"{mode},{onset:F2},{length:F2},{command:F2},{t:F3},{x:F2},{offset.y:F2},{b.Speed:F2},{inside}");
                crossed=true;break;
            }
            if(!crossed)log.WriteLine($"{mode},{onset:F2},{length:F2},{command:F2},-1,999,999,0,False");
        }
    }
}
