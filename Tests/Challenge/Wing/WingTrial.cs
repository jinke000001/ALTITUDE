using System;
using System.IO;
using UnityEngine;
namespace Altitude
{
    static class WingTrial
    {
        static void Main(string[] args)
        {
            System.Globalization.CultureInfo.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
            var world=new Highlands{Flight=new FlightSurface(args[0])};
            using var w=File.CreateText(Path.Combine(args[1],"wing.csv"));
            w.WriteLine("advance,keys,branch,mode,ticks,secs,finished,misses,gates,opened,reset,range,reason");
            foreach(bool advance in new[]{false,true})foreach(bool keys in new[]{false,true})
            foreach(string way in advance?new[]{"east","west"}:new[]{"gates","outside"})
            foreach(string mode in new[]{"idle","gas","steer","noPitch","noBrake","noGas","race","restart"}){
                var evidence=new RunEvidence();
                RunEvidence.Keys=keys;RunEvidence.Branch=way;
                AeroSport r=advance?new RidgeWingsuit(new Studio(),world,evidence):new Wingsuit(new Studio(),world,evidence);
                r.Reset(false);r.Timed=true;
                int tick=0,resets=0;
                while(tick<120*155&&!r.Finished){
                    var a=r.Assist();
                    switch(mode){
                        case "idle":case "restart":a=default;break;
                        case "gas":a=new Axes{Gas=1};break;
                        case "steer":a.Pitch=a.Gas=a.Brake=0;break;
                        case "noPitch":a.Pitch=0;break;
                        case "noBrake":a.Brake=0;break;
                        case "noGas":a.Gas=0;break;
                    }
                    a.Keys=keys;
                    r.Step(1/120f,a,tick++);
                    if(r.Failure==null)continue;
                    if(mode!="restart"||resets==4)break;
                    r.Reset(true);resets++;
                }
                string row=$"{advance},{keys},{way},{mode},{tick},{tick/120f:F2},{r.Finished},{r.Misses},{evidence.gates},{evidence.opened},{resets},{r.Metric:F2},{r.Failure??(r.Finished?"landed":"limit")}";
                w.WriteLine(row);
                if(!keys&&way=="gates"||mode=="race")Console.WriteLine(row);
                if(mode=="race"&&!r.Finished)throw new Exception("failed wing track");
                if((mode=="idle"||mode=="gas"||mode=="noGas")&&(r.Finished||evidence.opened>0))throw new Exception("inherited gas");
            }
        }
    }
}
