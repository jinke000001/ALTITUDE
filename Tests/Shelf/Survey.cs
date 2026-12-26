using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
namespace Altitude
{
#if HEADWATERS
    public static class AirTrack {public const float StartZ=-692,FinishZ=1620;}
    public static class LakeShore {public static float Surface(float x,float z)=>0;}
#endif
    public static class Valley
    {
        public static float Flat(float x,float z)=>.5f;
        public static float Backcountry(float x,float z)=>350;
    }
    public static class RunEvidence {public static string Arg(string key)=>"1";}
    public sealed class Geometry
    {
        readonly List<Vector3> points=new();
        readonly List<(int,int,int)> triangles=new();
        public int Count=>points.Count;
        public int V(Vector3 p,Color c){points.Add(p);return Count-1;}
        public Vector3 Vertex(int i)=>points[i];
        public void T(int a,int b,int c)=>triangles.Add((a,b,c));
        public void Q(int a,int b,int c,int d){T(a,b,c);T(a,c,d);}
        public void Triangles(Action<Vector3,Vector3,Vector3> act){
            foreach(var (a,b,c) in triangles)act(points[a],points[b],points[c]);
        }
        public void Verify(int cols,int rows,double expectedArea)
        {
            int last=cols*(rows-1);
            var edges=new Dictionary<(int,int),int>();
            int backwards=0,twice=0,errors=0;double total=0;
            void Edge(int i,int j){
                var key=(Min(i,j),Max(i,j));
                if(!edges.TryGetValue(key,out int direction))edges.Add(key,i<j?1:-1);
                else if(direction==0||direction==(i<j?1:-1))twice++;
                else edges[key]=0;
            }
            foreach(var (a,b,c) in triangles){
                var p=points[a];var q=points[b]-p;var r=points[c]-p;
                double area=((double)q.z*r.x-(double)q.x*r.z)*.5;
                if(area<=0)backwards++;
                total+=area;
                Edge(a,b);Edge(b,c);Edge(c,a);
            }
            int boundary=0;
            foreach(var pair in edges){
                if(pair.Value==0)continue;
                var (a,b)=pair.Key;
                bool perimeter=(a<cols||a>=last&&b<cols*rows)&&b==a+1;
                bool seam=(a%cols==0||a%cols==cols-1)&&b==a+cols&&b<cols*rows;
                if(!perimeter&&!seam){
                    if(errors++<5)Console.WriteLine($"open {a}-{b} x={points[a].x} z={points[a].z}");
                }else boundary++;
            }
            double diff=Abs((float)(total-expectedArea));
            Console.WriteLine($"vertices={Count} faces={triangles.Count} area_error={diff:F4} internal_open={errors} boundary={boundary} flipped={backwards} nonmanifold={twice}");
            if(errors+backwards+twice>0||boundary!=2*(cols-1+rows-1)||diff>3)
                throw new Exception("topology mismatch");
        }
    }
    class Survey
    {
        static void Main()
        {
            const int N=451,Depth=569,X0=-1125,Z0=-900,north=1940,Step=5;
            const int sections=2*(N-1)+2*(Depth-1),count=sections+1;
            var east=new EastShelf(new MountainPath());
            // Exact driving samples, including lead-in and the shared section.
            using(var road=new System.IO.BinaryWriter(System.IO.File.Create("track.bin")))
                for(int j=EastShelf.Start*4;j<=EastShelf.End*4;j++){
                    var p=east.Path.Point(j*.25f);
                    road.Write(p.x);road.Write(p.y);road.Write(p.z);
                }
            const int lastRing=124;
            var mount=new Geometry();
            var panels=new EastPanels(mount,east);
            #if HEADWATERS
            var northern=new HeadwaterPanels(N);
#endif
            float extent=0;
            for(int ring=0;ring<=lastRing;ring++){
                if(ring>0)extent+=ring<=115?Min(127,Step+.053f*ring*ring):154+(ring-116)*(ring-116)*34;
                for(int k=0;k<=sections;k++){
                    int u,v;
                    if(k<=Depth-1){u=0;v=k;}
                    else if(k<=Depth+N-2){u=k-Depth+1;v=Depth-1;}
                    else if(k<=2*Depth+N-3){u=N-1;v=2*Depth+N-3-k;}
                    else {u=sections-k;v=0;}
                    float x=X0+Step*u,z=Z0+Step*v;
                    x+=extent*(x/-X0);
                    z+=extent*(z/(z>0?north:-Z0));
                    var point=new Vector3(x,east.Cut(x,z,Valley.Backcountry(x,z)),z);
                    int id=mount.V(point,Color.white);
                    #if HEADWATERS
                    if(v==Depth-1&&northern.Edge(u,id,point))continue;
#endif
                    if(k==0||ring==0)continue;
                    panels.Quad(id-count-1,id-1,id,id-count);
                }
            }
            try{panels.Append();}catch(Exception e){Console.WriteLine(e.Message);Environment.ExitCode=3;return;}
            #if HEADWATERS
            northern.Append(p=>mount.V(p,Color.white),mount.T,Valley.Backcountry);
#endif
            int start=lastRing*count;
            var sw=mount.Vertex(start);
            var ne=mount.Vertex(start+Depth+N-2);
            double expected=((double)ne.x-sw.x)*((double)ne.z-sw.z)-2250*2840;
            mount.Verify(count,lastRing+1,expected);
            east.Ground.Include(mount);
            int n=0,low=0,miss=0;float closest=99999;
            for(int j=EastShelf.Start*2;j<=EastShelf.End*2;j++)
                for(int k=-5;k<=5;k++){
                    var p=east.Path.Point(j*.5f,k*.992f);
                    if(Abs(p.x)<1125&&p.z<1940&&p.z> -900)continue;
                    n++;
                    float y=east.Ground.Height(p.x,p.z);
                    if(float.IsInfinity(y)){miss++;continue;}
                    closest=Min(closest,p.y-y);if(p.y-y<.08f)low++;
                }
            Console.WriteLine($"outer samples={n} miss={miss} low={low} minimum={closest:F3}. Heights use flat background in this test only.");
            if(low+miss>0)Environment.ExitCode=2;
        }
    }
}
