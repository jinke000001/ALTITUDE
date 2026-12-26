using UnityEngine;
using static UnityEngine.Mathf;
using static Altitude.StoneLine;

namespace Altitude
{
    /// Test input generator only. Direction and pressure axes are the only
    /// output. No player mode calls this controller.
    public sealed class RidgePilot
    {
        readonly WingPilot fall=new WingPilot();
        float turn,pitch,pull,stop,yawCarry,trimCarry,brakeCarry;
        int tick,freeTicks;
        public int WaitBeforePull;
        public bool West;
        public void Reset(RidgeCourse flight)
        {
            fall.Course(flight.Marks[0].Centre,flight.Marks[1].Centre,Gates[2].Centre,Meadow);
            tick=freeTicks=0;turn=pitch=pull=stop=yawCarry=trimCarry=brakeCarry=0;
        }
        static Vector3 Flat(Vector3 v)=>new Vector3(v.x,0,v.z);
        static float Key(float axis,ref float residue)
        {
            residue+=Clamp(axis,-1,1);
            float value=residue>.56f?1:residue<-.56f?-1:0;
            residue-=value;return value;
        }
        public void Read(RidgeCourse flight,bool keys,out float steer,out float trim,out float release,out float brake)
        {
            var suit=flight.Suit;
            if(!flight.Unlocked){
                fall.Read(suit,false,keys,out turn,out pitch,out pull,out stop);
                steer=turn;trim=pitch;release=pull;brake=stop;
                if(keys)tick++;
                return;
            }
            freeTicks++;
            if(!keys||tick++%12==0){
                var p=suit.Position;
                var v=suit.Velocity;
                var aim=flight.Junction?flight.BankPoint(West):flight.Aim;
                int n=flight.Next;
                var post=n+1<flight.Marks.Length?flight.Marks[n+1].Centre:Meadow;
                var delta=aim-p;
                float distance=Flat(delta).magnitude;
                if(!flight.Final){
                    var next=post-aim;
                    delta+=next*(Max(0,24-distance)/Max(1,Flat(next).magnitude));
                }
                var dir=Flat(v).normalized;
                var right=Vector3.Cross(Vector3.up,dir);
                float heading=(float)System.Math.Atan2(Vector3.Dot(delta,right),Vector3.Dot(delta,dir))*Rad2Deg;
                turn=flight.Final&&distance<19?0:Clamp((heading-suit.Bank*.23f)/27,-1,1);
                pull=suit.Armed&&freeTicks>WaitBeforePull?1:0;
                pitch=stop=0;
                if(suit.Canopy){
                    float ratio=Flat(delta).magnitude/Max(1,-delta.y);
                    ratio*=1+.40f*Abs(Sin(suit.Bank*Deg2Rad));
                    pitch=Clamp01((ratio-2.43f)/.8f);
                    stop=Clamp01((3.13f+.31f*pitch-ratio)*.57f);
                    if(flight.Final&&p.y-Meadow.y<7){stop=1;pitch=0;}
                }
                if(keys){
                    turn=Key(turn,ref yawCarry);
                    pitch=Key(pitch,ref trimCarry);
                    stop=Key(stop,ref brakeCarry);
                }
            }
            steer=turn;trim=pitch;release=pull;brake=stop;
        }
    }
}
