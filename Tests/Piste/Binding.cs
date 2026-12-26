// Compile-time surface for the parent assembly, never compiled inside Unity.
using UnityEngine;

namespace Altitude
{
    public class Studio {
        public Material Finish(string name,float gloss,float glow,int type,string tex,float detail)=>null;
        public Material Material(string shader,string label)=>null;
        public Light Sun;
        public Transform Root;
        public Camera Cam;
        public Material matte,snow,glass,metal,wood,granite,cliff,paint,sign;
    }
    public class MountainPath { public Vector3 Point(float s,float x,float y)=>default; }
    public class Highlands { public Valley land; }
    public class Valley {
        public SnowBowl Snow;
        public float Height(float x,float z)=>0;
    }
    public class CarModel {
        public static Transform Import(Studio s,Transform node,string file)=>null;
    }
    public struct Axes {public float Turn,Pitch,Gas,Brake;public bool Keys,Clear;}
    public class RunEvidence {
        public static string Arg(string name,string fallback="")=>fallback;
        public void Event(string name,string data){}
    }
}
