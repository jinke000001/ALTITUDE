using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;
namespace Altitude
{
    // Read only the existing standalone survey. Outside the export use a
    // controllable background for stress tests and the actual candidate stamp.
    sealed class Survey
    {
        readonly int west,south,n,d,step,ox,oz,nx,nz;
        readonly float[] height,objects;
        readonly float dx;
        public readonly int grid;
        public readonly float backdrop;
        readonly Dictionary<int,float> cache=new();
        float[] ring,stepX,north;
        HeadwaterPanels panels;
        public double RingMs;
        public Survey(string folder,int spacing=10,float elevation=680)
        {
            grid=spacing;backdrop=elevation;
            using var a=new BinaryReader(File.OpenRead(Path.Combine(folder,"surface.bin")));
            west=a.ReadInt32();south=a.ReadInt32();n=a.ReadInt32();d=a.ReadInt32();step=a.ReadInt32();
            if(a.BaseStream.Length!=20L+4L*n*d)throw new Exception("surface dimensions");
            height=new float[n*d];for(int i=0;i<height.Length;i++)height[i]=a.ReadSingle();
            using var b=new BinaryReader(File.OpenRead(Path.Combine(folder,"obstacles.bin")));
            ox=b.ReadInt32();oz=b.ReadInt32();nx=b.ReadInt32();nz=b.ReadInt32();dx=b.ReadSingle();
            if(b.BaseStream.Length!=20L+4L*nx*nz)throw new Exception("obstacle dimensions");
            objects=new float[nx*nz];for(int i=0;i<objects.Length;i++)objects[i]=b.ReadSingle();
            if(grid<0)BuildRings(-grid);
            if(grid==0)BuildPanels();
        }
        void BuildPanels()
        {
            var timer=System.Diagnostics.Stopwatch.StartNew();
            panels=new HeadwaterPanels(n);
            var vertices=new List<Vector3>();
            var faces=new List<(int a,int b,int c)>();
            int Add(Vector3 p){vertices.Add(p);return vertices.Count-1;}
            void Tri(int a,int b,int c)=>faces.Add((a,b,c));
            float H(float x,float z)=>HeadwaterValley.Sculpt(x,z,backdrop);
            float extent=0;
            for(int r=0;r<=115;r++){
                if(r>0)extent+=Min(127,step+.053f*r*r);
                for(int u=0;u<n;u++){
                    float x=west+step*u;
                    x+=extent*x/1125;
                    float z=1940+extent;
                    var point=new Vector3(x,r==0?Node((u-225)*5,1940):H(x,z),z);
                    int id=Add(point);
                    bool cut=panels.Edge(u,id,point);
                    if(cut||u==0||r==0)continue;
                    Tri(id-n-1,id-1,id);Tri(id-n-1,id,id-n);
                }
            }
            panels.Append(Add,Tri,H);
            RingMs=timer.Elapsed.TotalMilliseconds;
            var edges=new Dictionary<(int,int),int>();
            void Edge(int a,int b){
                var e=(Min(a,b),Max(a,b));
                edges.TryGetValue(e,out var count);edges[e]=count+1;
            }
            float error=0;
            foreach(var (i,j,k) in faces){
                var a=vertices[i];var b=vertices[j];var c=vertices[k];
                if(Vector3.Cross(b-a,c-a).y<=0)throw new Exception("winding");
                Edge(i,j);Edge(j,k);Edge(k,i);
                var p=(a+b+c)/3;
                if(!panels.TryHeight(p.x,p.z,out float y))throw new Exception($"hole {p.x} {p.z}");
                error=Max(error,Abs(y-p.y));
            }
            int open=0;
            foreach(var e in edges)if(e.Value==1)open++;else if(e.Value!=2)throw new Exception("shared edge");
            if(open!=2*(n-1)+2*115)throw new Exception($"open internal edges {open}");
            Console.WriteLine($"Localized panels: base={backdrop} extra vertices={vertices.Count-116*n} faces={faces.Count} extra triangles={faces.Count-115*(n-1)*2} outer boundary={open} centroid err={error:F5}m CPU={RingMs:F1}ms");
        }
        // Match the northern face of Valley.Horizon. The terrain behind the
        // stamp is a stress value, not a claim about Unity's native Perlin noise.
        void BuildRings(int subdivisions)
        {
            int count=115*subdivisions+1;
            ring=new float[count*n];stepX=new float[count];north=new float[count];
            var timer=System.Diagnostics.Stopwatch.StartNew();
            float extent=0;
            for(int i=0;i<count;i++){
                int k=(i+subdivisions-1)/subdivisions;
                if(i>0)extent+=Min(127,step+.053f*k*k)/subdivisions;
                north[i]=1940+extent;stepX[i]=step*(1+extent/1125);
                for(int j=0;j<n;j++){
                    float x=(j-225)*stepX[i];
                    ring[i*n+j]=i==0?Node((j-225)*5,1940):HeadwaterValley.Sculpt(x,north[i],backdrop);
                }
            }
            RingMs=timer.Elapsed.TotalMilliseconds;
        }
        public float Ring(float x,float z)
        {
            if(panels!=null){
                if(!panels.TryHeight(x,z,out float y))throw new Exception($"outside north face {x}, {z}");
                return y;
            }
            int low=0,high=north.Length-1;
            while(high-low>1){int m=(low+high)>>1;if(z<north[m])high=m;else low=m;}
            float t=InverseLerp(north[low],north[high],z);
            float w0=stepX[low],w1=stepX[high],w=Lerp(w0,w1,t);
            int j=FloorToInt(x/w);
            if(j< -225||j>=225)throw new Exception("outside north face");
            int at=low*n+j+225;
            float d=x-w*j;
            // Geometry.Q uses the southwest to northeast diagonal.
            if(d<=t*w1){
                float u=d/w1;
                return (1-t)*ring[at]+(t-u)*ring[at+n]+u*ring[at+n+1];
            }
            float v=(d-t*w1)/w0;
            return (1-t-v)*ring[at]+v*ring[at+1]+t*ring[at+n+1];
        }
        float Node(int x,int z)
        {
            int key=x+z*16384;
            if(cache.TryGetValue(key,out float y))return y;
            bool exported=x>=west&&z>=south&&x<=west+(n-1)*step&&z<=south+(d-1)*step;
            y=exported?height[(x-west)/step+(z-south)/step*n]:backdrop;
            y=HeadwaterValley.Sculpt(x,z,y);
            cache.Add(key,y);
            return y;
        }
        public float Height(float x,float z)
        {
            if(grid<=0&&z>1940)return Max(Ring(x,z),HeadwaterValley.Water(x,z));
            int h=z<1940?step:grid;
            float a=x/h,b=(z-1940)/h;
            int i=FloorToInt(a),j=FloorToInt(b);
            a-=i;b-=j;
            int ix=i*h,iz=j*h+1940;
            float surface=(1-Max(a,b))*Node(ix,iz)+Min(a,b)*Node(ix+h,iz+h)+
                          (a>=b?(a-b)*Node(ix+h,iz):(b-a)*Node(ix,iz+h));
            int u=RoundToInt((x-ox)/dx),v=RoundToInt((z-oz)/dx);
            if(u>=0&&v>=0&&u<nx&&v<nz)surface=Max(surface,objects[v*nx+u]);
            return Max(surface,z<=1940?LakeShore.Surface(x,z):HeadwaterValley.Water(x,z));
        }
    }
}
