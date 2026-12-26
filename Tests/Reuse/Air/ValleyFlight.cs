using UnityEngine;

namespace Altitude
{
    /// Baseline for the low-level leg of Reverse Flow. No path/bridge/terrain lookup.
    public sealed class ValleyFlight
    {
        public Vector3 Position,Velocity;
        public float Bank,Climb,Heading,Power=.5f,Speed;
        public void Reset(Vector3 position,Vector3 velocity)
        {
            Position=position;Velocity=velocity;
            Heading=Mathf.Atan2(velocity.x,velocity.z);
            Climb=Mathf.Asin(velocity.normalized.y);
            Bank=0;Speed=velocity.magnitude;Power=.5f;
        }
        public void Step(float dt,float pitch,float roll,float throttle,float brake)
        {
            float g=9.81f;
            Power=Mathf.MoveTowards(Power,Mathf.Clamp01(.5f+.5f*throttle-.5f*brake),dt*.65f);
            float target=Mathf.Clamp(roll,-1,1)*1.08f;
            Bank=Mathf.MoveTowards(Bank,Mathf.Lerp(Bank,target,1-Mathf.Exp(-dt*5.7f)),dt*2.2f);
            float trim=Mathf.Clamp01((Speed-18)/17);
            float inc=pitch*(pitch<0?.693f:.592f)-.57f*(1-trim);
            Climb=Mathf.MoveTowards(Climb,Mathf.Lerp(Climb,inc,1-Mathf.Exp(-dt*4)),dt*.67f);
            Heading+=1.52f*g*Mathf.Tan(Bank)*dt/Mathf.Max(Speed,19);
            float drag=Speed*Speed*(.0028f+.00061f*Mathf.Sin(Bank)*Mathf.Sin(Bank))+.37f;
            Speed=Mathf.Clamp(Speed+(Power*13.81f-drag-g*Mathf.Sin(Climb))*dt,15f,77f);
            Velocity=Quaternion.Euler(-Climb*Mathf.Rad2Deg,Heading*Mathf.Rad2Deg,0)*Vector3.forward*Speed;
            Position+=Velocity*dt;
        }
    }
}
