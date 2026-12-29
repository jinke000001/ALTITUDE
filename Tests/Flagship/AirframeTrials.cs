using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Altitude.Tests
{
    // Section heights and wheel axles are from Models/Flagship/Falcon/src/lansun.py.
    // All probes are clear of the bridge. Each shelf isolates one span of the mesh.
    static class AirframeTrials
    {
        public static void Run()
        {
            var route=new AirTrack();
            var craft=route.Craft;
            craft.Reset(new Vector3(0,10,-330),Vector3.forward*48);
            int errors=0;
            void Range(string label,float value,float low,float high)
            {
                bool ok=value>=low&&value<=high;
                Console.WriteLine($"clearance {label} {value:F4} [{low:F3},{high:F3}] {(ok?"ok":"FAIL")}");
                if(!ok)errors++;
            }
            foreach(int dir in new[]{-1,1}){
                float Shoulder(float x,float z)=>dir*x>=3.0f&&dir*x<=5.24f&&Abs(z+330.2f)<.70f?10f:0f;
                craft.Sport=false;
                Range("scout-wing-"+dir,route.Margin(Shoulder),.58f,.87f);
                craft.Sport=true;
                Range("falcon-wing-"+dir,route.Margin(Shoulder),-.26f,-.05f);
                float Ledge(float x,float z)=>Abs(dir*x-1.079f)<.18f&&Abs(z+330.412f)<.26f?8.80f:0f;
                Range("falcon-wheel-"+dir,route.Margin(Ledge),-.15f,-.045f);
                craft.Bank=dir*PI*.5f;
                Range("vertical-"+dir,route.Margin((x,z)=>4.64f),-.14f,-.012f);
                craft.Bank=0;
            }
            craft.Sport=true;
            Range("falcon-gear",route.Margin((x,z)=>8.66f),.005f,.095f);
            Range("falcon-nose",route.Margin((x,z)=>Abs(x)<.19f&&Abs(z+328.632f)<.21f?8.8f:0),-.15f,-.045f);
            Range("falcon-prop",route.Margin((x,z)=>Abs(z+327.754f)<.24f?9.12f:0),-.23f,-.025f);
            craft.Bank=PI;
            Range("falcon-inverted",route.Margin((x,z)=>8.26f),-.14f,-.012f);
            // Extremal supports from the independent FBX scan. The spinning blade
            // samples a circle, so its height depends on pitch and not fuselage bank.
            void Pose(string label, float pitch, float bank, float span, float up, float chord, bool prop=false)
            {
                float a=pitch*Deg2Rad, b=bank*Deg2Rad;
                craft.Reset(new Vector3(0,10,-330),48*new Vector3(0,Sin(a),Cos(a)));
                craft.Bank=b;
                float normal=prop?-up:up*Cos(b)-span*Sin(b);
                float support=10+chord*Sin(a)+normal*Cos(a);
                Range(label,route.Margin((x,z)=>0)-support,-.02f,.02f);
            }
            Pose("prop-dive",-53,136,0,.9828f,2.2489f,true);
            Pose("prop-bank",-40,149,0,.9828f,2.2489f,true);
            Pose("leading-edge",-15,39,5.243f,-.0844f,.0879f);
            Pose("trailing-edge",25,62,5.294f,-.0676f,-.9782f);
            Pose("port-tip",15,276,-5.38f,.0426f,-.853f);
            // The low point of the rotating blade shifts sideways on a cross-slope.
            // Both the flat support and the four cardinal samples clear this bank.
            foreach(int side in new[]{-1,1}){
                float pitch=-39.7f*Deg2Rad, yaw=side*62f*Deg2Rad;
                var aim=new Vector3(Sin(yaw)*Cos(pitch),Sin(pitch),Cos(yaw)*Cos(pitch));
                float Grade(float x,float z)=>.6f*(z+330);
                foreach(float lift in new[]{0f,.2f}){
                    craft.Reset(new Vector3(0,2.61f+lift,-330),aim*48);
                    craft.Bank=side*45f*Deg2Rad;
                    Range($"prop-cross-slope-{side}-{lift}",route.Margin(Grade)-lift,-.115f,-.073f);
                }
            }
            craft.Reset(new Vector3(0,10,-330),Vector3.forward*48);
            craft.Bank=0;
            craft.Sport=false;
            Range("scout-gear",route.Margin((x,z)=>0),8.549f,8.551f);
            if(errors>0)throw new Exception($"{errors} clearance failures");
        }
    }
}
