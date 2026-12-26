using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
namespace Altitude
{
    // Read the submitted horizon mesh. Rebuild the game's panel lookup using
    // exported vertices only, and check every generated split triangle index.
    sealed partial class RiverSurvey
    {
        readonly int X0,Z0,N,Depth,Step,West,South,Width,Rows;
        readonly float ObstacleStep;
        readonly float[] heights,surface;
        readonly HeadwaterPanels panels;
        readonly PassSurface channel=new PassSurface();
        readonly MeshBins rock=new MeshBins(),water=new MeshBins(),shore=new MeshBins();
        public int SeamSamples {get;private set;}
        bool fullWater;
        float Land(float x,float z){
            // Floating point z can round to the final row in Valley.Triangle.
            // Use its stitched mesh only at that boundary, never outside it.
            if(Abs(z-1940)<.0005f&&panels.TryHeight(x,1940,out float h)){SeamSamples++;return h;}
            throw new InvalidDataException($"Beyond survey ({x:F3}/{z:F3})");
        }
        public RiverSurvey(string folder)
        {
            BinaryReader Open(string f)=>new BinaryReader(File.OpenRead(Path.Combine(folder,f+".bin")));
            using(var file=Open("surface")){
                X0=file.ReadInt32();Z0=file.ReadInt32();N=file.ReadInt32();Depth=file.ReadInt32();Step=file.ReadInt32();
                heights=new float[N*Depth];
                for(int n=0;n<heights.Length;n++)heights[n]=file.ReadSingle();
                if(file.BaseStream.Position!=file.BaseStream.Length||Z0+(Depth-1)*Step!=1940)throw new InvalidDataException("surface");
            }
            using(var file=Open("obstacles")){
                West=file.ReadInt32();South=file.ReadInt32();Width=file.ReadInt32();Rows=file.ReadInt32();ObstacleStep=file.ReadSingle();
                surface=new float[Width*Rows];
                for(int n=0;n<surface.Length;n++)surface[n]=file.ReadSingle();
                if(file.BaseStream.Position!=file.BaseStream.Length)throw new InvalidDataException("obstacles");
            }
            using var f=Open("river-triangles");
            if(new string(f.ReadChars(4))!="ZHY1")throw new InvalidDataException("mesh header");
            panels=new HeadwaterPanels(N);
            int group=0,faces=0,count=0;
            while(f.BaseStream.Position<f.BaseStream.Length){
                int k=f.ReadInt32(),nv=f.ReadInt32(),nt=f.ReadInt32();
                if((group==0?k!=1:k!=2&&k!=3&&k!=4)||nt%3!=0)throw new InvalidDataException("unexpected mesh");
                var v=new Vector3[nv];
                for(int i=0;i<nv;i++)v[i]=new Vector3(f.ReadSingle(),f.ReadSingle(),f.ReadSingle());
                var ix=new int[nt];for(int i=0;i<nt;i++)ix[i]=f.ReadInt32();
                if(k==4)fullWater=true;
                if(k!=1)channel.IncludeSheet(new Geometry(v,ix),k==4);
                for(int i=0;i<nt;i+=3){
                    var a=v[ix[i]];var b=v[ix[i+1]];var c=v[ix[i+2]];
                    if(k==4&&Vector3.Cross(b-a,c-a).y<=0)continue;
                    (k==1?rock:k==4?shore:water).Add(a,b,c,k!=1);
                }
                faces+=nt/3;group++;
                if(k!=1)continue;
                const int rings=116;
                int stride=2*(N-1)+2*(Depth-1)+1;
                for(int n=0;n<rings;n++)for(int j=0;j<N;j++){
                    int id=n*stride+Depth-1+j;
                    panels.Edge(j,id,v[id]);
                }
                var extra=new Dictionary<(int,int),int>();
                (int,int) Key(float x,float z)=>(RoundToInt(x*64),RoundToInt(z*64));
                for(int i=rings*stride;i<v.Length;i++)if(v[i].z>1940)extra[Key(v[i].x,v[i].z)]=i;
                int Add(Vector3 p){
                    int id=extra[Key(p.x,p.z)];
                    if((p-v[id]).sqrMagnitude>0.00001f)throw new InvalidDataException("inserted vertex mismatch");
                    return id;
                }
                var generated=new List<int>();
                void Face(int a,int b,int c){generated.Add(a);generated.Add(b);generated.Add(c);}
                panels.Append(Add,Face,(x,z)=>v[extra[Key(x,z)]].y);
                count=generated.Count/3;
                for(int i=0;i<generated.Count;i++)
                    if(ix[ix.Length-generated.Count+i]!=generated[i])throw new InvalidDataException("index mismatch "+i);
            }
            if(group<2||count<1)throw new InvalidDataException("incomplete river");
            Console.WriteLine($"River export {N} x {Depth} step {Step}, {Width} x {Rows} obstacles. {group} blocks, {faces} triangles, {count} checked panel faces.");
        }
        public float Height(float x,float z)
        {
            int a=RoundToInt((x-West)/ObstacleStep),b=RoundToInt((z-South)/ObstacleStep);
            float top=a>=0&&b>=0&&a<Width&&b<Rows?surface[a+b*Width]:0;
            if(z>1940){
                if(!panels.TryHeight(x,z,out float h))return Land(x,z);
                if(Rows==1854)top=-10000;
                if(fullWater)return Max(Max(top,h),channel.Height(x,z));
                return Max(top,Max(h,HeadwaterValley.Water(x,z)));
            }
            return Max(top,Max(Triangle(x,z),fullWater?channel.Height(x,z):LakeShore.Surface(x,z)));
        }
        public float Rendered(float x,float z)
        {
            if(z<=1940)return Height(x,z);
            float earth=rock.Top(x,z);
            if(earth< -9990f)throw new InvalidDataException($"no rendered ground at {x:F2}/{z:F2}");
            return Max(earth,Max(shore.Top(x,z),water.Top(x,z)));
        }

