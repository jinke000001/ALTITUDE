using System;
using System.IO;
using UnityEngine;
using Altitude;
using static System.MathF;
static class Response
{
    const float dt=1f/120;
    static float Elevation(Vector3 v)=>Atan2(v.y,Sqrt(v.x*v.x+v.z*v.z))*Mathf.Rad2Deg;
    static WingMotion New(bool canopy)
    {
        var b=new WingMotion();b.Reset(new(0,900,0),new(0,-14,-37));
        for(int n=0;n<840;n++)b.Step(dt,0,0,canopy&&n>=8?1:0,0,true);
        return b;
    }
    public static void Run(string dir)
    {
        using var log=new StreamWriter(Path.Combine(dir,"response.csv"));
        log.WriteLine("phase,axis,input,commandTick,firstDeltaTick,thresholdTick,d50,d100,d200,residual");
        foreach(bool canopy in new[]{false,true})
        foreach(string axis in new[]{"roll","pitch","dive","brake"})
        foreach(float value in new[]{.20f,.55f,1f}){
            var m=New(canopy);var rest=New(canopy);
            int command=-1,first=-1,threshold=-1;
            float a=0,b=0,c=0;
            for(int n=1;n<=360;n++){
                float press=n<=120?value:0;
                m.Step(dt,axis=="roll"?press:0,axis=="pitch"?press:axis=="dive"?-press:0,0,axis=="brake"?press:0,true);
                rest.Step(dt,0,0,0,0,true);
                float input=axis=="roll"?m.Turn:axis=="brake"?m.Brake:Abs(m.Pitch);
                float delta=axis=="roll"?m.Bank:axis=="brake"?rest.Speed-m.Speed:Elevation(m.Velocity)-Elevation(rest.Velocity);
                float target=axis=="roll"?.5f:axis=="pitch"?.1f:.1f;
                if(input>.001f&&command<0)command=n;
                if(Abs(delta)>1e-5f&&first<0)first=n;
                if(Abs(delta)>=target&&threshold<0)threshold=n;
                switch(n){case 6:a=delta;break;case 12:b=delta;break;case 24:c=delta;break;}
            }
            float residual=Max(Abs(m.Bank),Max(Abs(m.Turn),Max(Abs(m.Pitch),Abs(m.Brake))));
            log.WriteLine($"{(canopy?"canopy":"suit")},{axis},{value:F2},{command},{first},{threshold},{a:F5},{b:F5},{c:F5},{residual:F5}");
            if(command!=1||first<1||threshold<1||residual>.01f)throw new Exception("input did not settle");
        }
    }
}
