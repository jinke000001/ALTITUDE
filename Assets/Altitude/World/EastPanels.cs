using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Altitude
{
    // One bounded grid inside each trapezoid of the horizon mesh. Opposite
    // edges need not have the same sample count. Each border belongs to both
    // neighbours and is stitched to the first row with a monotone triangle strip.
    public sealed class EastPanels
    {
        readonly Geometry mesh;
        readonly EastShelf shelf;
        readonly List<int> patches=new List<int>();
        readonly Dictionary<(int,int),int[]> edges=new Dictionary<(int,int),int[]>();
        readonly Dictionary<int,float> distances=new Dictionary<int,float>();
        public EastPanels(Geometry mount,EastShelf east){mesh=mount;shelf=east;}
        float Range(int id)
        {
            if(distances.TryGetValue(id,out float d))return d;
            Vector3 p=mesh.Vertex(id);
            d=shelf.Distance(p.x,p.z);
            distances.Add(id,d);
            return d;
        }
        public void Quad(int a,int b,int c,int d)
        {
            Vector3 p=mesh.Vertex(a);
            // Original row numbers cannot be shifted until the last ring is in.
            // The exposed north ridge crossed the coarsest lateral rings.
            // Resample those same borders to avoid sawtooth faces beside the piste.
            bool ridge=p.x< -770&&p.x> -6410&&p.z>670&&p.z<4350;
            if(ridge||p.x>=402&&p.x<5660&&p.z>=-1280&&p.z<=5560){
                patches.Add(a);patches.Add(b);patches.Add(c);patches.Add(d);
            }else mesh.Q(a,b,c,d);
        }
        int Sample(Vector3 p)
        {
            p.y=shelf.Cut(p.x,p.z,Valley.Backcountry(p.x,p.z));
            return mesh.V(p,Color.white);
        }
        int Divisions(int a,int b)
        {
            Vector3 p=mesh.Vertex(a),q=mesh.Vertex(b);
            float x=p.x-q.x,z=p.z-q.z;
            float length=Sqrt(x*x+z*z);
            // Preserve the entire five-metre join with the main survey.
            if(length<=5.05f)return 1;
            if(p.x<0){
                Vector3 centre=(p+q)*.5f;
                if(centre.x<=-5950||centre.x>=-1210||centre.z<=1080||centre.z>=3930)return 1;
                float gap=Abs(centre.z-(1765+(-685-centre.x)*.36f));
                // Fade tessellation towards the edge of the ridge. Both sides
                // use exactly the same edge indices, including the four joins.
                float step=gap<470?24:gap<825?35:gap<1110?56:155;
                return Max(1,CeilToInt(length/step));
            }
            float margin=Min(Range(a),Range(b));
            int count=CeilToInt(length/25f);
            for(int i=1;i<count&&margin>12;i++){
                Vector3 m=Vector3.LerpUnclamped(p,q,i/(float)count);
                margin=Min(margin,shelf.Distance(m.x,m.z));
            }
            if(margin>=125)return 1;
            margin-=.5f*length/count;
            float pitch=margin<15?4.1f:margin<27?5.9f:margin<44?9:margin<72?16:margin<108?31:59;
            return Max(1,CeilToInt(length/pitch));
        }
        readonly struct Edge
        {
            public readonly int A,B;
            readonly int[] points;
            public int Count=>points==null?1:points.Length+1;
            public Edge(int a,int b,int[] ids){A=a;B=b;points=ids;}
            public int Get(int k)=>k==0?A:k==Count?B:points[A<B?k-1:Count-k-1];
        }
        Edge Border(int a,int b)
        {
            int i=Min(a,b),j=Max(a,b);
            var key=(i,j);
            if(!edges.TryGetValue(key,out var points)){
                int count=Divisions(i,j);
                if(count>1){
                    points=new int[count-1];
                    var u=mesh.Vertex(i);var v=mesh.Vertex(j);
                    for(int n=1;n<count;n++)
                        points[n-1]=Sample(Vector3.LerpUnclamped(u,v,n/(float)count));
                }
                edges.Add(key,points);
            }
            return new Edge(a,b,points);
        }
        void Stitch(Edge edge,int origin,int stride,int intervals)
        {
            // Compare edge midpoints in integer units. Each triangle consumes
            // exactly one interval. The inner row is inset by one at each end.
            int a=0,b=1;
            while(a<edge.Count||b<intervals-1){
                int ext=edge.Get(a),inside=origin+(b-1)*stride;
                if(b==intervals-1||a<edge.Count&&(2*a+1)*intervals<=(2*b+1)*edge.Count)
                    mesh.T(ext,edge.Get(++a),inside);
                else{
                    mesh.T(ext,inside+stride,inside);
                    b++;
                }
            }
        }
        void Patch(int a,int b,int c,int d)
        {
            Edge ab=Border(a,b),bc=Border(b,c),cd=Border(c,d),da=Border(d,a);
            int u=Max(ab.Count,cd.Count),v=Max(bc.Count,da.Count);
            if(u==1&&v==1){mesh.Q(a,b,c,d);return;}
            u=Max(2,u);v=Max(2,v);
            int first=mesh.Count,span=u-1;
            for(int j=1;j<v;j++){
                var p=Vector3.LerpUnclamped(mesh.Vertex(a),mesh.Vertex(d),j/(float)v);
                var q=Vector3.LerpUnclamped(mesh.Vertex(b),mesh.Vertex(c),j/(float)v);
                for(int i=1;i<u;i++){
                    int k=Sample(Vector3.LerpUnclamped(p,q,i/(float)u));
                    if(i>1&&j>1)mesh.Q(k-span-1,k-span,k,k-1);
                }
            }
            Stitch(ab,first,1,u);
            Stitch(bc,first+span-1,span,v);
            Stitch(cd,mesh.Count-1,-1,u);
            Stitch(da,mesh.Count-span,-span,v);
        }
        public void Append()
        {
            for(int i=0;i<patches.Count;i+=4)
                Patch(patches[i],patches[i+1],patches[i+2],patches[i+3]);
        }
    }
}
