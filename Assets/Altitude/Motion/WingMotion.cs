// Integrates Mountain Game's unmodified MIT WingsuitPhysics; see the distributed notice.
// Route, checkpoint tests, terrain sweeps, spawning and artwork are owned by the caller.
using UnityEngine;
using static UnityEngine.Mathf;
using Suit=Mountain.WingsuitPhysics;
namespace Altitude
{
    /// Local air motion only. Positive Turn banks right, positive Pitch pulls up.
    /// The caller advances once per 1/120 s and checks swept collisions before the next tick.
    public sealed class WingMotion
    {
        public const float HoldSeconds=.18f, InflationSeconds=1.94f, SpeedLimit=86f;
        public Vector3 Position {get;private set;}
        public Vector3 Velocity {get;private set;}
        public Vector3 Direction {get;private set;}
        public Vector3 Wind {get;private set;}
        public float Speed=>Velocity.magnitude;
        public float Bank=>bank;
        public float Turn {get;private set;}
        public float Pitch {get;private set;}
        public float Brake {get;private set;}
        public float Deploy {get;private set;}
        public float Hold=>Clamp01(held/HoldSeconds);
        public float Elapsed {get;private set;}
        public float Impact {get;private set;}
        public float TouchSpeed {get;private set;}
        public float TouchSink {get;private set;}
        public bool Armed {get;private set;}
        public bool Opening=>pulled&&Deploy<1;
        public bool Canopy=>pulled&&Deploy>=1;
        public bool Landed {get;private set;}
        public bool Crashed {get;private set;}
        public bool Finished=>Landed||Crashed;
        float bank,rate,held,neutral,openTime;
        bool pulled;
        static Vector3 Horizontal(Vector3 v)=>new Vector3(v.x,0,v.z);
        static Vector3 Limit(Vector3 v)
        {
            float length=v.sqrMagnitude;
            if(float.IsNaN(length)||float.IsInfinity(length))return Vector3.zero;
            return length>SpeedLimit*SpeedLimit?v*(SpeedLimit/Sqrt(length)):v;
        }
        static float Axis(float a)=>float.IsNaN(a)||float.IsInfinity(a)?0:Clamp(a,-1,1);
        public void Launch(Vector3 position,Vector3 forward)
        {
            Vector3 flat=Horizontal(forward);
            if(flat.sqrMagnitude<.0001f)flat=new Vector3(0,0,-1);
            Reset(position,flat.normalized*11f+Vector3.up*1.25f);
        }
        public void Reset(Vector3 position,Vector3 velocity)
        {
            Position=position;Velocity=Limit(velocity);Wind=default;
            Direction=Velocity.sqrMagnitude>.0001f?Velocity.normalized:new Vector3(0,0,-1);
            Elapsed=bank=rate=openTime=Deploy=Impact=TouchSpeed=TouchSink=0;
            Landed=Crashed=pulled=false;
            Clear();
        }
        // Wind is sampled by the world at the current location and held until updated.
        public void SetWind(Vector3 wind)
        {
            float q=wind.sqrMagnitude;
            if(float.IsNaN(q)||float.IsInfinity(q)){Wind=default;return;}
            Wind=q>24*24?wind*(24/Sqrt(q)):wind;
        }
        public void Clear()
        {
            Turn=Pitch=Brake=held=neutral=0;
            Armed=false;
        }
        void Handle(float dt,float gas,bool unlocked)
        {
            if(pulled)return;
            if(!unlocked||float.IsNaN(gas)||float.IsInfinity(gas)||gas<0){
                neutral=held=0;Armed=false;return;
            }
            if(!Armed){
                // A brief telemetry gap is not a clean release of an inherited throttle.
                neutral=gas<.10f?neutral+dt:0;
                Armed=neutral>=.025f;
                return;
            }
            held=gas>=(held>0?.45f:.68f)?held+dt:0;
            if(held<HoldSeconds)return;
            pulled=true;Armed=false;
        }
        public void Step(float dt,float turn,float pitch,float gas,float brake,bool unlocked,bool digital=false)
        {
            Impact=0;
            if(Finished||!(dt>0)||float.IsInfinity(dt))return;
            Turn=MoveTowards(Turn,Axis(turn),dt*5.5f);
            Pitch=MoveTowards(Pitch,Axis(pitch),dt*8);
            Brake=MoveTowards(Brake,Max(0,Axis(brake)),dt*5);
            Handle(dt,gas,unlocked);
            if(pulled){
                openTime+=dt;
                Deploy=SmoothStep(0,1,Clamp01(openTime/InflationSeconds));
            }
            float weight=SmoothStep(0,1,InverseLerp(.07f,.96f,Deploy));
            Suit.Roll(ref bank,ref rate,Turn*Lerp(Suit.MostBank,36,weight),dt);
            Vector3 v=Velocity;
            if(weight<1){
                float pull=Max(0,Pitch);
                // This call already integrates gravity. Only the manual axes use reduced gains.
                v=Suit.Step(Velocity,Wind,-Pitch,bank,dt);
                v=Suit.Nose(v,-Pitch,.55f*dt,Wind);
                v=Suit.Brake(v,Max(.12f*pull,.72f*Brake),dt,Wind);
                v=Suit.Turn(v,bank,.30f*dt,Wind,pull);
            }
            if(weight>0){
                // Both branches advance the SAME previous velocity once. Their blend
                // retains one gravity term even while the canopy is partially inflated.
                var canopy=Wind+UnderCanopy(Velocity-Wind,dt);
                v+= (canopy-v)*weight;
            }
            Velocity=Limit(v);
            Position+=Velocity*dt;
            if(Velocity.sqrMagnitude>.0001f)Direction=Velocity.normalized;
            Elapsed+=dt;
        }
        Vector3 UnderCanopy(Vector3 v,float dt)
        {
            var horizontal=Horizontal(v);
            float speed=horizontal.magnitude;
            var forward=speed<.01f?Horizontal(Direction).normalized:horizontal/speed;
            if(forward.sqrMagnitude<.01f)forward=new Vector3(0,0,-1);
            float pull=Max(0,Pitch), dive=Max(0,-Pitch);
            float trim=Max(5.8f,13.4f+3.7f*dive-2.1f*pull-6.15f*Brake);
            float roll=Clamp(bank,-40,40)*Deg2Rad;
            float g=Max(.1f,-Physics.gravity.y);
            float yaw=g*Sin(roll)/Max(.1f,Cos(roll))/Max(6,speed);
            forward=Quaternion.AngleAxis(yaw*Rad2Deg*dt,Vector3.up)*forward;
            // A pendular glide with finite line load. A flare spends existing airspeed
            // for temporary lift; sustained braking raises sink after the flare.
            float surge=Clamp((trim-speed)*1.82f,-25f,4.4f);
            float flare=Clamp01(.88f*Brake+.54f*pull)*InverseLerp(0,5.2f,speed-trim);
            // Pitch trims the glide angle. Pull reduces sink enough to offset the
            // loss of forward speed, while arm braking trades range for a short flare.
            float sink=4.28f+1.9f*dive-1.1f*pull+.42f*Brake+1.9f*Abs(Sin(roll))-2.45f*flare;
            float support=Clamp(g+(-sink-v.y)*2.5f,0,35);
            return forward*Max(0,speed+surge*dt)+Vector3.up*(v.y+(-g+support)*dt);
        }
        public bool Touch(Vector3 contact,Vector3 normal,bool landingZone)
        {
            if(Finished)return Landed;
            var n=normal.normalized;
            TouchSpeed=Speed;
            TouchSink=Max(0,-Vector3.Dot(Velocity,n));
            Landed=landingZone&&Canopy&&n.y>.82f&&Abs(bank)<30&&TouchSink>0&&TouchSink<6.8f
                &&TouchSpeed<16.6f&&Suit.Survivable(Velocity,n);
            Crashed=!Landed;
            Impact=Crashed?Clamp(.2f+TouchSpeed*.034f,.2f,1):0;
            Position=contact;Velocity=Vector3.zero;
            Clear();
            return Landed;
        }
    }
}
