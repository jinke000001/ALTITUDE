using System;
using UnityEngine;
using static UnityEngine.Mathf;
namespace Altitude
{
    static partial class Bench
    {
        static void Flights()
        {
            using var tab=Csv("flights","mode,key,high,period,delay,finished,respawns,gates,precise,collisions,last,time,clearance,firstfail,taps,elevator");
            int count=0,full=0,assist=0,hazards=0;
            var surface=heightQuery;
            foreach(string mode in new[]{"idle","gas","pitch","steer","tap","first","race"})
            foreach(bool key in new[]{false,true})foreach(bool high in new[]{false,true})
            foreach(int period in mode=="first"||mode=="tap"?new[]{12,18,24,30}:new[]{key?10:1})
            foreach(int delay in mode=="first"||mode=="tap"||mode=="race"?new[]{0,12,24}:new[]{0}){
                if((mode=="idle"||mode=="gas"||mode=="steer"||mode=="tap")&&high)continue;
                int ticks=0,resets=0,core=0,bangs=0,changes=0,lifts=0;
                var r=new AirTrack();r.Reset(false);
                var v=r.Craft;
                var k=new AirPilot();
                float t=0,g=0,p=0,minimum=999,at=0;
                var queue=new (float t,float p,float g)[delay+1];
                string fault="";
                int since=0;
                while(!r.Done&&ticks<120*128){
                    if(mode=="first"||mode=="tap"){
                        if(since%period==0&&since>=240){
                            var target=r.Target.Centre;
                            if(high&&(r.Next==1||r.Next==2))target.y=r.Next==1?94:103;
                            var d=target-v.Position;
                            float heading=Atan2(d.x,Max(85,d.z));
                            float bank=Clamp(3.9f*(heading-v.Heading)-v.Bank*.43f,-1,1);
                            float pitch=Clamp(1.8f*Atan2(d.y,Max(85,d.z))-v.Climb*.61f,-1,1);
                            float steer=key?(Abs(bank)>.13f?Sign(bank):0):Round(bank*6)/6;
                            float up=key?(Abs(pitch)>.19f?Sign(pitch):0):Round(pitch*6)/6;
                            if(mode=="tap")up=v.Position.z>111&&v.Position.z<354?(key?1:.49f):0;
                            if(steer!=t||up!=p)changes++;
                            t=steer;p=up;g=0;
                        }
                    }else{
                        k.Read(r,high,key,out t,out p,out g);
                        if(mode=="idle")p=t=g=0;
                        if(mode=="gas"){p=t=0;g=1;}
                        if(mode=="pitch")t=0;
                        if(mode=="steer")p=g=0;
                    }
                    queue[ticks%queue.Length]=(t,p,g);
                    var a=queue[(ticks+1)%queue.Length];
                    if(a.p!=0)lifts++;
                    var before=v.Position;var gate=r.Target;
                    r.Fly(dt,a.t,a.p,a.g,0,key);ticks++;since++;
                    float gap=r.Margin(surface);minimum=Min(minimum,gap);
                    bool fail=gap<=0||r.OutOfPlay();
                    if(gap<=0)bangs++;
                    if(!fail){
                        int n=r.Next;
                        var pass=r.Advance(before);
                        if(pass==AirTrack.Transit.Through){
                            var hit=r.LastCrossing;
                            float y=Abs(hit.y-gate.Centre.y);
                            if(n==1||n==2)y=Min(y,Abs(hit.y-(n==1?94:103)));
                            if(Abs(gate.Across(hit))<=18&&y<=Precision(n))core++;
                        }
                        if(pass==AirTrack.Transit.Outside||v.Position.z<gate.Centre.z-650)fail=true;
                    }
                    if(fail){
                        if(at==0)at=v.Position.z;
                        fault=gap<=0?"contact":"outside";
                        if(resets==4||mode=="race"&&resets>1)break;
                        resets++;r.Reset(true);k.Reset();since=0;t=p=g=0;Array.Clear(queue);
                    }
                }
                tab.WriteLine($"{mode},{key},{high},{period},{delay},{r.Done},{resets},{r.Next},{core},{bangs},{fault},{ticks*dt:F3},{minimum:F2},{at:F2},{changes},{lifts}");
                if(mode=="first"||mode=="race"){
                    count++;if(r.Done)full++;if(resets>0)assist++;if(bangs>0)hazards++;
                }
            }
            Console.WriteLine($"First+race {full}/{count} complete, {assist} with rescue attempts, {hazards} with contact.");
        }
        static float Precision(int n)=>21;
    }
}
