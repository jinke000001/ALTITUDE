using System;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;
namespace Altitude
{
    static partial class Probe
    {
        static void SightLines(bool sweep)
        {
            using var views=CSV("view","aspect,keys,branch,sector,all,validDepth,inView,firstSeen,bothVisible,bothAtFirst,flatLeft,flatRight,longest,east,offset,z,duration,landed");
            foreach(int offset in sweep?new[]{112,98}:new[]{98})
            foreach(int x in sweep?new[]{148,130,115,100}:new[]{148})
            foreach(int z in sweep?new[]{205,171}:new[]{205})
            foreach(float aspect in new[]{16f/9,16f/10})foreach(bool keys in new[]{false,true})foreach(string path in new[]{"east","west","sprint","idle"}){
                bool idle=path=="idle";
                var line=sweep?new RidgeCourse(194,offset,65,38,x,z,267+(z-205)*.39f,-20,184):new RidgeCourse();
                var pilot=new RidgePilot{West=path!="east",WaitBeforePull=path=="sprint"?240:0};
                pilot.Reset(line);
                var camera=new Optics{aspect=aspect};
                int period=2;
                int[] frames=new int[6],ready=new int[6],both=new int[6],visible=new int[6],run=new int[6],longest=new int[6];
                float[] first=new float[6],two=new float[6],left=new float[6],right=new float[6];
                int prev=-1;
                int unlock=0;
                var s=line.Suit;
                for(int tick=0;tick<120*121&&!s.Finished&&line.Failure==null;tick++){
                    if(tick%period==0){
                        int n=line.Next;
                        camera.Render(s,period*dt,tick==0,-1,0,true,out var eye,out var aim,out float fov,out float roll);
                        // Use the same eight-point camera obstruction test as AeroSport.
                        eye=Protect(eye,s.Position);
                        var dir=(aim-eye).normalized;
                        var side=Quaternion.AngleAxis(roll,dir)*Vector3.Cross(Vector3.up,dir).normalized;
                        var up=Vector3.Cross(dir,side).normalized;
                        float sh=1920/aspect;
                        float focal=.5f*sh/Mathf.Tan(fov*.5f*Deg2Rad);
                        bool Seen(Vector3 q,out float x,out float z){
                            var d=q-eye;
                            z=Vector3.Dot(d,dir);
                            x=960+Vector3.Dot(d,side)*focal/Max(.1f,z);
                            float y=.5f*sh-Vector3.Dot(d,up)*focal/Max(.1f,z);
                            return z>=21&&x>=83&&x<=1920-83&&y>=66&&y<=sh-66;
                        }
                        var mark=line.Junction?line.BankPoint(pilot.West):line.Aim;
                        bool visibleNow=Seen(mark,out _,out float depth);
                        bool alt=line.Junction&&Seen(line.BankPoint(!pilot.West),out _,out _);
                        if(prev!=n){
                            if(n==2){unlock=tick;Seen(line.Marks[2].Centre,out left[2],out _);Seen(line.WestGate.Centre,out right[2],out _);}
                            prev=n;
                        }
                        frames[n]++;
                        if(depth>=21)ready[n]++;
                        if(visibleNow){
                            if(visible[n]==0)first[n]=frames[n]*period*dt;
                            visible[n]++;run[n]++;longest[n]=Math.Max(longest[n],run[n]);
                        }else run[n]=0;
                        if(alt&&visibleNow){
                            if(both[n]==0)two[n]=frames[n]*period*dt;
                            both[n]++;
                        }
                    }
                    pilot.Read(line,keys,out var turn,out var pitch,out var gas,out var brake);
                    if(idle&&line.Junction&&tick-unlock<240)turn=0;
                    line.Step(dt,turn,pitch,gas,brake,keys,field);
                }
                if(!sweep){
                    Require(s.Landed&&left[2]>=240&&right[2]<=1580,"branch visibility");
                    Require(both[2]*period*dt>=(idle?1.75f:.6f),"decision too late");
                    for(int n=0;n<6;n++)Require(visible[n]>0&&first[n]<1,"unreadable gate");
                }
                for(int n=0;n<6;n++)views.WriteLine($"{aspect:F3},{keys},{path},{n+1},{frames[n]*period*dt:F2},{ready[n]*period*dt:F2},{visible[n]*period*dt:F2},{first[n]:F2},{both[n]*period*dt:F2},{two[n]:F2},{left[n]:F1},{right[n]:F1},{longest[n]*period*dt:F2},{line.Marks[2].Centre.x},{offset},{line.Marks[2].Centre.z},{s.Elapsed:F2},{s.Landed}");
            }
        }
    }
}
