using UnityEngine;
using static UnityEngine.Mathf;
namespace Altitude
{
    public static class StoneLine
    {
        public static readonly Vector3 Leap=new Vector3(542,690,1170);
        public static readonly Vector3 Meadow=new Vector3(-270,65,-165);
        public static readonly SkyGate[] Gates={
            new SkyGate(new Vector3(212,450,704),new Vector3(-.44f,0,-.898f),39,400,498),
            new SkyGate(new Vector3(97,329,388),new Vector3(-.267f,0,-.964f),39,279,377),
            new SkyGate(new Vector3(-20,185,0),Vector3.back,70,123,248)
        };
        public const float LandingRadius=42;
        public static Vector3 Runout=>Vector3.ProjectOnPlane(Gates[0].Centre-Leap,Vector3.up).normalized;
        public static float Range(float x,float z)
        {
            float a=x-Meadow.x,b=z-Meadow.z;
            return Sqrt(a*a+b*b);
        }
        public static bool Clearing(float x,float z)
        {
            if(x> -132||x< -341||z< -239||z> -60)return false;
            return Range(x,z)<58||x>Meadow.x&&Abs(z-Meadow.z-.62f*(x-Meadow.x))<32;
        }
        public static void Restore(WingMotion suit,int passed)
        {
            // Fixed, validated departure poses keep the exterior detour and a
            // marginal pass from creating unrecoverable, low-altitude saves.
            switch(passed){
                case 1:suit.Reset(Gates[0].Centre,new Vector3(-17,-15,-42));break;
                case 2:suit.Reset(Gates[1].Centre,new Vector3(-14,-17,-46));break;
                case 3:suit.Reset(new Vector3(-46,177,0),new Vector3(-33,-16,-36));break;
                default:suit.Launch(Leap,Gates[0].Centre-Leap);break;
            }
        }
    }
}