        sealed class MeshBins
        {
            const float tile=56;
            readonly Dictionary<(int,int),List<Face>> bins=new Dictionary<(int,int),List<Face>>();
            readonly struct Face{
                public readonly Vector3 p,u,v;
                public readonly float inv;
                public Face(Vector3 a,Vector3 b,Vector3 c){p=a;u=b-a;v=c-a;inv=1/(u.z*v.x-u.x*v.z);}
            }
            static int Zone(float x)=>FloorToInt(x/tile);
            public void Add(Vector3 p,Vector3 q,Vector3 r,bool entire)
            {
                float far=Max(p.z,Max(q.z,r.z)),near=Min(p.z,Min(q.z,r.z));
                if((!entire&&far<=1940)||near>11800)return;
                float east=Max(p.x,Max(q.x,r.x)),west=Min(p.x,Min(q.x,r.x));
                if(east< -4100||west>1500)return;
                var f=new Face(p,q,r);if(float.IsInfinity(f.inv))return;
                for(int i=Zone(west);i<=Zone(east);i++)for(int j=Zone(near);j<=Zone(far);j++){
                    if(!bins.TryGetValue((i,j),out var list))bins[(i,j)]=list=new List<Face>();
                    list.Add(f);
                }
            }
            public float Top(float x,float z)
            {
                float high=-10000;
                if(bins.TryGetValue((Zone(x),Zone(z)),out var list))foreach(var a in list){
                    float u=((z-a.p.z)*a.v.x-(x-a.p.x)*a.v.z)*a.inv;
                    float v=((x-a.p.x)*a.u.z-(z-a.p.z)*a.u.x)*a.inv;
                    if(u<-.0002f||v<-.0002f||u+v>1.0002f)continue;
                    high=Max(high,a.p.y+u*a.u.y+v*a.v.y);
                }
                return high;
            }
        }
    }
}

namespace Altitude
{
    // The exported vertex and index order is the original Geometry.Triangles order.
    public sealed class Geometry
    {
        readonly Vector3[] v;
        readonly int[] ix;
        public Geometry(Vector3[] vertices,int[] indices){v=vertices;ix=indices;}
        public void Triangles(Action<Vector3,Vector3,Vector3> action){
            for(int i=0;i<ix.Length;i+=3)action(v[ix[i]],v[ix[i+1]],v[ix[i+2]]);
        }
    }
}
