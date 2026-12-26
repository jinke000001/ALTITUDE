// Offline test substitute only. Do not put in Unity.
using System;
using N=System.Numerics;
namespace UnityEngine {
    public static class Mathf {
        public static int Min(int a,int b)=>Math.Min(a,b);
        public static int Max(int a,int b)=>Math.Max(a,b);
        public static int Clamp(int v,int a,int b)=>Math.Clamp(v,a,b);
        public const float PI=MathF.PI,Deg2Rad=PI/180,Rad2Deg=180/PI;
        public static float Clamp(float v,float a,float b)=>Math.Clamp(v,a,b);
        public static float Clamp01(float v)=>Clamp(v,0,1);
        public static float Max(float a,float b)=>MathF.Max(a,b);
        public static float Min(float a,float b)=>MathF.Min(a,b);
        public static float Abs(float x)=>MathF.Abs(x);
        public static float Sign(float x)=>x<0?-1:1;
        public static float Sin(float x)=>MathF.Sin(x);
        public static float Cos(float x)=>MathF.Cos(x);
        public static float Atan(float x)=>MathF.Atan(x);
        public static float Atan2(float y,float x)=>MathF.Atan2(y,x);
        public static float Sqrt(float x)=>MathF.Sqrt(x);
        public static float Exp(float x)=>MathF.Exp(x);
        public static float Lerp(float a,float b,float t)=>LerpUnclamped(a,b,Clamp01(t));
        public static float LerpUnclamped(float a,float b,float t)=>a+(b-a)*t;
        public static float InverseLerp(float a,float b,float v)=>a==b?0:Clamp01((v-a)/(b-a));
        public static float LerpAngle(float a,float b,float t)=>a+((b-a+900)%360-180)*Clamp01(t);
        public static float SmoothStep(float a,float b,float v){
            v=Clamp01(v);return LerpUnclamped(a,b,v*v*(3-2*v));
        }
    }
    public struct Vector3(float x,float y,float z){
        public float x=x,y=y,z=z;
        public readonly N.Vector3 v=>new(x,y,z);
        public static Vector3 LerpUnclamped(Vector3 a,Vector3 b,float t)=>a+(b-a)*t;
        public static Vector3 Lerp(Vector3 a,Vector3 b,float t)=>LerpUnclamped(a,b,Mathf.Clamp01(t));
        static Vector3 V(N.Vector3 p)=>new(p.X,p.Y,p.Z);
        public static Vector3 one=>new(1,1,1);
        public static Vector3 down=>new(0,-1,0);
        public static Vector3 up=>new(0,1,0);
        public static Vector3 right=>new(1,0,0);
        public static Vector3 forward=>new(0,0,1);
        public readonly float magnitude=>v.Length();
        public readonly float sqrMagnitude=>v.LengthSquared();
        public readonly Vector3 normalized=>V(N.Vector3.Normalize(v));
        public static Vector3 operator +(Vector3 a,Vector3 b)=>V(a.v+b.v);
        public static Vector3 operator -(Vector3 a,Vector3 b)=>V(a.v-b.v);
        public static Vector3 operator *(Vector3 a,float f)=>V(a.v*f);
        public static float Dot(Vector3 a,Vector3 b)=>N.Vector3.Dot(a.v,b.v);
        public static Vector3 Cross(Vector3 a,Vector3 b)=>V(N.Vector3.Cross(a.v,b.v));
        public static Vector3 ProjectOnPlane(Vector3 d,Vector3 n)=>d-n*(Dot(d,n)/n.sqrMagnitude);
    }
    public readonly struct Quaternion(N.Quaternion q){
        public readonly N.Quaternion q=q;
        public static Quaternion Inverse(Quaternion r)=>new(N.Quaternion.Inverse(r.q));
        public static Quaternion operator *(Quaternion a,Quaternion b)=>new(a.q*b.q);
        public static Vector3 operator *(Quaternion r,Vector3 p){
            var v=N.Vector3.Transform(p.v,r.q);return new(v.X,v.Y,v.Z);
        }
        public static Quaternion AngleAxis(float angle,Vector3 axis)=>new(N.Quaternion.CreateFromAxisAngle(axis.normalized.v,angle*Mathf.Deg2Rad));
        public static Quaternion Euler(float x,float y,float z)=>new(N.Quaternion.CreateFromYawPitchRoll(y*Mathf.Deg2Rad,x*Mathf.Deg2Rad,z*Mathf.Deg2Rad));
        public static Quaternion FromToRotation(Vector3 a,Vector3 b){
            var v=Vector3.Cross(a,b);
            return new(N.Quaternion.Normalize(new N.Quaternion(v.v,a.magnitude*b.magnitude+Vector3.Dot(a,b))));
        }
        public static Quaternion LookRotation(Vector3 forward,Vector3 up){
            var z=forward.normalized;
            var x=Vector3.Cross(up,z).normalized;
            var y=Vector3.Cross(z,x);
            return new(N.Quaternion.CreateFromRotationMatrix(new N.Matrix4x4(x.x,x.y,x.z,0,y.x,y.y,y.z,0,z.x,z.y,z.z,0,0,0,0,1)));
        }
    }
    public sealed partial class Transform(Transform parent=null){
        public Vector3 right=>rotation*Vector3.right;
        public Vector3 up=>rotation*Vector3.up;
        Vector3 offset;
        Quaternion rot=new(N.Quaternion.Identity);
        public Vector3 position {
            get=>parent==null?offset:parent.TransformPoint(offset);
            set=>offset=parent==null?value:parent.InverseTransformPoint(value);
        }
        public Quaternion rotation {
            get=>parent==null?rot:parent.rotation*rot;
            set=>rot=parent==null?value:Quaternion.Inverse(parent.rotation)*value;
        }
        public Vector3 TransformPoint(Vector3 p)=>position+rotation*p;
        public Vector3 InverseTransformPoint(Vector3 p)=>Quaternion.Inverse(rotation)*(p-position);
        public void SetPositionAndRotation(Vector3 p,Quaternion r){position=p;rotation=r;}
    }
}
