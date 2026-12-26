// Open-loop button pulse experiment. No feedback steering, target tracking or WingPilot.
// Distance cues and first pull time choose onsets. All axes are exclusively -1, 0 or 1.
using System;
using System.IO;
using UnityEngine;
using Altitude;
using static System.MathF;
static class Simple
{
    const float dt=1f/120;
    static readonly Vector3 start=new(542,690,1170),one=new(212,450,704),two=new(97,329,388);
    static readonly Vector3 pad=new(-270,65,-165),north=new(0,0,-1);
    static float Flat(Vector3 v)=>Sqrt(v.x*v.x+v.z*v.z);
    static float S(float x,float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,x));
    static bool Cross(Vector3 p,Vector3 q,Vector3 gate,Vector3 n,ref float y,ref float x)
    {
        float before=Vector3.Dot(p-gate,n),after=Vector3.Dot(q-gate,n);
        if(before>=0||after<0)return false;
        var delta=p+(q-p)*(-before/(after-before))-gate;
        x=Vector3.Dot(delta,Vector3.Cross(Vector3.up,n.normalized));
        y=delta.y;
        return true;
    }
    public static void Run(Surface surface,string dir)
    {
        using var log=new StreamWriter(Path.Combine(dir,"simple.csv"));
        log.WriteLine("mode,seed,t1,t2,tl,t3,t4,tr,p1,p2,left,p3,p4,right,x1,y1,x2,y2,bx,by,gate1,gate2,bridge,t,distance,landed");
        foreach(string mode in new[]{"exact","short","four","late","wide"})
        for(int trial=0;trial<(mode=="exact"?1:96);trial++){
            var seed=58294+trial*479;
            var r=new Random(seed);
            float Noise(float a)=>mode=="exact"?0:((float)r.NextDouble()*2-1)*a;
            float[] cue={3,835,716,520,185,70};
            float[] duration={.95f,.3f,.27f,.3f,.32f,.55f};
            float[] onset={-1,-1,-1,-1,-1,-1};
            float[] reaction=new float[6];
            for(int i=0;i<6;i++){
                reaction[i]=Max(0,Noise(mode=="late"?.55f:.20f))+(mode=="late"?.24f:0);
                bool yaw=i==2||i==5;
                duration[i]+=Noise(yaw?(mode=="wide"?.10f:.034f):.11f);
            }
            if(mode=="short")duration[3]=duration[4]=0;
            float x1=999,x2=999,y1=999,y2=999,bx=999,by=999,arm=999;
            bool ok1=false,ok2=false,ok3=false,stopping=false;
            int n=0;
            var b=new WingMotion();b.Launch(start,one-start);
            while(!b.Finished&&n<120*95){
                var p=b.Position;float t=n*dt;
                for(int i=0;i<6;i++)if(onset[i]<0&&(i==0?t>=cue[0]:p.z<=cue[i]))onset[i]=t+reaction[i];
                bool On(int i)=>onset[i]>=0&&t>=onset[i]&&t<onset[i]+duration[i];
                float yaw=On(2)?-1:On(5)?1:0;
                float pull=On(0)||On(1)||On(3)||On(4)?1:0;
                stopping|=b.Canopy&&Flat(p-pad)<20;
                b.SetWind(Vector3.up*(1.5f*S(p.z,1160,1090)*S(p.z,730,810)));
                b.Step(dt,yaw,pull,t>=arm+.45f?1:0,stopping?1:0,ok3,true);
                n++;
                var q=b.Position;
                if(x1==999&&Cross(p,q,one,new(-.44f,0,-.898f),ref y1,ref x1))
                    ok1=Abs(x1)<39&&y1>=-50&&y1<=48;
                if(x2==999&&Cross(p,q,two,new(-.267f,0,-.964f),ref y2,ref x2))
                    ok2=ok1&&Abs(x2)<39&&y2>=-50&&y2<=48;
                if(bx==999&&Cross(p,q,default,north,ref by,ref bx)){
                    bx=-bx;
                    ok3=ok2&&Abs(bx)<118&&by>74;
                    if(ok3)arm=t+dt;
                }
                float terrain=surface.Ground(q,pad);
                if(q.y<=terrain)b.Touch(new(q.x,terrain,q.z),Vector3.up,Flat(q-pad)<=42);
            }
            log.Write($"{mode},{seed}");
            foreach(float val in onset)log.Write($",{val:F3}");
            foreach(float val in duration)log.Write($",{val:F3}");
            log.WriteLine($",{x1:F1},{y1:F1},{x2:F1},{y2:F1},{bx:F1},{by:F1},{ok1},{ok2},{ok3},{n*dt:F3},{Flat(b.Position-pad):F2},{b.Landed}");
        }
    }
}
