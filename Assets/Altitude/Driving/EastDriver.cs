using System;
using static System.Math;

namespace Altitude
{
    /// QA only. The observation is a speedometer, nearby markers and two possible
    /// signs. React has no access to the route, tyres, track coordinate or exact pose.
    public sealed class EastDriver
    {
        readonly IRoadLine road;
        float pedal;
        bool active;
        public EastDriver(IRoadLine path) {road=path;}

        public readonly struct Card
        {
            public readonly int Kph, Direction, Metres;
            public Card(EastSigns.Sign sign,float s)
            {
                Kph=sign.Kph;
                Direction=sign.Direction;
                Metres=sign.Metres(s);
            }
        }
        public readonly struct Sight
        {
            public readonly float Speed, Aim;
            public readonly Card Near, Next;
            public Sight(float speed,float aim,Card near,Card next)
            {
                Speed=speed;Aim=aim;Near=near;Next=next;
            }
        }
        public Sight Observe(RallyCar car,float preview=.72f)
        {
            float s=car.S;
            var p=road.Point(s,car.Offset);
            float yaw=road.Bearing(s)+car.Heading;
            // Pairs every four metres on the same grid as the old reflectors.
            // Project only the nearby road edges onto the driver's right axis.
            float look=Max(9,Min(30,preview*car.Speed));
            float at=s+look;
            float a=road.EchoStart+4f*(float)Floor((at-road.EchoStart)*.25);
            var f=(road.Point(a,-4.8f)+road.Point(a,4.8f))*.5f;
            var g=(road.Point(a+4,-4.8f)+road.Point(a+4,4.8f))*.5f;
            float t=(at-a)*.25f;
            double dx=f.x+(g.x-f.x)*t-p.x,dz=f.z+(g.z-f.z)*t-p.z;
            float aim=(float)(dx*Cos(yaw)-dz*Sin(yaw));
            if(road.EchoStart==0)s+=EastRoute.Offset;
            Card near=EastSigns.Read(s,out var n)?new Card(n,s):default;
            Card next=EastSigns.Read(s,out var q,1)?new Card(q,s):default;
            return new Sight(car.Speed,aim,near,next);
        }

        static float Target(Card card,float speed,float pace)
        {
            if(card.Kph<=0)return 100;
            float goal=pace*card.Kph/3.6f;
            float distance=Max(0,card.Metres-speed*.24f);
            return (float)Sqrt(goal*goal+11.4f*distance);
        }

        public static void React(Sight observation,out float steer,out float gas,out float brake,
                                 bool digital=false,float pace=1,float band=.65f)
        {
            float x=observation.Aim,v=observation.Speed;
            steer=digital ? (Abs(x)>band?Sign(x):0)
                          : Max(-1,Min(1,x*Max(.22f,.41f-.007f*Max(0,v-10))));
            float speedLimit=Min(35*pace,Min(Target(observation.Near,v,pace),Target(observation.Next,v,pace)));
            float error=speedLimit-v;
            if(digital){
                gas=error>.12f?1:0;
                brake=error<-.62f?1:0;
            }else{
                gas=Max(0,Min(1,.38f+.61f*error));
                brake=Max(0,Min(1,(-error-.63f)*.65f));
            }
        }

        // Only the demonstration pedals have inertia. Never filter player input.
        public void Reset(){pedal=0;active=false;}
        public void Read(RallyCar car,out float steer,out float gas,out float brake)
        {
            React(Observe(car),out steer,out gas,out brake);
            float wanted=gas-brake;
            if(!active || car.Speed<.1f)pedal=wanted;
            else pedal+=Max(-.07f,Min(.055f,(wanted-pedal)*.115f));
            active=true;
            gas=Max(0,pedal);brake=Max(0,-pedal);
        }
    }
}
