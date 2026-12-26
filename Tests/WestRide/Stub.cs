// Only the offline motion + geometry checks use stubs. No rendering or audio calls.
using UnityEngine;
namespace Altitude
{
    public class Studio {
        public bool Night=>false;
        public Transform Root; public Camera Cam;
        public Material matte,metal,cliff,bark;
        public Material Material(string shader,string name)=>null;
        public Material Finish(string label,float smooth=0,float light=0,int kind=0,string texture=null)=>null;
    }
    public class CarModel {public static Transform Import(Studio s,Transform node,string file)=>null;}
    public struct Axes {public float Turn,Pitch,Gas,Brake;public bool Keys,Clear;}
    public class RunEvidence {
        public static string Arg(string name,string fallback="")=>fallback;
        public void Event(string name,string value){}
    }
    public interface IRoadLine { float EchoStart {get;} Vector3 Point(float s,float x,float lift); }
    public class MountainPath { public Vector3 Point(float s,float x,float lift)=>default; }
    public class Highlands { public Valley land; public Canopy trees; public FlightSurface Flight; }
    public class Valley {
        public System.Func<float,float,float> Sample;
        public float Height(float x,float z)=>Sample==null?0:Sample(x,z);
        public WestSlope West;
    }
    public static class StoneLine {public static bool Clearing(float x,float z)=>false;}
    public static class Redbow { public const float Y=65; }
    public class FlightSurface {
        public void Include(Geometry g){}
        public void Tree(Vector3 p,float h){}
    }
#if !REAL_GRAPHICS && !PLANTS
    public class Canopy {
        public void Tree(Vector3 pos,float height,int species,float yaw,float tone,int planes){}
        public void Near(Vector3 pos,float height,int seed,bool gold){}
        public void Underbrush(Vector3 pos,float height,float yaw,int plant,float light){}
        public void Flush(string name,bool shadows=false){}
    }
#endif
#if !REAL_GRAPHICS
    public class Fanions {
        public Fanions(Studio s){}
        public void Build(){}
        public void Flag(Vector3 pos,Vector3 forward,int side,bool blue=false,float height=1.54f){}
    }
#endif
}
