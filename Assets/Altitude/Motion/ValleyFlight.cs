using UnityEngine;

namespace Altitude
{
    /// Coordinated bank, pitch and power for the Scout. There is no path constraint.
    /// Same force law as Tests/Reuse/Air; explicit velocity also runs outside Unity.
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
            float inc=Mathf.Clamp(pitch,-1,1)*(pitch<0?.693f:.592f)-.57f*(1-trim);
            Climb=Mathf.MoveTowards(Climb,Mathf.Lerp(Climb,inc,1-Mathf.Exp(-dt*4)),dt*.67f);
            Heading+=1.52f*g*Mathf.Tan(Bank)*dt/Mathf.Max(Speed,19);
            float drag=Speed*Speed*(.0028f+.00061f*Mathf.Sin(Bank)*Mathf.Sin(Bank))+.37f;
            Speed=Mathf.Clamp(Speed+(Power*13.81f-drag-g*Mathf.Sin(Climb))*dt,15f,77f);
            float horizontal=Mathf.Cos(Climb)*Speed;
            Velocity=new Vector3(Mathf.Sin(Heading)*horizontal,Mathf.Sin(Climb)*Speed,Mathf.Cos(Heading)*horizontal);
            Position+=Velocity*dt;
        }
    }
}
