using System;
using System.IO;
using System.Globalization;
using UnityEngine;
using static UnityEngine.Mathf;
namespace Altitude
{
    static partial class Probe
    {
        const float dt=1f/120;
        static string outDir,source;
        static Survey survey;
        static StreamWriter rows;
        static bool Flight(string name,bool over=false,bool outer=false,bool keys=false,int lag=0,
                           int blind=0,bool rescue=false,bool trace=false,int strike=-1,int loss=0,bool upstreamOnly=false)
        {
            var track=new HeadwaterTrack();var pilot=new HeadwaterPilot();
            track.Reset(false);pilot.Reset();var plane=track.Craft;
            var controls=new Vector3[lag+1];
            AirTrack.HeightAt height=survey.Height;
            using var tape=trace?new StreamWriter(Path.Combine(outDir,name+".csv")):null;
            tape?.WriteLine("tick,x,y,z,vx,vy,vz,turn,pitch,gas,next,s,drift,bank,margin,gate");
            string reason="timeout";float minClearance=999,after=999,maxBank=0,maxDrift=0,maxSpeed=0;
            float bridge=0,worst=0,old=0;
            int tick=0,revives=0,misses=0,interruptions=0;
            string fault="none";
            while(tick<120*470){
                var previous=plane.Position;
                pilot.Read(track,over,outer,keys,out float x,out float y,out float gas);
                if(blind==1||blind==2||track.Upstream&&(blind==3||blind==4)){x=y=0;gas=blind==1||blind==3?0:1;}
                if(track.Upstream&&blind==5)x=0;
                if(track.Upstream&&blind==6)y=0;
                if(track.Next==strike&&revives==0){
                    x=strike==13?1:0;
                    y=strike==13?0:strike==35?1:-1;gas=1;
                }
                if(loss>0&&tick%(17*120)>=17*120-loss){
                    if(tick%(17*120)==17*120-loss)interruptions++;
                    x=y=gas=0;
                }
                if(keys&&(x!=Round(x)||y!=Round(y)||gas!=Round(gas)))throw new Exception("digital");
                controls[tick%controls.Length]=new Vector3(x,y,gas);
                var a=upstreamOnly&&!track.Upstream?controls[tick%controls.Length]:controls[(tick+1)%controls.Length];
                track.Fly(dt,a.x,a.y,a.z,0,keys);
                tick++;
                var p=plane.Position;var v=plane.Velocity;
                float clearance=track.Margin(height);
                if(!float.IsFinite(clearance+p.x+p.y+p.z+v.magnitude))throw new Exception("non-finite");
                minClearance=Min(clearance,minClearance);
                if(track.Upstream)after=Min(after,clearance);
                maxBank=Max(maxBank,Abs(plane.Bank)*Rad2Deg);maxSpeed=Max(maxSpeed,plane.Speed);
                maxDrift=Max(maxDrift,Abs(track.Drift));
                int n=track.Next;
                var gate=track.Target;
                var pass=AirTrack.Transit.None;
                if(clearance<=0)reason="terrain";
                else if(track.OutOfPlay())reason="outside";
                else{
                    pass=track.Advance(previous);
                    if(pass==AirTrack.Transit.Outside)reason="miss";
                    if(pass==AirTrack.Transit.Through){
                        if(n==1)bridge=track.LastCrossing.y;
                        if(n==7)old=tick*dt;
                        if(track.Outer&&n>=8)gate=HeadwaterTrack.Gate(n-8,true);
                        float lateral=Abs(gate.Across(track.LastCrossing));
                        float h=Abs(track.LastCrossing.y-gate.Centre.y);
                        if(over&&n==1)h=Abs(track.LastCrossing.y-94);
                        if(over&&n==2)h=Abs(track.LastCrossing.y-103);
                        worst=Max(worst,lateral);
                        if(lateral>18||h>21)misses++;
                        if(track.Done)reason="done";
                    }
                }
                if(trace&&(tick%6==0||pass!=AirTrack.Transit.None||reason!="timeout"))
                    tape.WriteLine($"{tick},{p.x:F3},{p.y:F3},{p.z:F3},{v.x:F3},{v.y:F3},{v.z:F3},{a.x:F4},{a.y:F4},{a.z:F3},{track.Next},{track.Progress:F2},{track.Drift:F2},{plane.Bank*Rad2Deg:F2},{clearance:F2},{pass}");
                if(strike>=0&&revives==0&&reason!="timeout"&&reason!="done"&&n==strike){
                    fault=reason;reason="timeout";
                    bool wasOuter=track.Outer;
                    track.Reset(true);pilot.Reset();revives++;Array.Clear(controls);
                    if(track.Next!=n||track.Outer!=wasOuter||track.Margin(height)<=0||track.Turn!=0||track.Pitch!=0)
                        throw new Exception("fault reset");
                    continue;
                }
                if(reason!="timeout")break;
                if(rescue&&pass==AirTrack.Transit.Through){
                    track.Reset(true);pilot.Reset();revives++;Array.Clear(controls);
                    if(track.Next!=n+1||track.Margin(height)<=0)throw new Exception("unsafe rescue");
                }
            }
            rows.WriteLine($"{name},{over},{outer},{keys},{lag},{blind},{revives},{survey.grid},{survey.backdrop},{reason},{track.Next},{tick*dt:F3},{minClearance:F2},{after:F2},{maxBank:F2},{maxSpeed:F2},{maxDrift:F2},{worst:F2},{misses},{bridge:F2},{old:F3},{track.Outer},{strike},{fault},{loss},{interruptions}");
            Console.WriteLine($"{name,-19} {reason,9} n={track.Next,2} {tick*dt,6:F2}s old={old:F2} arch={bridge:F1} min={minClearance,6:F2} up={after,6:F2} bank={maxBank:F1} drift={maxDrift:F1} gate={worst:F1} misses={misses} end={track.Progress:F0}m");
            return reason=="done"&&track.Outer==outer&&track.Under!=over;
        }
        static void Main(string[] args)
        {
            CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
            outDir=args[0];source=args[1];
            survey=new Survey(source);
            Route();GateBoundaries(false);GateBoundaries(true);
            foreach(bool over in new[]{false,true})foreach(bool keys in new[]{false,true})LakeParity(over,keys);
            Console.WriteLine($"Geometry, gate and compatibility checks: {checks}");
            using var logs=new StreamWriter(Path.Combine(outDir,"runs.csv"));rows=logs;
            rows.WriteLine("name,over,outer,keys,lag,blind,revives,grid,base,result,passed,time,min,extensionMin,bank,speed,drift,gateError,misses,arch,old,chosenOuter,strike,fault,loss,interruptions");
            foreach(bool over in new[]{false,true})
            foreach(bool outer in new[]{false,true})
            foreach(bool keys in new[]{false,true}){
                string name=(over?"over":"under")+(outer?"-upper":"-river")+(keys?"-keys":"-axis");
                Flight(name,over,outer,keys,trace:true);
                if(Array.IndexOf(args,"lag")>=0){
                    foreach(int lag in new[]{6,12,24,36,48})Flight(name+"-"+lag,over,outer,keys,lag);
                    foreach(int lag in new[]{24,36,48})Flight(name+"-new"+lag,over,outer,keys,lag,upstreamOnly:true);
                    foreach(int loss in new[]{12,24,48,90})Flight(name+"-gap"+loss,over,outer,keys,loss:loss);
                }
            }
            Flight("idle",blind:1);Flight("full",blind:2);
            for(int blind=3;blind<=6;blind++)Flight("no-input"+blind,blind:blind);
            Flight("rescue",rescue:true);Flight("rescue-upper",true,true,true,rescue:true);
            foreach(int force in new[]{1,13,20,35}){
                Flight("strike"+force,false,false,false,strike:force);
                Flight("strike-high"+force,true,true,true,strike:force);
            }
            if(Array.IndexOf(args,"grid")>=0){
                foreach(float backdrop in new[]{180,1850})
                foreach(int grid in new[]{5,10,20,40,64,96,127}){
                    survey=new Survey(source,grid,backdrop);
                    foreach(bool outer in new[]{false,true})
                    foreach(bool keys in new[]{false,true})
                        Flight($"grid{grid}-{backdrop}-{outer}-{keys}",false,outer,keys);
                }
            }
            if(Array.IndexOf(args,"rings")>=0){
                foreach(float backdrop in new[]{180,1850})
                foreach(int grid in new[]{0,-1,-2,-3,-4}){
                    survey=new Survey(source,grid,backdrop);
                    int total=0,dry=0,side=0;
                    float worst=0;
                    for(int s=(int)HeadwaterLine.Seam+5;s<=HeadwaterLine.End;s+=5){
                        for(int dir=-1;dir<=1;dir++){
                            var p=HeadwaterLine.River(s,dir*.5f);
                            if(p.z<=1940)continue;
                            float delta=survey.Ring(p.x,p.z)-p.y;
                            if(dir==0){total++;if(delta>0)dry++;worst=Max(worst,delta);}
                            else if(delta>0)side++;
                        }
                    }
                    Console.WriteLine($"Horizon samples {-grid}x base={backdrop} center exposed={dry}/{total} halfwidth exposed={side}/{2*total} peak={worst:F1}m generation={survey.RingMs:F1} ms");
                    foreach(bool outer in new[]{false,true})
                    foreach(bool keys in new[]{false,true})
                        Flight($"rings{grid}-{backdrop}-{outer}-{keys}",false,outer,keys);
                }
            }
        }
    }
}
