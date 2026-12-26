using UnityEngine;

namespace Altitude
{
    public interface IRoadLine
    {
        bool Lab{get;}
        float EchoStart{get;}
        float Curvature(float s);
        float Grade(float s);
        float Bank(float s);
        Vector3 Point(float s,float x=0,float h=0);
        float Bearing(float s);
        Quaternion Rotation(float s);
    }

    /// Sampled at quarter-metre intervals. Bridges, tyres and cameras use exactly the same surface.
    public sealed class MountainPath:IRoadLine
    {
        public const float Deck=66;
        public const float Half=EchoRoute.Width;
        const int Rate=4;
        const int Lead=160;
        const int Count=(2100+Lead)*Rate+1;
        readonly Vector3[] points=new Vector3[Count];
        readonly float[] bearings=new float[Count], camber=new float[Count];
        public bool Lab {get;}
        public float EchoStart=>0;
        public MountainPath(bool lab=false)
        {
            Lab=lab;
            float yaw=lab?0:EchoRoute.InitialYaw;
            for(int i=0;i<Count;i++)
            {
                float s=i/(float)Rate-Lead;
                if(i!=0)
                {
                    float turn=Curvature(s-.5f/Rate)/Rate;
                    float mid=yaw+turn*.5f;
                    points[i]=points[i-1]+new Vector3(Mathf.Sin(mid),Grade(s-.5f/Rate),Mathf.Cos(mid))/Rate;
                    yaw+=turn;
                }
                bearings[i]=yaw;
                camber[i]=Bank(s);
            }
            var anchor=lab?points[Lead*Rate]:points[(Lead+(int)EchoRoute.BridgeStart)*Rate];
            var shift=(lab?Vector3.zero:new Vector3(148,Deck,0))-anchor;
            for(int i=0;i<Count;i++) points[i]+=shift;
        }
        public float Curvature(float s)=>Lab ? EchoRoute.Curvature(s-95):EchoRoute.Curvature(s);
        public float Grade(float s)=>Lab ? -.034f+.03f*Mathf.Cos(s*.043f):EchoRoute.Grade(s);
        public float Bank(float s)=>Lab ? 0:EchoRoute.Bank(s);
        static int Index(float s,out float t)
        {
            var f=Mathf.Clamp((s+Lead)*Rate,0,Count-1.001f);
            int n=Mathf.Min((int)f,Count-2);
            t=f-n;
            return n;
        }
        public Vector3 Point(float s,float x=0,float h=0)
        {
            int i=Index(s,out var t);
            Vector3 p=Vector3.LerpUnclamped(points[i],points[i+1],t);
            if(x!=0){
                float yaw=Mathf.LerpUnclamped(bearings[i],bearings[i+1],t);
                p.x+=Mathf.Cos(yaw)*x;
                p.z-=Mathf.Sin(yaw)*x;
                p.y-=Mathf.LerpUnclamped(camber[i],camber[i+1],t)*x;
            }
            p.y+=h;
            return p;
        }
        public float Bearing(float s)
        {
            int i=Index(s,out var t);
            return Mathf.LerpUnclamped(bearings[i],bearings[i+1],t);
        }
        public Quaternion Rotation(float s)
        {
            return Quaternion.Euler(-Mathf.Atan(Grade(s))*Mathf.Rad2Deg,Bearing(s)*Mathf.Rad2Deg,-Bank(s)*Mathf.Rad2Deg);
        }
    }
}
