// Managed-only runtime fixtures. Neither these nor Probe.cs enter Assets.
using UnityEngine;
namespace Altitude {
    public sealed class Highlands {public FlightSurface Flight;}
    public struct Axes {public float Turn,Pitch,Gas,Brake;public bool Keys,Clear;}
    public sealed class Studio {
#if REAL
        public Transform Root;
        public Camera Cam;
#endif
    }
    public sealed class RunEvidence {
        public static bool Keys;
        public static string Branch;
        public static string Arg(string name,string fallback="")=>name=="-altKeys"?(Keys?"1":"0"):name=="-altBranch"?Branch:fallback;
        public int gates,opened,pulled,flags,warps,races;
        public float room,sink,peak;
        public Vector3 pos,velocity;
        public void Event(string label,string value){
            if(label=="wing-gate")gates++;
            if(label=="wing-open")opened++;
            if(label=="wing-pull")pulled++;
            if(label=="wing-fault")races++;
        }
        public void Flight(int tick,int sport,Vector3 p,Vector3 v,float bank,float clearance,int next,int bits){
            pos=p;velocity=v;room=clearance;flags=bits;peak=Mathf.Max(v.magnitude,peak);if((bits&1)>0)warps++;
        }
    }
#if REAL
    public static class Geometry {
        public static Transform Node(Transform parent,string name)=>null;
    }
    public static class CarModel {
        public static Transform Import(Studio s,Transform parent,string file)=>null;
    }
#else
    public sealed class WingView {
        public WingView(Studio s,object actor){}
        public void Reset(){}
        public void Render(WingMotion suit,float dt,bool snap,float menu,float after,bool active,out Vector3 eye,out Vector3 target,out float fov,out float roll)
        {eye=target=default;fov=roll=0;}
    }
    public sealed class FieldAudio {
        public FieldAudio(object anchor,string name,bool loop=true){}
        public void Level(float level,float pitch,float dt,float response=12){}
        public void Play(float amp,float pitch=1){}
    }
#endif
}
