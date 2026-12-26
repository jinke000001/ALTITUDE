using System;
using UnityEngine;
using static UnityEngine.Mathf;
namespace Altitude
{
    static partial class Bench
    {
        static void Rejoin()
        {
            using var tab=Csv("rejoin","keys,high,saved,idle,ticks,finished,last,respawn,margin,where,reason");
            var height=heightQuery;
            int total=0,passed=0;
            foreach(bool key in new[]{false,true})foreach(bool high in new[]{false,true})
            foreach(int pause in new[]{0,60,120,240})for(int checkpoint=0;checkpoint<8;checkpoint++){
                var r=new AirTrack();r.Reset(false);var p=new AirPilot();
                int tick=0,age=-1;float low=999,margin=999;
                string fault="none";
                while(tick<16000&&!r.Done){
                    if(r.Next==checkpoint&&age==-1){
                        r.Reset(true);p.Reset();age=0;
                        Require(r.Next==checkpoint&&!r.Assisting&&r.Turn==0&&r.Pitch==0,"reset state");
                        margin=r.Margin(height);
                    }
                    p.Read(r,high,key,out float turn,out float pitch,out float gas);
                    if(age>=0&&age<pause)turn=pitch=gas=0;
                    var before=r.Craft.Position;
                    r.Fly(dt,turn,pitch,gas,0,key);tick++;if(age>=0)age++;
                    float gap=r.Margin(height);
                    if(age>0)low=Min(low,gap);
                    if(gap<=0){fault="contact";break;}
                    if(r.OutOfPlay()){fault="boundary";break;}
                    if(r.Advance(before)==AirTrack.Transit.Outside){fault="outside";break;}
                }
                total++;if(r.Done)passed++;
                tab.WriteLine($"{key},{high},{checkpoint},{pause},{tick},{r.Done},{r.Next},{margin:F3},{low:F3},{r.Craft.Position.z:F2},{fault}");
            }
            Console.WriteLine($"Rejoin {passed}/{total} one reset, up to 2s neutral.");
        }

        // Reproduce a low-speed steering nudge, an indecisive change of mind,
        // a disconnect and a handbrake stop from the same surveyed position.
        static void Bars()
        {
            using var file=Csv("bars","long,gate,event,amount,sign,requested,last,selected,ok,where,velocity");
            int total=0,bad=0;
            foreach(bool lon in new[]{false,true}){
                var path=new WestRide(new WestSlope(),lon);
                foreach(float gate in lon?new[]{WestRide.Slab,WestRide.Creek,path.Choice}:new[]{path.Choice}){
                    var pilot=new BikeMotion(path);
                    int tick=0;
                    while(pilot.S<gate-75&&tick++<83000){
                        BikePilot.Read(pilot,path,false,out float t,out float g,out float b,out float p,false);
                        pilot.Step(dt,t,g,b,p,false);
                    }
                    while(pilot.S<gate&&pilot.Speed>0&&tick++<88000)pilot.Step(dt,0,0,0,0,false);
                    foreach(string mode in new[]{"drift","tap","brake","clear","reverse","rescue"}){
                        if(pilot.Speed!=0)continue;
                        foreach(int sign in new[]{-1,1}){
                            float[] levels=mode=="drift"?new[]{.02f,.04f,.06f,.08f}:mode=="tap"?new[]{.115f,.15f,.18f,.24f,.62f}:new[]{.35f,1f};
                            foreach(float amount in levels){
                                var b=ForkState.Clone(pilot);int i=0;
                                int goal=mode=="tap"?sign:mode=="reverse"?-sign:0;
                                while(i<1200&&b.S<gate){
                                    if(i==13&&mode=="clear")b.Clear();
                                    if(i==13&&mode=="rescue")b.Reset(true);
                                    float t=i<13||mode=="drift"?sign*amount:mode=="reverse"&&i>=36&&i<82?-sign*amount:0;
                                    b.Step(dt,t,0,mode=="brake"&&i>=13&&i<125?1:0,0,false);i++;
                                }
                                int result=b.S<gate?0:b.Wood?1:-1;
                                bool good=result==goal;
                                if(!good)bad++;total++;
                                file.WriteLine($"{lon},{gate},{mode},{amount},{sign},{goal},{i},{result},{good},{b.S:F3},{b.Speed:F3}");
                            }
                        }
                    }
                }
            }
            Console.WriteLine($"Stationary {total} direction, cancel, neutral and brake trials. Unexpected {bad}.");
        }
    }
}
