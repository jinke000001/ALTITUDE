using UnityEngine;
using static UnityEngine.Mathf;

namespace Altitude
{
    /// Verification controller. Reads flight state and requests axes, never
    /// writes a craft position or banks the wing directly.
    public sealed class HeadwaterPilot
    {
        readonly AirPilot lake=new AirPilot();
        int count;
        float steer,lift,power;
        public void Reset(){lake.Reset();count=0;steer=lift=power=0;}
        public void Read(HeadwaterTrack t,bool over,bool outer,bool digital,out float turn,out float pitch,out float gas)
        {
            if(!t.Upstream){lake.Read(t.Entry,over,digital,out turn,out pitch,out gas);return;}
            var v=t.Craft;
            if(count++%(digital?12:1)==0){
                bool high=t.Chosen?t.Outer:outer;
                float s=t.Along;
                var p=v.Position;
                float travel=v.Speed*(digital?2.75f:2.4f);
                var q=HeadwaterLine.Centre(s+travel,high);
                float heading=Atan2(q.x-p.x,q.z-p.z);
                float error=DeltaAngle(v.Heading*Rad2Deg,heading*Rad2Deg)*Deg2Rad;
                float bank=Atan(error*Max(32,v.Speed)*.059f);
                steer=Clamp(bank*1.08f-v.Bank*.15f,-.93f,.93f);
                var up=HeadwaterLine.Centre(s+v.Speed*.83f,high);
                lift=Clamp(Atan2(up.y-p.y,v.Speed*.82f)*1.86f,-.74f,.89f);
                power=.82f-.32f*SmoothStep(0,1,InverseLerp(.38f,.82f,Abs(v.Bank)));
                if(digital){
                    float demand=error-v.Bank*.245f;
                    steer=Abs(demand)<.024f?0:Sign(demand);
                    float climb=lift-v.Climb*1.26f;
                    lift=Abs(climb)<.134f?0:Sign(climb);
                    power=Abs(v.Bank)<.68f?1:0;
                }
            }
            turn=steer;pitch=lift;gas=power;
        }
    }
}
