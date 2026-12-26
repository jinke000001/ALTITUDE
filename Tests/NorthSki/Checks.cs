using UnityEngine;
using Altitude;
using System;
using System.IO;
using System.Diagnostics;
using static UnityEngine.Mathf;
using static System.Console;
using System.Collections.Generic;

partial class Probe
{
    static void Legacy()
    {
        int points=0;
        for(int i=-160;i<=4800;i++){
            float s=i*.25f;
            Require(Short.Grade(s)==Bowl.Grade(s)&&Long.Grade(Long.Prefix+s)==Bowl.Grade(s),"grade splice");
            for(int x=-25;x<=25;x+=5){
                var p=Bowl.At(s,x);
                Require((Long.At(s+Long.Prefix,x)-p).sqrMagnitude==0&&(Short.At(s,x)-p).sqrMagnitude==0,"position splice");
                if(s>=0)Require(Long.Packed(s+Long.Prefix,x)==Bowl.Track(s)&&Long.Launch(Long.Prefix+s,x,25)==Bowl.Launch(s,x,25),"legacy pressure");
                points++;
            }
        }
        int ticks=0;
        foreach(bool keys in new[]{false,true})foreach(bool wide in new[]{false,true})foreach(int err in new[]{0,1,2}){
            RunEvidence.Branch=wide?"wide":"groove";
            var old=new Skiing(new Studio(),new Highlands(),new RunEvidence(),true);
            var candidate=new NorthRace(Short);
            old.Reset(false);candidate.Reset();
            int k=0;
            for(;k<120*170&&!old.Finished;k++){
                if(err==1&&(k==1261||k==4200||k==6500)){old.Reset(true);candidate.Reset(true);}
                NorthPilot.Read(candidate,keys,false,wide,out float turn,out float push,out float brake);
                if(err==2){turn=k<1250?1:0;push=1;brake=0;}
                if(err==0&&!keys){
                    var ai=old.Assist();
                    Require(ai.Turn==turn&&ai.Gas==push&&ai.Brake==brake,"legacy pilot");
                }
                var input=new Axes{Turn=turn,Keys=keys,Gas=push,Brake=brake};
                old.Step(1f/120,input,k);
                candidate.Step(turn,0,push,brake,keys);
                var ski=candidate.Skis;
                Require(old.Distance==candidate.Distance&&old.Offset==ski.Offset&&old.Speed==ski.Speed&&old.Applied==ski.Edge,"legacy state");
                Require(old.Passed==candidate.Passed&&old.Misses==candidate.Misses&&old.Posts==candidate.Posts&&old.Metric==candidate.Tight&&old.Finished==candidate.Finished,"legacy scoring");
            }
            Require(old.Finished,"legacy run did not finish");ticks+=k;
        }
        WriteLine($"Legacy parity {ticks} fixed steps in 12 original runs, {points} common positions. Short and relay finish {Long.At(Long.Length)}.");
    }
    static void Bind()
    {
        int runs=0,steps=0;
        foreach(bool extended in new[]{false,true})foreach(bool keys in new[]{false,true})
        foreach(string mode in new[]{"groove","wide","blue","straight"}){
            RunEvidence.Branch=mode;RunEvidence.Keys=keys;
            var log=new RunEvidence();
            var c=new NorthSkiing(new Studio(),new Highlands(),log,true,extended);
            c.Reset(false);
            var piste=extended?Long:Short;
            var r=new NorthRace(piste);r.Reset();
            int k=0;
            for(;!c.Finished&&k<120*440;k++){
                var a=c.Assist();
                if(mode=="blue"&&k==7800){r.Reset(true);c.Reset(true);a=c.Assist();}
                c.Step(1f/120,a,k);r.Step(a.Turn,a.Pitch,a.Gas,a.Brake,a.Keys);
                Require(c.Distance==r.Distance&&c.Speed==r.Skis.Speed&&c.Offset==r.Skis.Offset&&c.Misses==r.Misses&&c.Passed==r.Passed&&c.Metric==r.Tight&&c.Finished==r.Finished,"binding state");
                Require(c.Sector==(r.Next>=(extended?48:10)?2:r.Next>=(extended?22:5)?1:0),"sector");
            }
            Require(c.Finished&&c.GateCount==piste.GateCount&&log.events.Count==2+c.GateCount,"binding report");
            steps+=k;runs++;
        }
        WriteLine($"Integration {runs} runs, {steps} steps. Splits and gate counts exact.");
    }
    static void QA()
    {
        float gradeMin=1,gradeMax=0,radius=1e6f,minSpacing=1e6f,gateGap=1e6f,gradeDiff=0,crown=0;
        double len=0;
        int gates=0,contacts=0,count=0,branches=0;
        for(int i=1;i<=NorthPiste.Join;i++){
            float slope=Long.Grade(i);
            var d=Long.At(i)-Long.At(i-1);
            len+=d.magnitude;d.y=0;
            Require(Abs(d.magnitude-1)<.002f,"plan");
            gradeDiff=Max(gradeDiff,Abs(.5f*(slope+Long.Grade(i-1))-(Long.At(i-1).y-Long.At(i).y)));
            radius=Min(radius,1/(Long.Down(i)-Long.Down(i-1)).magnitude);
            gradeMin=Min(gradeMin,slope);gradeMax=Max(gradeMax,slope);
            float s=i;
            for(int u=-25;u<=25;u+=5){
                var p=Long.At(i,u);
                Require(p.x< -440&&p.z<=4110&&p.z>=1100,"range");
                var delta=Long.At(i,u+.1f)-Long.At(i,u-.1f);
                var f=Long.At(i+.1f,u)-Long.At(i-.1f,u);
                Require(Vector3.Cross(f,delta).y>.032f,"folded");
                crown=Max(crown,Abs(delta.y*5));count++;
            }
        }
        for(int i=0;i<Long.GateCount;i++){
            float station=Long.Gate(i);
            if(i>0)minSpacing=Min(minSpacing,station-Long.Gate(i-1));
            if(Long.Split(i)){
                gateGap=Min(gateGap,Abs(Long.Lane(i)-Long.Lane(i,true))-2*SnowBowl.Wide);
                branches++;
            }
            foreach(bool shelf in new[]{false,true}){
                if(shelf&&!Long.Split(i))continue;
                float x=Long.Lane(i,shelf),w=SnowBowl.Wide;
                Require(Long.Track(station,shelf)==x&&Long.Packed(station,x)==x&&Abs(x)+w<25,"pole width");
                var l=Long.At(station,x-w);var r=Long.At(station,x+w);var delta=r-l;
                delta.y=0;
                Require(Abs(delta.magnitude-2*w)<.002f&&Abs(Vector3.Dot(delta,Long.Down(station)))<.002f,"pole alignment");
                gates++;
            }
            foreach(float d in new[]{0f,1.85f,1.86f,5.22f,5.25f,5.5f,5.62f,5.8f}){
                foreach(bool shelf in new[]{false,true}){
                    if(shelf&&!Long.Split(i))continue;
                    var race=new NorthRace(Long);
                    for(int n=0;n<i;n++)race.Register(Long.Lane(n,shelf));
                    float x=Long.Lane(i,shelf);
                    float offset=x+Sign(x)*d;
                    race.Skis.Reset(station-.02f,offset,21);
                    race.Step(0,0,0,0,false);
                    Require(race.Next==i+1&&race.LastShelf==shelf,"station");
                    if(d!=1.85f&&d!=5.5f)Require(race.LastTight==(d<1.85f)&&race.LastInside==(d<5.5f),"gate threshold");
                    Require(race.LastPost==(Abs(d-5.5f)<.27f),"post");
                    int before=race.Tight,hits=race.Passed,posts=race.Posts;
                    float s=race.Distance;
                    race.Reset(true);
                    Require(race.Skis.Speed==0&&race.Distance<=s&&race.Distance>=station&&race.Next==i+1&&race.Tight==before&&race.Passed==hits&&race.Posts==posts,"recover");
                    if(shelf)Require(Abs(race.Skis.Offset-x)<.02f,"rescue route");
                    for(int j=0;j<250;j++)race.Step(0,0,1,0,false);
                    Require(race.Next==i+1&&race.Skis.Speed>1,"double reward");
                    contacts++;
                }
            }
        }
        WriteLine($"Prefix length on surface {len:F2} m, grade {gradeMin:F3}..{gradeMax:F3} error {gradeDiff:F6}, cross-grade max {crown:F3}, radius >= {radius:F1}m, {count} footprint samples.");
        WriteLine($"Pass planes {gates} including {branches} dual stations, minimum spacing {minSpacing}m and gap {gateGap}m, {contacts} contact/recovery tests.");
    }
    static void Performance()
    {
        var sw=new Stopwatch();
        using var w=CSV("timing","version,loop,ticks,ms,nsPerStep,newBytes");
        foreach(var piste in new[]{Short,Long}){
            var race=new NorthRace(piste);
            var series=new List<double>();
            for(int i=-1;i<10;i++){
                race.Reset();
                int ticks=0;
                long alloc=GC.GetAllocatedBytesForCurrentThread();
                sw.Restart();
                while(!race.Finished){
                    NorthPilot.Read(race,false,false,false,out float t,out float g,out float b);
                    race.Step(t,0,g,b,false);ticks++;
                }
                sw.Stop();
                long delta=GC.GetAllocatedBytesForCurrentThread()-alloc;
                if(i<0)continue;
                double ms=sw.ElapsedTicks*1e3/Stopwatch.Frequency;
                series.Add(ms*1e6/ticks);
                w.WriteLine($"{piste.Length},{i},{ticks},{ms:F3},{ms*1e6/ticks:F2},{delta}");
                Require(delta==0,"tick allocation");
            }
            series.Sort();
            WriteLine($"Warm {piste.Length}m race+pilot .NET {(series[4]+series[5])/2:F1} ns/step median, {series[9]:F1} high, 0 bytes.");
        }
    }
}
