// Numerical QA only. No game object, input, assets, device or preferences.
using System;
using System.Globalization;
using UnityEngine;
using Altitude;
using static System.MathF;

static class WingBoundary {
    const float Step=1f/120;
    static readonly Vector3 Launch=new(542,690,1170), First=new(212,450,704);
    static float LiftFactor(float z){
        float Ramp(float x){
            float t=Clamp01(x);
            return t*t*(3-2*t);
        }
        float Clamp01(float a)=>Math.Clamp(a,0f,1f);
        return Ramp((1160-z)/70)*Ramp((z-730)/80);
    }
    static (double time,double side,double height) FirstGate(float wind,int pullSteps=0,int onset=360){
        WingMotion m=new();
        m.Launch(Launch,First-Launch);
        double Plane(Vector3 p)=>(212-p.x)*.44+(704-p.z)*.898;
        for(int i=0;i<4800;i++){
            var a=m.Position;
            m.SetWind(new(0,wind*LiftFactor(a.z),0));
            m.Step(Step,0,i>=onset&&i<onset+pullSteps?1:0,0,0,false);
            var b=m.Position;
            if(Plane(a)<0&&Plane(b)>=0){
                double t=Plane(a)/(Plane(a)-Plane(b));
                double x=a.x+t*(b.x-a.x)-212,y=a.y+t*(b.y-a.y)-450,z=a.z+t*(b.z-a.z)-704;
                return ((i+t)/120,(-x*.898+z*.44)/Math.Sqrt(.44*.44+.898*.898),y);
            }
        }
        throw new Exception("missing first crossing");
    }
    static bool Inside((double time,double side,double height) g)=>Math.Abs(g.side)<=39&&g.height>=-50&&g.height<=48;
    static int checks;
    static void Check(bool value,string message){
        if(!value)throw new Exception(message);
        checks++;
    }
    static void Boundary(){
        // Exact selected Touch member with controlled pre-contact fields.
        foreach(var speed in new[]{4f,12f,16.599f,16.601f,23f})
        foreach(var sink in new[]{-1f,0,.01f,4f,6.799f,6.801f})
        foreach(var bank in new[]{-30f,-29.99f,0,29.99f,30f})
        foreach(var normalY in new[]{.8199f,.8201f,1f})
        foreach(bool canopy in new[]{false,true})
        foreach(bool zone in new[]{false,true}){
            if(sink>speed)continue;
            var n=new Vector3(Sqrt(1-normalY*normalY),normalY,0);
            var v=new Vector3(0,0,Sqrt(speed*speed-sink*sink))-n*sink;
            var test=new Contact{Velocity=v,Canopy=canopy,bank=bank};
            bool wanted=zone&&canopy&&normalY>.82&&Abs(bank)<30&&speed<16.6&&sink>0&&sink<6.8;
            bool landed=test.Touch(new(4,65.96f,2),n,zone);
            Check(landed==wanted&&test.Crashed!=landed,"classification");
            Check(test.Speed==0&&test.Position.y==65.96f&&Abs(test.TouchSink-Max(0,sink))<.0001f&&
                  Abs(test.TouchSpeed-speed)<.001f,"lost approach data");
            Check(test.Touch(Vector3.zero,Vector3.up,!zone)==landed&&test.Position.y==65.96f,"touch applied twice");
        }
        Console.WriteLine($"extracted contact assertions {checks}");
    }
    static void LiveMethods(){
        // Same candidate, no forced private state. Arm, inflate, land, retry.
        foreach(bool zone in new[]{false,true}){
            var m=new WingMotion();
            m.Reset(new(0,700,0),new(0,-3,-10));
            for(int k=0;k<600;k++){
                m.Step(Step,0,0,k<3?0:1,0,true);
                Check(m.Armed==(k>=2&&k<24),"arming");
                Check(m.Opening==(k>=24&&k<256),"opening");
                Check(m.Canopy==(k>=256),"canopy");
            }
            float approach=m.Speed,sink=-m.Velocity.y;
            bool expected=zone&&sink>0&&sink<6.8f&&approach<16.6f;
            Check(expected==zone,"landing control case needs steady flight");
            Check(m.Touch(new(0,65.96f,0),Vector3.up,zone)==expected&&m.Speed==0&&m.TouchSpeed==approach,"integration landing");
            Console.WriteLine($"integrated contact zone={zone} speed={approach:F3} sink={sink:F3} landed={m.Landed} impact={m.Impact:F3}");
            m.Launch(Launch,First-Launch);
            Check(!m.Finished&&!m.Canopy&&!m.Opening&&!m.Armed&&m.Deploy==0&&m.TouchSpeed==0&&m.TouchSink==0,"retry retained state");
        }
        var h=new WingMotion();h.Launch(Launch,First-Launch);
        for(int k=0;k<750;k++)h.Step(Step,0,0,1,0,k>200);
        Check(!h.Canopy&&!h.Opening&&!h.Armed,"inherited pedal armed");
        for(int k=0;k<2;k++)h.Step(Step,0,0,0,0,true);
        for(int k=0;k<80;k++)h.Step(Step,0,0,1,0,true);
        Check(!h.Opening&&!h.Canopy,"two-step gap released");
        for(int k=0;k<3;k++)h.Step(Step,0,0,0,0,true);
        for(int k=0;k<21;k++)h.Step(Step,0,0,1,0,true);
        Check(h.Armed&&!h.Opening,"21-tick tap");
        h.Clear();
        for(int k=0;k<80;k++)h.Step(Step,0,0,1,0,true);
        Check(!h.Armed&&!h.Opening,"held after clear");
    }
    static void Main(){
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        Console.WriteLine("Pure motion + scripted lift, no terrain or application. Gate time uses the end of each movement step.");
        foreach(var lift in new[]{0,1.5f,2,2.5f,2.7f,2.8f,3,3.5f}){
            var g=FirstGate(lift);
            int pulse=0;
            while(pulse<=240&&!Inside(FirstGate(lift,pulse)))pulse++;
            Console.WriteLine($"wind={lift:F2} neutral_t={g.time:F5} side={g.side:F5} rel_y={g.height:F4} inside={Inside(g)} min_pull_at_3s_ticks={(pulse>240?-1:pulse)}");
        }
        float a=2.5f,b=3.5f;
        for(int i=0;i<15;i++){float mid=(a+b)/2;if(Inside(FirstGate(mid)))b=mid;else a=mid;}
        Console.WriteLine($"neutral first-gate threshold [{a:F5}, {b:F5}]");
        Boundary();
        LiveMethods();
        Console.WriteLine($"PASS {checks} assertions");
    }
}
