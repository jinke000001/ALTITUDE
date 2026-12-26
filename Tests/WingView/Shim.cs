// Offline-only transform hierarchy. Production must use UnityEngine and SportRig.
using System;
using System.IO;
using System.Collections.Generic;
using System.Text.Json;
using UnityEngine;
using N=System.Numerics.Quaternion;

namespace UnityEngine
{
    public partial struct Vector3
    {
        public static Vector3 forward=>new(0,0,1);
        public static Vector3 one=>new(1,1,1);
        public static float Distance(Vector3 a,Vector3 b)=>(a-b).magnitude;
        public static Vector3 operator -(Vector3 a)=>new(-a.x,-a.y,-a.z);
        public static Vector3 operator *(float f,Vector3 v)=>v*f;
        public static Vector3 Scale(Vector3 u,Vector3 v)=>new(u.x*v.x,u.y*v.y,u.z*v.z);
        public static Vector3 Lerp(Vector3 a,Vector3 b,float t)=>a+(b-a)*Mathf.Clamp01(t);
    }
    public static partial class Mathf
    {
        public static float Tan(float a)=>MathF.Tan(a);
        public static float Atan2(float a,float b)=>MathF.Atan2(a,b);
        public static float Sign(float v)=>v<0?-1:1;
        public static float DeltaAngle(float a,float b){
            float x=b-a;x-=MathF.Floor(x/360)*360;return x>180?x-360:x;
        }
        public static float LerpAngle(float a,float b,float t)=>a+DeltaAngle(a,b)*Clamp01(t);
        public static float Exp(float x)=>MathF.Exp(x);
    }
    public readonly struct Quaternion
    {
        public readonly N q;
        readonly bool axis;
        readonly Vector3 n;
        readonly float radians;
        Quaternion(N value){q=N.Normalize(value);}
        Quaternion(float r,Vector3 v){
            radians=r;n=v;axis=true;
            q=N.CreateFromAxisAngle(new(v.x,v.y,v.z),r);
        }
        public static Quaternion AngleAxis(float degrees,Vector3 a)=>new(degrees*Mathf.Deg2Rad,a.normalized);
        public static Quaternion identity=>new(N.Identity);
        public static Quaternion Inverse(Quaternion x)=>new(N.Conjugate(x.q));
        public static Quaternion operator *(Quaternion a,Quaternion b)=>new(a.q*b.q);
        public static Vector3 operator *(Quaternion a,Vector3 v){
            if(a.axis){
                float c=MathF.Cos(a.radians),s=MathF.Sin(a.radians);
                return v*c+Vector3.Cross(a.n,v)*s+a.n*(Vector3.Dot(a.n,v)*(1-c));
            }
            var k=System.Numerics.Vector3.Transform(new System.Numerics.Vector3(v.x,v.y,v.z),a.q);
            return new(k.X,k.Y,k.Z);
        }
        public static Quaternion FromToRotation(Vector3 a,Vector3 b){
            var u=a.normalized;var v=b.normalized;
            var n=Vector3.Cross(u,v);var dot=Vector3.Dot(u,v);
            if(dot<-.999999f)return AngleAxis(180,Vector3.Cross(u,MathF.Abs(u.y)<.94?Vector3.up:Vector3.right).normalized);
            return new(new N(n.x,n.y,n.z,1+dot));
        }
        public static Quaternion Slerp(Quaternion a,Quaternion b,float t)=>new(N.Slerp(a.q,b.q,Mathf.Clamp01(t)));
    }
    public enum Space{Self,World}
    public class Camera{public float aspect=16f/9;}
    public static class Debug{public static void Log(string s){}}
    public class Transform
    {
        public string name;
        public Transform parent;
        public List<Transform> kids=new();
        public bool activeSelf=true;
        public void SetActive(bool value)=>activeSelf=value;
        public Transform gameObject=>this;
        public Vector3 localScale=Vector3.one;
        public Quaternion localRotation=Quaternion.identity;
        public Vector3 localPosition;
        public Quaternion rest=Quaternion.identity;
        public Transform(string label,Transform above=null){parent=above;parent?.kids.Add(this);name=label;}
        public Vector3 position{get=>parent==null?localPosition:parent.TransformPoint(localPosition);set=>localPosition=parent==null?value:parent.InverseTransformPoint(value);}
        public Quaternion rotation{get=>parent==null?localRotation:parent.rotation*localRotation;set=>localRotation=parent==null?value:Quaternion.Inverse(parent.rotation)*value;}
        public void SetPositionAndRotation(Vector3 p,Quaternion q){position=p;rotation=q;}
        public Vector3 TransformPoint(Vector3 p){
            p=localPosition+localRotation*Vector3.Scale(p,localScale);
            return parent==null?p:parent.TransformPoint(p);
        }
        public Vector3 InverseTransformPoint(Vector3 p){
            p=Quaternion.Inverse(localRotation)*((parent==null?p:parent.InverseTransformPoint(p))-localPosition);
            return new(p.x/localScale.x,p.y/localScale.y,p.z/localScale.z);
        }
        public Vector3 TransformDirection(Vector3 p)=>rotation*p;
        public Vector3 InverseTransformDirection(Vector3 p)=>Quaternion.Inverse(rotation)*p;
        public Vector3 TransformVector(Vector3 v){v=localRotation*Vector3.Scale(v,localScale);return parent==null?v:parent.TransformVector(v);}
        public void Rotate(Vector3 n,float a,Space s)=>localRotation=localRotation*Quaternion.AngleAxis(a,n);
        public Transform[] GetComponentsInChildren<T>(){var list=new List<Transform>{this};foreach(var v in kids)list.AddRange(v.GetComponentsInChildren<T>());return list.ToArray();}
    }
}
namespace Altitude
{
    public sealed class Studio
    {
        public readonly Camera Cam=new();
        public readonly Dictionary<string,Transform> nodes=new();
        public static string dir;
        public int variant;
    }
    public static class Geometry
    {
        public static Transform Node(Transform p,string s)=>new(s,p);
    }
    public static class CarModel
    {
        public static Transform Import(Studio s,Transform p,string path)
        {
            bool silk=path.EndsWith("Chute");
            var g=new Transform(path,p);
            using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(Studio.dir,"model.json")));
            int n=0;
            foreach(var v in doc.RootElement.EnumerateObject()){
                string key=v.Name;if((key is "Lines" or "Canopy")!=silk)continue;
                var d=v.Value;
                string parent=d.GetProperty("parent").GetString();
                var ob=new Transform(key,parent==null?g:s.nodes[parent]);
                var j=d.GetProperty("pivot");
                Vector3 at=new(j[0].GetSingle(),j[1].GetSingle(),j[2].GetSingle());
                if(s.variant==2)at.x*=-1;
                ob.position=p.TransformPoint(at);
                if(s.variant!=0)
                    ob.rotation=Quaternion.AngleAxis((n++%4)*90,Vector3.right)*Quaternion.AngleAxis(n%2*180,Vector3.up);
                ob.rest=Quaternion.Inverse(p.rotation)*ob.rotation;
                s.nodes.Add(key,ob);
            }
            if(s.variant==1&&!silk||s.variant==3)g.localRotation=Quaternion.AngleAxis(180,Vector3.up);
            return g;
        }
    }
}
