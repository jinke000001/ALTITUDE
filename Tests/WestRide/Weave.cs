using UnityEngine;
using Altitude;
using static UnityEngine.Mathf;
using System;
using System.Collections.Generic;
using static System.Console;

partial class Probe
{
    sealed class Cover
    {
        struct Face
        {
            public Vector3 a,u,v;
            public float inv;
            public Face(Vector3 p,Vector3 q,Vector3 r){
                a=p;u=q-p;v=r-p;
                inv=1/(u.x*v.z-u.z*v.x);
            }
            public float Height(Vector3 p)
            {
                var d=p-a;
                float f=(d.x*v.z-d.z*v.x)*inv;
                float g=(d.z*u.x-d.x*u.z)*inv;
                if(f<-.0002f||g<-.0002f||f+g>1.0002f)return -1e5f;
                return a.y+f*u.y+g*v.y;
            }
        }
        readonly Dictionary<int,List<Face>> grid=new();
        static int Cell(float x)=>FloorToInt(x*.2f);
        public void Add(Geometry geo)
        {
            geo.Triangles((a,b,c)=>{
                var t=new Face(a,b,c);
                if(!float.IsFinite(t.inv))return;
                int x0=Cell(Min(a.x,Min(b.x,c.x))),x1=Cell(Max(a.x,Max(b.x,c.x)));
                int z0=Cell(Min(a.z,Min(b.z,c.z))),z1=Cell(Max(a.z,Max(b.z,c.z)));
                for(int i=x0;i<=x1;i++)for(int j=z0;j<=z1;j++){
                    int k=i+512*j;
                    if(!grid.TryGetValue(k,out var list))grid[k]=list=new List<Face>();
                    list.Add(t);
                }
            });
        }
        public float Top(Vector3 p)
        {
            int k=Cell(p.x)+512*Cell(p.z);
            if(!grid.TryGetValue(k,out var list))return -1e5f;
            float h=-1e5f;
            foreach(var t in list)h=Max(h,t.Height(p));
            return h;
        }
    }
    static void Overlay(float[] field,WestCut.Treeline limit)
    {
        var path=PathLong;
        var fresh=new Cover();
        var deck=new Cover();
        float Terrain(float x,float z)=>Height(new Vector3(x,0,z),field);
        float excess=-1e5f;Vector3 worst=default;int overCeiling=0;
        int points=0;
        void Check(Vector3 p){
            if(p.x<=-700){
                if(p.y-Height(p)>0)overCeiling++;
                if(p.y-Height(p)>excess){excess=p.y-Height(p);worst=p;}points++;
            }
        }
        for(int n=0;n<WestRide.Sections;n++){
            var g=path.SoilPatch(n,true,Terrain);
            fresh.Add(g);
            g.Triangles((a,b,c)=>{Check(a);Check(b);Check(c);});
        }
#if LIVE_FORK
        var wood=Native(7);Creek();
#else
        var wood=path.StreamDeck(true,out var legs);
#endif
        deck.Add(wood);
        wood.Triangles((a,b,c)=>{Check(a);Check(b);Check(c);});
        for(int i=65;i<path.Seam-75;i++)for(int j=-12;j<=12;j+=2){
            var p=path.Point(i,j);
            p.y=Min(p.y,Height(p,field));
            float h=limit.Cap(p,18.8f);
            if(h>5)Check(p+Vector3.up*h);
        }
        WriteLine($"West surface above original {excess:F4} m worst at {worst}, {overCeiling}/{points} samples including capped tree tops.");
        Require(overCeiling==0,"plank, soil or capped estimate above western skyline");
        excess=-1e5f;points=overCeiling=0;
        var forest=new Canopy(new Studio());
        int cards=0,trunks=0,batches=0;
        forest.Collect=(geo,kind)=>{
            if(geo.Count>0)batches++;
            geo.Triangles((a,b,c)=>{Check(a);Check(b);Check(c);if(kind<0)trunks++;else cards++;});
        };
        var world=new Highlands{trees=forest,land=new Valley{Sample=Terrain}};
        for(int i=0;i<WestRide.Sections;i++)path.Plant(i,world,limit);
        WriteLine($"Real canopy foliage {cards} trunk {trunks}, {batches} batches. West vertex height excess {excess:F3}m at {worst}, {overCeiling}/{points}.");
        Require(overCeiling==0,"west crown above original survey");
#if LIVE_FORK
        // Sample centre and edges of the rideable surfaces against actual,
        // transformed triangles of near field rock and root batches.
        var hazards=new Cover();int stems=0,foliage=0,rocks=0;
        excess=-1e5f;points=overCeiling=0;
        hazards.Add(Native(1));hazards.Add(Native(2));
        foreach(int id in new[]{1,2,8}){
            Native(id).Triangles((a,b,c)=>{Check(a);Check(b);Check(c);if(id==1)rocks++;else if(id==2)stems++;else foliage++;});
        }
        WriteLine($"Extra foliage {foliage} stems {stems} rocks {rocks}. Skyline {excess:F3}m at {worst}, {overCeiling}/{points}.");
        using var encroach=CSV("rocks","long,right,s,x,clearance");
        int overlap=0,attempts=0;
        foreach(var route in new[]{Short,path}){
            int range=route==Short?130:1310;
            for(int n=0;n<range*5;n++){
                float s=n*.2f;
                if(s>115&&s<390||s>580&&s<1110)continue;
                for(int lane=0;lane<(route.Rail(s)>.015f?2:1);lane++){
                    float mid=lane>0?route.WoodLine(s):route.DirtLine(s);
                    float half=lane==0?route.Half(s)-.20f:(route.Board(s)?1.38f:1.67f);
                    for(int col=-8;col<=8;col++){
                        float x=mid+col*.125f*half;
                        var pos=route.Point(s,x);
                        float protrude=hazards.Top(pos)-pos.y;
                        if(protrude>.047f){
                            overlap++;
                            encroach.WriteLine($"{route==path},{lane},{s:F1},{x:F2},{protrude:F3}");
                        }
                        attempts++;
                    }
                }
            }
        }
        WriteLine($"Rocks or trunks through riding line {overlap}/{attempts}.");
        Require(overlap==0&&overCeiling==0,"saddle or creek overlap");
#endif
        using var audit=CSV("joins","noise,old,s,x,legacy,loop,deck,offset");
        foreach(float noise in new[]{0,.5f,1}){
            var former=new Cover();
            var strip=new Capture{land=new Valley{Sample=Terrain},path=Base,noiseLevel=noise};
            for(float m=-21;m<143;m+=42)former.Add(strip.BuildBed(m,m+42));
            float over=0,under=0,oldExcess=0,peak=0,xpeak=0;
            int joints=0,slots=0,raw=0;
            for(int i=0;i<path.Seam*2;i++){
                float s=i*.5f;
                if(noise!=.5f&&s>125&&s<path.Seam-135)continue;
                for(int j=0;j<3;j++){
                    bool old=j==2;
                    if(old&&s>143||j==1&&path.Rail(s)<.05f)continue;
                    float line=j==0?path.DirtLine(s):j==1?path.WoodLine(s):0;
                    for(int v=-4;v<=4;v++){
                        float x=line+v*.29f;
                        var p=old?Base.Point(s,x):path.Point(s,x);
                        float a=former.Top(p),b=fresh.Top(p),c=deck.Top(p);
                        float offset=Max(Max(a,b),c)-p.y;
                        if(path.OnPlank(s,x)&&c<0){slots++;continue;}
                        if(Abs(offset)>.05f)audit.WriteLine($"{noise},{old},{s},{x:F3},{a:F3},{b:F3},{c:F3},{offset:F4}");
                        if(old)oldExcess=Max(oldExcess,b-p.y);
                        if(Abs(offset)>Max(over,under)){peak=s;xpeak=x;}
                        over=Max(over,offset);under=Max(under,-offset);
                        if(s<82||s>path.Seam-82)joints++;
                        raw++;
                    }
                }
            }
            Require(over<.035f&&under<.05f&&oldExcess<.01f,"old and new bands disagree");
                WriteLine($"Mesh overlap: noise={noise} {raw} samples incl {joints} at seams, {slots} slat gaps counted separately, top={over:F4}, low={under:F4} peak={peak:F2}/{xpeak:F2}, intrusion on short={oldExcess:F4}.");
        }
    }
    static void Resets()
    {
        var p=PathLong;
        using var log=CSV("restart","keys,wood,step,where,after,speed,woodBefore,woodAfter,previous,best");
        foreach(bool keys in new[]{false,true})foreach(bool wood in new[]{false,true}){
            var bike=new BikeMotion(p);int next=0,tick=0,held=0,stalls=0;
            float turn=0,push=0,brake=0,pitch=0;
            var markers=new[]{6,22,47,139,289,450,455,469,514,522,813,823,939,1158,1179,1205,1244,1298,1433,1628,1771,2030,2160,2386,2623,2752,2917,2990,3102,3132,3155,3181,3189,3280,3297,3334,3350,3420,3700,3853};
            int wait=0,stopped=0;
            while(bike.S<p.Length&&tick<120*1000){
                if(!keys||tick%12==0)BikePilot.Read(bike,p,wood,out turn,out push,out brake,out pitch,keys);
                if(next<markers.Length&&bike.S>=markers[next]){
                    float prev=bike.S,prior=bike.Longest;
                    bool state=bike.Wood;
                    bike.Reset(true);next++;held=0;
                    Require(bike.S<=prev&&bike.Speed<=5.4f&&bike.Speed>=0&&bike.Longest==prior&&bike.Air==0&&bike.Pump==0&&bike.Turn==0,"rescue state");
                    log.WriteLine($"{keys},{wood},{next},{prev:F2},{bike.S:F2},{bike.Speed},{state},{bike.Wood},{prior:F2},{bike.Longest:F2}");
                    if(next%4==0||next==1||next==29||next==30)wait=360;
                }
                if(wait>0){wait--;brake=1;turn=0;push=0;if(wait==0&&bike.Speed==0)stopped++;}
                if(wait==0&&bike.Speed<.1f&&brake<.5f){held++;if(held==240)stalls++;}else held=0;
                bike.Step(1f/120,turn,push,brake,pitch,keys);tick++;
            }
            WriteLine($"Recover {keys}/{wood}: {next} rescues, {stopped} stops, {stalls} stuck. s={bike.S:F2}, t={tick/120f:F2}.");
            Require(bike.S==p.Length&&next==markers.Length&&stalls==0,"restart at branch/steep slope");
        }
    }
}
