using UnityEngine;

namespace Altitude
{
    /// Coordinated bank, pitch and power for the Scout. There is no path constraint.
    /// Same force law as Tests/Reuse/Air; explicit velocity also runs outside Unity.
    public sealed class ValleyFlight
    {
        const float MinRollSpeed=34f;
        const float MaxRollClimb=.44f;
        const float RollMinDuration=1.32f;
        const float RollMaxDuration=1.62f;
        const float RollCooldownDuration=.9f;

        public Vector3 Position,Velocity;
        public float Bank,Climb,Heading,Power=.5f,Speed;
        public bool Sport {get;set;}
        public float RollDegrees {get;private set;}
        public bool Rolling {get;private set;}
        public int Rolls {get;private set;}
        public float RollProgress {get;private set;}

        int rollDir;
        float rollElapsed,rollDuration,rollCooldown;

        public void Reset(Vector3 position,Vector3 velocity)
        {
            Position=position;Velocity=velocity;
            Heading=Mathf.Atan2(velocity.x,velocity.z);
            Climb=Mathf.Asin(velocity.normalized.y);
            Bank=0;Speed=velocity.magnitude;Power=.5f;
            RollDegrees=0;Rolling=false;Rolls=0;RollProgress=0;
            rollDir=0;rollElapsed=0;rollDuration=0;rollCooldown=0;
        }
        public bool TryRoll(int sign)
        {
            if(sign==0||Rolling||rollCooldown>0f||!(Speed>=MinRollSpeed)||!(Mathf.Abs(Climb)<=MaxRollClimb))
                return false;
            rollDir=sign>0?1:-1;
            rollElapsed=0f;
            rollDuration=Mathf.Lerp(Sport?1.48f:RollMaxDuration,Sport?1.26f:RollMinDuration,Mathf.InverseLerp(MinRollSpeed,68f,Speed));
            Rolling=true;
            RollProgress=0f;
            RollDegrees=0f;
            return true;
        }
        static float SmoothRoll(float u)=>u*u*u*(u*(u*6f-15f)+10f);
        public void Step(float dt,float pitch,float roll,float throttle,float brake)
        {
            float g=9.81f;
            bool s=Sport;
            float powerRate=s?.82f:.65f,maxBank=s?1.15f:1.08f,bankExp=s?6.9f:5.7f,bankRate=s?2.7f:2.2f;
            float trimMin=s?21f:18f,stallDrop=s?.63f:.57f,climbExp=s?4.9f:4f,climbRate=s?.78f:.67f;
            float baseCd=s?.00285f:.0028f,bankCd=s?.00095f:.00061f,thrust=s?14.55f:13.81f;
            Power=Mathf.MoveTowards(Power,Mathf.Clamp01(.5f+.5f*throttle-.5f*brake),dt*powerRate);
            if(rollDir==0){
                if(rollCooldown>0f&&dt>0f)rollCooldown=Mathf.Max(0f,rollCooldown-dt);
                float target=Mathf.Clamp(roll,-1,1)*maxBank;
                Bank=Mathf.MoveTowards(Bank,Mathf.Lerp(Bank,target,1-Mathf.Exp(-dt*bankExp)),dt*bankRate);
                float trim=Mathf.Clamp01((Speed-trimMin)/17f);
                float inc=Mathf.Clamp(pitch,-1,1)*(pitch<0?.693f:.592f)-stallDrop*(1-trim);
                Climb=Mathf.MoveTowards(Climb,Mathf.Lerp(Climb,inc,1-Mathf.Exp(-dt*climbExp)),dt*climbRate);
                Heading+=1.52f*g*Mathf.Tan(Bank)*dt/Mathf.Max(Speed,19);
                float drag=Speed*Speed*(baseCd+bankCd*Mathf.Sin(Bank)*Mathf.Sin(Bank))+.37f;
                Speed=Mathf.Clamp(Speed+(Power*thrust-drag-g*Mathf.Sin(Climb))*dt,15f,77f);
            }else{
                float stepDt=Mathf.Max(0f,dt);
                float uMid=Mathf.Clamp01((rollElapsed+stepDt*.5f)/rollDuration);
                float sMid=SmoothRoll(uMid);
                float rollRad=rollDir*(Mathf.PI*2f)*sMid;
                float liftLoss=.5f*(1f-Mathf.Cos(rollRad));
                float oneMinusU=1f-uMid;
                float rateNorm=16f*uMid*uMid*oneMinusU*oneMinusU;

                float bankAuthority=Mathf.Lerp(1f,.55f,rateNorm);
                float target=Mathf.Clamp(roll,-1f,1f)*maxBank*bankAuthority;
                Bank=Mathf.MoveTowards(Bank,Mathf.Lerp(Bank,target,1f-Mathf.Exp(-dt*bankExp*bankAuthority)),dt*bankRate*bankAuthority);

                float trim=Mathf.Clamp01((Speed-trimMin)/17f);
                float pitchScale=Mathf.Lerp(1f,.5f,liftLoss);
                float climbFollow=Mathf.Lerp(1f,.3f,liftLoss);
                float pitchCmd=Mathf.Clamp(pitch,-1f,1f)*pitchScale;
                float inc=pitchCmd*(pitchCmd<0f?.693f:.592f)-stallDrop*(1f-trim);
                Climb=Mathf.MoveTowards(Climb,Mathf.Lerp(Climb,inc,1f-Mathf.Exp(-dt*climbExp*climbFollow)),dt*climbRate*climbFollow);
                float sinkRate=.95f*g*liftLoss*Mathf.Cos(Climb)/Mathf.Max(Speed,19f);
                Climb=Mathf.Clamp(Climb-sinkRate*stepDt,-1.05f,.75f);

                float turnScale=Mathf.Lerp(1f,.45f,liftLoss);
                Heading+=1.52f*g*Mathf.Tan(Bank)*turnScale*dt/Mathf.Max(Speed,19f);

                float sinBank=Mathf.Sin(Bank);
                float extraCd=.00145f*rateNorm+.00085f*liftLoss;
                float drag=Speed*Speed*(baseCd+bankCd*sinBank*sinBank+extraCd)+.37f+.65f*rateNorm;
                Speed=Mathf.Clamp(Speed+(Power*thrust-drag-g*Mathf.Sin(Climb))*dt,15f,77f);

                rollElapsed+=stepDt;
                if(rollElapsed>=rollDuration){
                    Rolls++;
                    rollDir=0;
                    rollElapsed=0f;
                    rollDuration=0f;
                    Rolling=false;
                    RollProgress=0f;
                    RollDegrees=0f;
                    rollCooldown=s?.72f:RollCooldownDuration;
                }else{
                    float u=rollElapsed/rollDuration;
                    RollProgress=u;
                    RollDegrees=rollDir*360f*SmoothRoll(u);
                }
            }
            float horizontal=Mathf.Cos(Climb)*Speed;
            Velocity=new Vector3(Mathf.Sin(Heading)*horizontal,Mathf.Sin(Climb)*Speed,Mathf.Cos(Heading)*horizontal);
            Position+=Velocity*dt;
        }
    }
}
