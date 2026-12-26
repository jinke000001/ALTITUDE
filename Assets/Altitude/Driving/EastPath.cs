using System;
using UnityEngine;

namespace Altitude
{
    /// Sample from the bottom up to preserve the original bridge and the existing join.
    /// Input s uses EastRoute chainage throughout. No origin shift in the old section.
    public sealed class EastPath:IRoadLine
    {
        public bool Lab=>false;
        public float EchoStart=>EastRoute.Offset;
        const int Rate=4,Lead=160,Last=((int)EastRoute.Prefix+Lead)*Rate;
        readonly MountainPath old;
        readonly Vector3[] points=new Vector3[Last+1];
        readonly float[] bearings=new float[Last+1];
        public EastPath(MountainPath shortRoad)
        {
            old=shortRoad;
            var a=points[Last]=old.Point(EastRoute.Join);
            double x=a.x,y=a.y,z=a.z,yaw=bearings[Last]=old.Bearing(EastRoute.Join);
            for(int i=Last-1;i>=0;i--){
                float mid=(i+.5f)/Rate-Lead;
                double bend=EastRoute.Curvature(mid)/Rate;
                x-=Math.Sin(yaw-.5*bend)/Rate;
                y-=EastRoute.Grade(mid)/Rate;
                z-=Math.Cos(yaw-.5*bend)/Rate;
                yaw-=bend;
                points[i]=new Vector3((float)x,(float)y,(float)z);
                bearings[i]=(float)yaw;
            }
        }
        public float Curvature(float s)=>EastRoute.Curvature(s);
        public float Grade(float s)=>EastRoute.Grade(s);
        public float Bank(float s)=>EastRoute.Bank(s);
        static int Index(float s,out float t)
        {
            float d=Math.Max(0,(s+Lead)*Rate);
            int i=Math.Min((int)d,Last-1);t=d-i;return i;
        }
        public float Bearing(float s)
        {
            if(s>=EastRoute.Prefix)return old.Bearing(s-EastRoute.Offset);
            int i=Index(s,out float u);
            return Mathf.LerpUnclamped(bearings[i],bearings[i+1],u);
        }
        public Vector3 Point(float s,float x=0,float h=0)
        {
            if(s>=EastRoute.Prefix)return old.Point(s-EastRoute.Offset,x,h);
            int i=Index(s,out float u);
            var p=Vector3.LerpUnclamped(points[i],points[i+1],u);
            if(x!=0){
                float yaw=Bearing(s);
                p.x+=Mathf.Cos(yaw)*x;
                p.z-=Mathf.Sin(yaw)*x;
                p.y-=Bank(s)*x;
            }
            p.y+=h;
            return p;
        }
        public Quaternion Rotation(float s)
        {
            if(s>=EastRoute.Prefix)return old.Rotation(s-EastRoute.Offset);
            return Quaternion.Euler(-Mathf.Atan(Grade(s))*Mathf.Rad2Deg,Bearing(s)*Mathf.Rad2Deg,-Bank(s)*Mathf.Rad2Deg);
        }
    }
}
