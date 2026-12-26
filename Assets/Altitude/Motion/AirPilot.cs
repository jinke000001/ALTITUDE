using UnityEngine;
using static UnityEngine.Mathf;
namespace Altitude
{
    /// Air-course verification. Feeds only the same axes used by players.
    public sealed class AirPilot
    {
        int count;
        float steer,lift,power;
        public void Reset(){count=0;steer=lift=power=0;}
        public void Read(AirTrack t,bool over,bool digital,out float turn,out float pitch,out float gas)
        {
            var v=t.Craft;
            if(count++%(digital?10:1)==0){
                var p=v.Position;
                float travel=v.Speed*(digital?2.6f:2.03f);
                var ahead=AirTrack.Corridor(p.z+travel);
                float heading=Atan2(ahead.x-p.x,travel);
                float err=DeltaAngle(v.Heading*Rad2Deg,heading*Rad2Deg)*Deg2Rad;
                float targetBank=Atan(err*Max(32,v.Speed)*.094f);
                steer=Clamp(targetBank*.94f-v.Bank*.16f,-.81f,.81f);
                var aim=AirTrack.Corridor(p.z+v.Speed*.78f);
                if(over)aim.y+=71*SmoothStep(0,1,InverseLerp(-420,-63,aim.z))*(1-SmoothStep(0,1,InverseLerp(68,497,aim.z)));
                lift=Clamp(Atan2(aim.y-p.y,v.Speed*.74f)*1.85f,-.7f,.86f);
                power=SmoothStep(.76f,.42f,InverseLerp(150,454,p.z))+.38f*SmoothStep(0,1,InverseLerp(463,649,p.z));
                if(digital){
                    float demand=err-v.Bank*.093f;
                    steer=Abs(demand)<.022f?0:Sign(demand);
                    float u=lift-v.Climb*1.26f;
                    lift=Abs(u)<.134f?0:Sign(u);
                    power=p.z>108&&p.z<483?0:1;
                }
            }
            turn=steer; pitch=lift; gas=power;
        }
    }
}
