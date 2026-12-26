using UnityEngine;
using static UnityEngine.Mathf;
using Suit=Mountain.WingsuitPhysics;

namespace Altitude
{
    /// Test-only pilot. Reads the measured state and emits the same four axes as a player.
    public sealed class WingPilot
    {
        Vector3 first=new Vector3(212,450,704);
        Vector3 second=new Vector3(97,329,388);
        Vector3 span=new Vector3(-20,185,0);
        Vector3 pad=new Vector3(-270,65,-165);
        float steer,pull,gas,brake,yawCarry,pitchCarry,brakeCarry;
        int tick;
        public void Course(Vector3 gateOne,Vector3 gateTwo,Vector3 bridge,Vector3 meadow)
        {
            first=gateOne;second=gateTwo;span=bridge;pad=meadow;
            Reset();
        }
        public void Reset()
        {
            tick=0;steer=pull=gas=brake=yawCarry=pitchCarry=brakeCarry=0;
        }
        static Vector3 Flat(Vector3 v)=>new Vector3(v.x,0,v.z);
        static float Degrees(float y,float x)=>(float)System.Math.Atan2(y,x)*Rad2Deg;
        static float Key(float axis,ref float carry)
        {
            carry+=Clamp(axis,-1,1);
            float result=carry>.56f?1:carry<-.56f?-1:0;
            carry-=result;
            return result;
        }
        public void Read(WingMotion motion,bool unlocked,bool digital,
                         out float turn,out float pitch,out float release,out float stop)
        {
            if(!digital||tick++%12==0){
                var p=motion.Position;
                var v=motion.Velocity;
                var dir=Flat(v).normalized;
                var right=Vector3.Cross(Vector3.up,dir);
                bool a=p.z>first.z,b=p.z>second.z,c=p.z>span.z;
                var target=a?first:b?second:c?span:pad;
                var next=a?second:b?span:c?pad:pad;
                var post=next-target;
                float lead=c&&!b?112:66;
                var delta=target-p;
                if(c)delta+=post*(Max(0,lead-(p.z-target.z))/Max(1,Flat(post).magnitude));
                float curl=Degrees(Vector3.Dot(delta,right),Vector3.Dot(delta,dir));
                float aim=Degrees(delta.y,Flat(delta).magnitude);
                float speed=Max(5,motion.Speed);
                float current=Degrees(v.y,Flat(v).magnitude);
                float aspect=Cos(Clamp(motion.Bank,-78,78)*.72f*Deg2Rad);
                float drift=(Suit.Air*speed*speed*Suit.LiftCruise*aspect-9.81f*Cos(current*Deg2Rad))*Rad2Deg/speed;
                float authority=.55f*Min(85,48/speed*Rad2Deg)*InverseLerp(6,24,speed)+Suit.Air*speed*.4f*aspect*Rad2Deg;
                steer=Clamp((curl-.18f*motion.Bank)/33,-1,1);
                pull=speed<25&&motion.Elapsed<3.6f?0:Clamp(((aim-current)*1.54f-drift)/Max(12,authority),-1,1);
                float height=p.y-pad.y;
                float range=Flat(pad-p).magnitude;
                gas=unlocked&&motion.Armed&&p.z<=span.z&&range<390?1:0;
                brake=0;
                if(motion.Canopy||motion.Opening){
                    steer=range<28?0:Clamp((curl-.22f*motion.Bank)/27,-1,1);
                    pull=0;
                    float ratio=range/Max(1,height);
                    brake=motion.Canopy?Clamp01((3.06f-ratio)*.65f):0;
                    if(height<7)brake=1;
                }
                if(digital){
                    steer=Key(steer,ref yawCarry);
                    pull=Key(pull,ref pitchCarry);
                    brake=Key(brake,ref brakeCarry);
                }
            }
            turn=steer;pitch=pull;release=gas;stop=brake;
        }
    }
}
