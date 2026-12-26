using UnityEngine;
using Altitude;
using System;
using System.IO;
using System.Diagnostics;
using static UnityEngine.Mathf;
using static System.Console;
using System.Collections.Generic;
using System.Linq;

partial class Probe
{
    struct Triangle
    {
        public Vector3 v,a,b;
        public float inv;
        public Triangle(Vector3 p,Vector3 q,Vector3 r)
        {
            v=p;a=q-p;b=r-p;inv=1/(a.x*b.z-a.z*b.x);
        }
        public bool Height(Vector3 p,out float y)
        {
            p-=v;
            float t=(p.x*b.z-p.z*b.x)*inv,w=(p.z*a.x-p.x*a.z)*inv;
            if(t<-.0005f||w<-.0005f||t+w>1.0005f){y=0;return false;}
            y=v.y+t*a.y+w*b.y;return true;
        }
    }
    static void Mesh(bool close)
    {
        var ground=new Ground(100);
        int width=close?NorthPiste.Stride:19,height=close?88:38,invalid=0,inverted=0,flags=0,skin=0,postTris=0,verts=0;
        float area=1e5f,skirt=1e5f,start=1e5f,worst=1e5f;
        var map=new List<Triangle>();
        var sw=new Stopwatch();
        double built=0;
        for(int i=0;i<NorthPiste.Patches;i++){
            sw.Restart();
            var g=Long.Patch(i,close,true);
            var posts=Long.Pennants(i,close);
            sw.Stop();built+=sw.ElapsedTicks*1e3/Stopwatch.Frequency;
            verts+=g.Count+posts.Count;
            g.Triangles((a,b,c)=>{
                float size=Vector3.Cross(b-a,c-a).y;
                if(size<=0)inverted++;
                if(!float.IsFinite(size))invalid++;
                area=Min(area,size);map.Add(new Triangle(a,b,c));
                bool outer=skin%(2*(width-1))==1||skin%(2*(width-1))==2*(width-1)-2;
                if(outer){
                    var p=skin%2==1?a:c;
                    skirt=Min(skirt,ground.Height(p.x,p.z)-p.y);
                }
                if(skin<2*(width-1))start=Min(start,ground.Height(a.x,a.z)-a.y);
                skin++;
            });
            posts.Triangles((a,b,c)=>{
                float size=Vector3.Cross(b-a,c-a).sqrMagnitude;
                if(size<=1e-14f||!float.IsFinite(size))invalid++;
                postTris++;
            });
        }
        float Surface(Vector3 p,float s)
        {
            int row=FloorToInt((s-NorthPiste.Start)/(NorthPiste.End-NorthPiste.Start)*height*NorthPiste.Patches);
            int a=Max(0,(row-1)*(width-1)*2),b=Min((row+2)*(width-1)*2,map.Count);
            for(int n=a;n<b;n++)if(map[n].Height(p,out float y))return y;
            return -10000;
        }
        float post=0,max=0,avg=0,track=0,at=0,offset=0;
        int total=0,holes=0;
        for(int i=0;i<Long.NewGates;i++){
            foreach(bool shelf in new[]{false,true}){
                if(shelf&&!Long.Split(i))continue;
                int s=Long.Gate(i);
                for(int side=-1;side<=1;side+=2){
                    var foot=Long.At(s,Long.Lane(i,shelf)+side*SnowBowl.Wide);
                    post=Max(post,Abs(foot.y-Surface(foot,s)));
                    flags++;
                }
            }
        }
        for(int j=0;j<=2*(NorthPiste.End-5);j++){
            float s=.5f*j;
            for(int k=-5;k<=7;k++){
                float x=k==7?Long.Track(s,true):k==6?Long.Track(s):k*5;
                var p=Long.At(s,x);
                float y=Surface(p,s);
                if(y<0){holes++;continue;}
                float error=Abs(p.y-y);
                worst=Min(worst,y-ground.Height(p.x,p.z));
                if(k>=6)track=Max(track,error);
                if(error>max){max=error;at=s;offset=x;}
                total++;avg+=error;
            }
        }
        var legacy=new List<Triangle>();
        var end=Long.At(NorthPiste.Join);
        Bowl.Capture(ground.Height,-36,64,close,true).Triangles((a,b,c)=>{
            if(Vector3.Dot(a-end,Long.Down(NorthPiste.Join))< -16)legacy.Add(new Triangle(a,b,c));
        });
        float splice=0,gap=0,edge=-1e4f;
        int count=0;
        for(int j=-440;j<=-200;j++)for(int x=-25;x<=25;x++){
            float s=NorthPiste.Join+j*.1f;
            var p=Long.At(s,x);
            float y=Surface(p,s),h=-1e4f;
            foreach(var t in legacy)if(t.Height(p,out h))break;
            float result=Max(y,h);
            splice=Max(splice,Abs(result-p.y));
            if(result<0)gap++;
            if(j==-220)edge=Max(edge,y-h);
            count++;
        }
        Require(holes==0&&invalid==0&&inverted==0&&skirt>0&&start>0&&worst>.14f,"surface");
        Require(gap==0&&splice<.10f&&edge<0&&post<.10f,"splice");
        Require(!close||track<.03f&&max<.06f,"contact");
        WriteLine($"Join {count} samples uncovered={gap}, max |mesh-contact|={splice:F4}m, terminal edge {edge:F4}m under original.");
        WriteLine($"{(close?"near":"far")} {built:F2}ms v={verts}, triangles={skin}+{postTris}, bad={invalid}, inverted={inverted}, min area x2={area:F5}, skirt/start={skirt:F3}/{start:F3}");
        WriteLine($"flags {flags} max foot error {post:F4}, holes {holes}/{total}, clear={worst:F4}, ski mean={avg/total:F4} max={max:F4} at {at}/{offset:F1}, track={track:F4}");
    }
}
