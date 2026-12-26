using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Altitude
{
    /// Batches static scenery by location and material. Winding faces in the direction of (b-a) x (c-a).
    public sealed class Geometry
    {
        readonly List<Vector3> verts=new List<Vector3>(128);
        readonly List<Color32> colors=new List<Color32>(128);
        readonly List<Vector2> uv=new List<Vector2>(128);
        readonly List<int> indices=new List<int>(192);
        public int Count=>verts.Count;
        public Vector3 Vertex(int i)=>verts[i];
        public void WriteTriangles(System.IO.BinaryWriter w,int kind)
        {
            w.Write(kind);w.Write(verts.Count);w.Write(indices.Count);
            foreach(var p in verts){w.Write(p.x);w.Write(p.y);w.Write(p.z);}
            foreach(int i in indices)w.Write(i);
        }
        public void Triangles(System.Action<Vector3,Vector3,Vector3> sample)
        {
            for(int k=0;k<indices.Count;k+=3)sample(verts[indices[k]],verts[indices[k+1]],verts[indices[k+2]]);
        }
        public int V(Vector3 p,Color c,float u=0,float v=0)
        {
            int n=verts.Count;
            verts.Add(p); colors.Add(c); uv.Add(new Vector2(u,v));
            return n;
        }
        public void T(int a,int b,int c) { indices.Add(a); indices.Add(b); indices.Add(c); }
        public void Q(int a,int b,int c,int d) { T(a,b,c);T(a,c,d); }
        public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color tint,float U=1,float Vsize=1)
        {
            int i=V(a,tint);V(b,tint,0,Vsize);V(c,tint,U,Vsize);V(d,tint,U,0);Q(i,i+1,i+2,i+3);
        }
        public void Box(Vector3 p,Vector3 size,Color tint,Quaternion q)
        {
            var x=q*Vector3.right*(size.x*.5f); var y=q*Vector3.up*(size.y*.5f); var z=q*Vector3.forward*(size.z*.5f);
            Quad(p-x+y-z,p-x+y+z,p+x+y+z,p+x+y-z,tint);
            Quad(p-x-y+z,p-x-y-z,p+x-y-z,p+x-y+z,tint);
            Quad(p-x-y-z,p-x+y-z,p+x+y-z,p+x-y-z,tint);
            Quad(p+x-y+z,p+x+y+z,p-x+y+z,p-x-y+z,tint);
            Quad(p-x-y+z,p-x+y+z,p-x+y-z,p-x-y-z,tint);
            Quad(p+x-y-z,p+x+y-z,p+x+y+z,p+x-y+z,tint);
        }
        public void Box(Vector3 p,Vector3 size,Color tint) => Box(p,size,tint,Quaternion.identity);
        public void Beam(Vector3 a,Vector3 b,float width,float height,Color c)
        {
            var d=b-a;
            if(d.sqrMagnitude<.00001f)return;
            var up=Mathf.Abs(d.normalized.y)>.999f ? Vector3.forward : Vector3.up;
            Box((a+b)*.5f,new Vector3(width,height,d.magnitude+.009f),c,Quaternion.LookRotation(d,up));
        }
        public void Tube(Vector3 a,Vector3 b,float r0,float r1,Color c,int sides=9, bool caps=true,float uvScale=1)
        {
            var normal=(b-a).normalized;
            if(normal.sqrMagnitude<.5f)return;
            var x=Vector3.Cross(normal,Mathf.Abs(normal.y)>.96f?Vector3.forward:Vector3.up).normalized;
            var y=Vector3.Cross(normal,x);
            int start=Count;
            float height=Vector3.Distance(a,b);
            for(int j=0;j<=sides;j++)
            {
                float frac=j/(float)sides, theta=6.2831853f*frac;
                Vector3 v=x*Mathf.Cos(theta)+y*Mathf.Sin(theta);
                int i=V(a+r0*v,c,frac,height*uvScale);
                V(b+r1*v,c,frac,0);
                if(j>0)Q(i-2,i,i+1,i-1);
            }
            if(!caps)return;
            for(int j=1;j<sides-1;j++)
            {
                T(start,start+2*j+2,start+2*j);
                T(start+1,start+2*j+1,start+2*j+3);
            }
        }
        public void Ribbon(IRoadLine path,float s0,float s1,float x0,float x1,float y0,float y1,Color color,float step=1,float uvScale=1)
        {
            int n=Mathf.Max(1,Mathf.CeilToInt((s1-s0)/step));
            for(int j=0;j<=n;j++)
            {
                float s=Mathf.Lerp(s0,s1,(float)j/n);
                int i=V(path.Point(s,x0,y0),color,0,(s-path.EchoStart)*uvScale);
                V(path.Point(s,x1,y1),color,1,(s-path.EchoStart)*uvScale);
                if(j>0) Q(i-2,i,i+1,i-1);
            }
        }
        public Mesh Mesh(string name)
        {
            var m=new Mesh{name=name};
            if(verts.Count>65534)m.indexFormat=IndexFormat.UInt32;
            m.SetVertices(verts);m.SetColors(colors);m.SetUVs(0,uv);m.SetTriangles(indices,0);
            m.RecalculateNormals();
            return m;
        }
        public GameObject Spawn(Transform parent,string name,Material material,bool shadows=true,bool collider=false)
        {
            if(verts.Count==0) return null;
            var go=new GameObject(name);
            go.transform.SetParent(parent,false);
            var mesh=Mesh(name);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=go.AddComponent<MeshRenderer>();
            r.sharedMaterial=material;
            r.shadowCastingMode=shadows?ShadowCastingMode.On:ShadowCastingMode.Off;
            if(collider) go.AddComponent<MeshCollider>().sharedMesh=mesh;
            return go;
        }
        public static Color C(int rgb) => new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
        public static Transform Node(Transform parent,string name)
        {
            var node=new GameObject(name).transform;
            node.SetParent(parent,false);
            return node;
        }
    }
}
