using UnityEngine;
using System.Collections.Generic;

namespace Altitude.Reuse
{
    // The original 1,790 m course, or a dedicated straight constant-grade brake pad.
    sealed class TrialRoad : System.IDisposable
    {
        readonly MountainPath mountain;
        readonly float? grade;
        readonly GameObject root=new GameObject("Closed test road");
        readonly List<Mesh> meshes=new List<Mesh>();
        public bool Lab=>false;
        public TrialRoad(float? steadyGrade,bool render)
        {
            grade=steadyGrade;
            if(!grade.HasValue)mountain=new MountainPath(false);
            float from=-14, end=grade.HasValue?190:1830;
            int n=Mathf.RoundToInt((end-from)*2);
            var deck=new List<Vector3>();
            var rails=new List<Vector3>();
            var asphalt=new List<int>();
            var barrier=new List<int>();
            for(int i=0;i<=n;i++){
                float s=from+.5f*i;
                var left=Point(s,-EchoRoute.Width);
                var right=Point(s,EchoRoute.Width);
                deck.Add(left);deck.Add(right);
                rails.Add(left-Vector3.up*.06f);rails.Add(left+Vector3.up*.82f);
                rails.Add(right-Vector3.up*.06f);rails.Add(right+Vector3.up*.82f);
                if(i==n)continue;
                int a=i*2,b=i*4;
                asphalt.AddRange(new[]{a,a+2,a+1,a+1,a+2,a+3});
                barrier.AddRange(new[]{b,b+1,b+4,b+4,b+1,b+5,b+2,b+6,b+3,b+3,b+6,b+7});
            }
            Surface("Deck",deck,asphalt,0x363C42,render);
            Surface("Rails",rails,barrier,0xA0B4C1,render);
            if(render){
                for(int i=0;i<end;i+=8){
                    var line=GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Object.DestroyImmediate(line.GetComponent<Collider>());
                    line.transform.SetParent(root.transform,false);
                    line.transform.SetPositionAndRotation(Point(i,0,.017f),Rotation(i));
                    line.transform.localScale=new Vector3(.105f,.012f,3.2f);
                    line.GetComponent<Renderer>().sharedMaterial=Display.Paint(0xE9C870);
                }
            }
            Physics.SyncTransforms();
        }
        void Surface(string name,List<Vector3> points,List<int> faces,int color,bool render)
        {
            var m=new Mesh{name=name};meshes.Add(m);
            m.SetVertices(points);m.SetTriangles(faces,0);m.RecalculateNormals();
            var o=new GameObject(name);
            o.transform.SetParent(root.transform,false);
            o.AddComponent<MeshCollider>().sharedMesh=m;
            if(render){
                o.AddComponent<MeshFilter>().sharedMesh=m;
                o.AddComponent<MeshRenderer>().sharedMaterial=Display.Paint(color);
            }
        }
        public float Bearing(float s)=>grade.HasValue?0:mountain.Bearing(s);
        public float Curvature(float s)=>grade.HasValue?0:mountain.Curvature(s);
        public float Grade(float s)=>grade??mountain.Grade(s);
        public float Bank(float s)=>grade.HasValue?0:mountain.Bank(s);
        public Vector3 Point(float s,float x=0,float h=0)=>grade.HasValue?new Vector3(x,grade.Value*s+h,s):mountain.Point(s,x,h);
        public Quaternion Rotation(float s)=>grade.HasValue?Quaternion.Euler(-Mathf.Atan(grade.Value)*Mathf.Rad2Deg,0,0):mountain.Rotation(s);
        public void Dispose(){
            Object.DestroyImmediate(root);
            foreach(var m in meshes) Object.DestroyImmediate(m);
        }
    }
}
