// Only the float/vector operations needed for the five audited pure-math files.
// Never compile this shim into Unity or the game. It has no engine bindings.
using System;

namespace Mountain {
    public enum ClothingFit { Tight, Regular, Baggy }
    public static class SkyState {
        public static float WrapHour(float h) => h-24f*MathF.Floor(h/24f);
    }
}
namespace UnityEngine {
    public static class Physics {
        public static Vector3 gravity => new Vector3(0,-9.81f,0);
    }
    public static class Mathf {
        public const float PI=MathF.PI, Deg2Rad=PI/180f, Rad2Deg=180f/PI;
        public static float Clamp(float v,float a,float b)=>Math.Clamp(v,a,b);
        public static float Clamp01(float t)=>Clamp(t,0,1);
        public static float Lerp(float a,float b,float t)=>a+(b-a)*Clamp01(t);
        public static float InverseLerp(float a,float b,float x)=>a==b?0:Clamp01((x-a)/(b-a));
        public static float SmoothStep(float a,float b,float t) {
            t=Clamp01(t); return Lerp(a,b,t*t*(3-2*t));
        }
        public static float MoveTowards(float current,float target,float delta) =>
            Abs(target-current)<=delta?target:current+MathF.Sign(target-current)*delta;
        public static float Min(float a,float b)=>MathF.Min(a,b);
        public static float Max(float a,float b)=>MathF.Max(a,b);
        public static float Cos(float v)=>MathF.Cos(v);
        public static float Sin(float v)=>MathF.Sin(v);
        public static float Asin(float v)=>MathF.Asin(v);
        public static float Atan(float v)=>MathF.Atan(v);
        public static float Abs(float v)=>MathF.Abs(v);
        public static float Sqrt(float v)=>MathF.Sqrt(v);
        public static float Pow(float a,float b)=>MathF.Pow(a,b);
    }
    public struct Vector2(float x,float y) {
        public float x=x,y=y;
        public readonly float magnitude=>MathF.Sqrt(x*x+y*y);
        public static Vector2 operator -(Vector2 a,Vector2 b)=>new(a.x-b.x,a.y-b.y);
    }
    public struct Vector3(float x,float y,float z) {
        public float x=x,y=y,z=z;
        public static Vector3 up=>new(0,1,0);
        public static Vector3 right=>new(1,0,0);
        public static Vector3 zero=>default;
        public readonly float sqrMagnitude=>x*x+y*y+z*z;
        public readonly float magnitude=>MathF.Sqrt(sqrMagnitude);
        public readonly Vector3 normalized=>magnitude>1e-5f?this/magnitude:default;
        public void Normalize()=>this=normalized;
        public static Vector3 operator +(Vector3 a,Vector3 b)=>new(a.x+b.x,a.y+b.y,a.z+b.z);
        public static Vector3 operator -(Vector3 a,Vector3 b)=>new(a.x-b.x,a.y-b.y,a.z-b.z);
        public static Vector3 operator *(Vector3 a,float b)=>new(a.x*b,a.y*b,a.z*b);
        public static Vector3 operator /(Vector3 a,float b)=>new(a.x/b,a.y/b,a.z/b);
        public static float Dot(Vector3 a,Vector3 b)=>a.x*b.x+a.y*b.y+a.z*b.z;
        public static Vector3 Cross(Vector3 a,Vector3 b)=>new(a.y*b.z-a.z*b.y,a.z*b.x-a.x*b.z,a.x*b.y-a.y*b.x);
        public static Vector3 ProjectOnPlane(Vector3 v,Vector3 n)=>n.sqrMagnitude==0?v:v-n*(Dot(v,n)/n.sqrMagnitude);
        public static float Angle(Vector3 a,Vector3 b)=>MathF.Acos(Math.Clamp(Dot(a.normalized,b.normalized),-1f,1f))*Mathf.Rad2Deg;
    }
    public readonly struct Quaternion(float radians, Vector3 axis) {
        readonly float r=radians;
        readonly Vector3 n=axis;
        public static Quaternion AngleAxis(float degrees,Vector3 axis)=>new(degrees*Mathf.Deg2Rad,axis.normalized);
        public static Vector3 operator *(Quaternion q,Vector3 v) {
            float c=MathF.Cos(q.r),s=MathF.Sin(q.r);
            return v*c+Vector3.Cross(q.n,v)*s+q.n*(Vector3.Dot(q.n,v)*(1-c));
        }
    }
}
