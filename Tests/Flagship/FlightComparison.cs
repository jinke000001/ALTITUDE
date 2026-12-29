using System;
using UnityEngine;
using static System.Math;

namespace Altitude.Tests
{
    public static class FlightComparison
    {
        const float Dt=1f/120;
        static void Check(bool ok,string message) { if(!ok)throw new Exception(message); }
        static (int ticks,float loss,float cost) Pass(bool sport,bool high,bool digital,int side)
        {
            var route=new AirTrack();
            var v=route.Craft;
            v.Sport=sport;
            route.Reset(false);
            var pilot=new AirPilot();
            float min=999;
            int tick=0,start=-1,end=-1;
            for(;!route.Done&&tick<9000;tick++){
                pilot.Read(route,high,digital,out var turn,out var pitch,out var gas);
                Vector3 before=v.Position;
                if(side!=0&&tick==216){
                    Check(v.TryRoll(side),"roll refused");
                    start=tick;
                }
                if(side!=0&&tick>=216&&tick<226)turn=.22f*side;
                route.Fly(Dt,turn,pitch,gas,0,digital);
                min=Min(min,route.Margin((x,z)=>0));
                if(v.Rolls==1&&end<0)end=tick+1;
                var through=route.Advance(before);
                Check(through!=AirTrack.Transit.Outside,"missed a gate");
            }
            Check(route.Done&&route.Under!=high&&v.Sport==sport&&min>0&&v.Rolls==Abs(side),"unfinished or unsafe");
            Console.WriteLine($"sport={sport} high={high} digital={digital} side={side} t={tick*Dt:F3} roll={(end-start)*Dt:F3} water/bridge={min:F2}");
            return (end-start,tick*Dt,min);
        }
        public static void Run()
        {
            foreach(bool high in new[]{false,true})
            foreach(bool digital in new[]{false,true})
            foreach(int direction in new[]{0,-1,1}){
                var a=Pass(false,high,digital,direction);
                var b=Pass(true,high,digital,direction);
                if(direction!=0)Check(b.ticks<a.ticks&&b.ticks*Dt>=1.25f,"sport response");
            }
            Console.WriteLine("24 flight passes. Plane gates, flat water and bridge only. Terrain tested in Player.");
        }
    }
}
