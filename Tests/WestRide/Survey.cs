using UnityEngine;
using Altitude;
using static UnityEngine.Mathf;
using System;
using System.IO;
using System.Diagnostics;
using static System.Console;

partial class Probe
{
    static float Height(Vector3 p,float[] map)
    {
        float a=(p.x+1125)/5,b=(p.z+900)/5;
        int i=(int)a+451*(int)b;a-=Floor(a);b-=Floor(b);
        return (1-Max(a,b))*map[i]+Min(a,b)*map[i+452]+(a>=b?(a-b)*map[i+1]:(b-a)*map[i+451]);
    }
    static void Terrain(bool testMesh)
    {
        var path=PathLong;
        var field=(float[])land.Clone();
        var bed=new bool[land.Length];
        var sw=Stopwatch.StartNew();
        var canopy=new WestCut.Treeline(field,bed,451,-1125,-900,5);
        sw.Stop();
        int cuts=0,raised=0;
        float depth=0;
        for(int j=0;j<569;j++)for(int i=0;i<451;i++){
            int k=i+j*451;
            float p=land[k];
            Require(field[k]==WestCut.Sculpt(-1125+i*5,-900+j*5,p),"treeline sampling");
            if(field[k]<p){cuts++;depth=Max(depth,p-field[k]);}
            if(field[k]>p)raised++;
        }
        float clearance=1e6f,place=0,highest=0,cliff=0,worstX=0,worstZ=0,step=0,foot=0;
        int count=0,hit=0,forest=0,hard=0;
        using var cross=CSV("merge","s,x,X,Z,branch,original,oldS,oldX,overlap");
        using var margin=CSV("cover","s,offset,branch,x,y,z,old,actual,margin");
        using var slope=CSV("slopes","x,z,before,actual,cliff");
        for(int j=203;j<406;j++)for(int i=1;i<145;i++){
            int k=i+j*451;
            if(field[k]==land[k]&&field[k-1]==land[k-1]&&field[k-451]==land[k-451])continue;
            float grade=Max(Abs(field[k]-field[k-1]),Abs(field[k]-field[k-451]))/5;
            float old=Max(Abs(land[k]-land[k-1]),Abs(land[k]-land[k-451]))/5;
            if(grade>2&&old<grade)hard++;
            if(grade>cliff&&old<grade){cliff=grade;worstX=-1125+i*5;worstZ=-900+j*5;}
            slope.WriteLine($"{-1125+i*5},{-900+j*5},{land[k]:F3},{field[k]:F3},{grade:F3}");
        }
        for(int k=0;k<4*path.Seam;k++){
            float s=k*.25f;
            foreach(bool high in new[]{false,true}){
                if(high&&path.Rail(s)==0)continue;
                float middle=high?path.WoodLine(s):path.DirtLine(s);
                float half=high&&path.Board(s)?1.34f:path.Half(s)+.07f;
                for(int i=-6;i<=6;i++){
                    float x=middle+half*i/6;
                    var p=path.Point(s,x);
                    float y=Height(p,field),o=Height(p);
                    float gap=p.y-y;
                    if((s<65||s>path.Seam-76)&&i%3==0){
                        float d2=1e9f,at=0;
                        for(int n=0;n<121;n++){
                            var q=Base.Line.At(n);
                            float u=p.x-q.x,v=p.z-q.z;
                            float m=u*u+v*v;
                            if(m<d2){d2=m;at=n;}
                        }
                        var f=Base.Line.Direction(at);f.y=0;
                        at+=Vector3.Dot(f.normalized,p-Base.Line.At(at));
                        float oldX=Vector3.Dot(p-Base.Line.At(at),Base.Line.Side(at));
                        float original=WestCut.Open(at,oldX,p,Base.Dirt(at,oldX),y);
                        if(Abs(oldX)<14)cross.WriteLine($"{s},{x:F2},{p.x:F3},{p.z:F3},{p.y:F3},{original:F3},{at:F2},{oldX:F2},{original-p.y:F3}");
                    }
                    if(p.x<=-700)highest=Max(highest,p.y-o);
                    if(!WestCut.Clear(p.x,p.z)&&s>16&&s<path.Seam-6)forest++;
                    count++;
                    if(gap<.12f)hit++;
                    if(gap<clearance){clearance=gap;place=s;}
                    if(k%20==0||gap<.12f)margin.WriteLine($"{s},{x:F2},{high},{p.x:F3},{p.y:F3},{p.z:F3},{o:F3},{y:F3},{gap:F3}");
                }
            }
        }
        for(float s=0;s<Base.Length;s+=.5f){
            var q=Base.Point(s);
            step=Max(step,Height(q)-Height(q,field));
        }
        var bowl=new SnowBowl();Vector3 weak=default;
        for(float s=0;s<1150;s++)for(int i=-25;i<=25;i+=5){
            var q=bowl.At(s,i);
            if(Height(q)-Height(q,field)>foot){foot=Height(q)-Height(q,field);weak=q;}
        }
        if(testMesh){Mesh(field,true);Mesh(field,false);Overlay(field,canopy);}
        WriteLine($"Cut {cuts} cells, max {depth:F1}m, raises {raised}, grade max {cliff:F2} at {worstX},{worstZ}, excess steep cells {hard}; {sw.Elapsed.TotalMilliseconds:F1}ms.");
        WriteLine($"Track gaps {hit}/{count}, worst {clearance:F3}m at {place}; forest overlap={forest}, west excess={highest:F2}m, short underneath {step:F2}m, snow underneath {foot:F2}m at {weak}.");
        Require(raised==0&&hard==0&&hit==0&&forest==0&&highest==0&&step<.01f&&foot<.01f,"terrain clearance");
    }
}
