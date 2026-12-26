using UnityEngine;
using System.Collections.Generic;
using static UnityEngine.Mathf;

namespace Altitude
{
    // Temporary index of the actual triangles below a route. The sparse cells
    // also let us plant trees on the exact rendered slope, including the join
    // between the central survey and the outer, variable-resolution facets.
    public sealed class PassSurface
    {
        const int Span=25;
        readonly struct Facet
        {
            readonly Vector3 p,a,b;
            readonly float inv;
            public Facet(Vector3 p,Vector3 a,Vector3 b,float area)
            {this.p=p;this.a=a;this.b=b;inv=1/area;}
            public float Y(float x,float z)
            {
                float dx=x-p.x,dz=z-p.z;
                float u=(dz*b.x-dx*b.z)*inv,v=(dx*a.z-dz*a.x)*inv;
                const float eps=.000032f;
                if(u< -eps||v< -eps||u+v>1+eps)return float.NegativeInfinity;
                return p.y+u*a.y+v*b.y;
            }
        }
        readonly Dictionary<int,List<Facet>> covered=new Dictionary<int,List<Facet>>();
        static int Cell(int i,int j)=>j*8192+i;
        static int Index(float value)=>FloorToInt(value/Span);
        int west=9999,east=-9999,south=9999,north=-9999;
        public void Cover(Vector3 p,float radius)
        {
            int a=Index(p.x-radius),b=Index(p.x+radius),c=Index(p.z-radius),d=Index(p.z+radius);
            west=Min(west,a);east=Max(east,b);south=Min(c,south);north=Max(north,d);
            for(int j=c;j<=d;j++)for(int i=a;i<=b;i++){
                var key=Cell(i,j);
                if(!covered.ContainsKey(key))covered.Add(key,new List<Facet>(24));
            }
        }
        public void Include(Geometry g)=>g.Triangles(Record);
        // Narrow ribbons and isolated rock groups fit a sparse survey. Only
        // create cells actually touched by a triangle, regardless of latitude.
        public void IncludeSheet(Geometry g,bool solid=false)
            =>g.Triangles((p,q,r)=>Store(p,q,r,true,solid));
        public void IncludeTop(Vector3 p,Vector3 q,Vector3 r)=>Store(p,q,r,true,true);
        void Record(Vector3 p,Vector3 q,Vector3 r)=>Store(p,q,r,false,false);
        void Store(Vector3 p,Vector3 q,Vector3 r,bool expand,bool solid)
        {
            int left=Index(Min(p.x,Min(q.x,r.x))),right=Index(Max(p.x,Max(q.x,r.x)));
            if(!expand){left=Max(west,left);right=Min(east,right);if(left>right)return;}
            int near=Index(Min(p.z,Min(q.z,r.z))),far=Index(Max(p.z,Max(q.z,r.z)));
            if(!expand){near=Max(south,near);far=Min(north,far);if(near>far)return;}
            var a=q-p;var b=r-p;
            float area=a.z*b.x-a.x*b.z;
            if((solid?area:Abs(area))<.00005f)return;
            var facet=new Facet(p,a,b,area);
            for(int j=near;j<=far;j++)for(int i=left;i<=right;i++){
                int key=Cell(i,j);
                if(!covered.TryGetValue(key,out var cell)){
                    if(!expand)continue;
                    covered.Add(key,cell=new List<Facet>(12));
                }
                cell.Add(facet);
            }
        }
        public float Height(float x,float z)
        {
            float y=float.NegativeInfinity;
            if(covered.TryGetValue(Cell(Index(x),Index(z)),out var facets))
                for(int k=0;k<facets.Count;k++)y=Max(y,facets[k].Y(x,z));
            return y;
        }
    }
}
