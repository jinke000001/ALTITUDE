using static UnityEngine.Mathf;
using static Altitude.WestSlope;
namespace Altitude
{
    /// Input-only test rider. Never used to process local or phone commands.
    public static class BikePilot
    {
        public static void Read(BikeMotion bike,WestSlope path,bool boards,out float turn,out float press,out float brake,out float pitch,bool keys=false)
            =>Read(bike,bike.Route,boards,out turn,out press,out brake,out pitch,keys);
        public static void Read(BikeMotion bike,WestRide path,bool boards,out float turn,out float press,out float brake,out float pitch,bool keys=false)
        {
            float s=bike.S, v=bike.Speed;
            float k=path.Line.Curvature(s+v*.22f,4f);
            float line=Clamp(k*27,-1.02f,1.02f);
            float target=line;
            if(path.Ramp(s)>=-21&&path.Ramp(s)<0)target=Window(path.Ramp(s),-20,-7,2,5)*(boards?1.77f:-.91f);
            if(path.Ramp(s)>=0&&path.Ramp(s)<94)target=0;
            float error=target-(bike.Offset-bike.Side(s));
            float torque=Clamp(.44f*error-.32f*bike.SideSpeed+k*v*v*.037f,-1,1);
            turn=keys?(Abs(torque)<.125f?0:Sign(torque)):torque;
            float lip=path.ToLip(s);
            press=lip>1.7f&&lip<15.6f?1:0;
            brake=v>18f&&Abs(k)>.033f?1:0;
            pitch=!keys&&bike.Air>.52f?Clamp(bike.Angle*.022f,-.45f,.45f):0;
        }
    }
}
