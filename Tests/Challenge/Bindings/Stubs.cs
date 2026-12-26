// Compile-only host. The motion assemblies are tested separately, without these adapters.
using UnityEngine;
namespace Altitude
{
    public class Studio {public Transform Root;public Camera Cam;}
    public class Highlands {public Valley land;public FlightSurface Flight;}
    public class Valley {public WestSlope West;}
    public class FlightSurface {public float Height(float x,float z)=>0;}
    public static class CarModel {public static Transform Import(Studio s,Transform parent,string file)=>null;}
    public static class Geometry {public static Transform Node(Transform parent,string name)=>null;}
    public struct Axes {public float Turn,Gas,Brake,Pitch;public bool Keys,Clear;}
    public class RunEvidence {
        public static string Arg(string name,string fallback="")=>fallback;
        public void Event(string name,string note){}
        public void Flight(int tick,int sport,Vector3 p,Vector3 v,float bank,float clearance,int next,int flags){}
    }
}
