using UnityEngine;
using static UnityEngine.Mathf;
using static Altitude.Geometry;
using static Altitude.HeadwaterLine;

namespace Altitude
{
    // Long talus tongues alternate with exposed shingle. Use a private seed
    // so the lake, tree line and village retain their original positions.
    public sealed class Moraine
    {
        readonly System.Collections.Generic.List<(Geometry rocks,int s)> blocks=new();
        readonly PassSurface inlet=new PassSurface();
        public bool Clear(Vector3 p){
            if(p.z<1860||p.z>2490||p.x< -163||p.x>821)return true;
            float x=p.x,z=p.z,y=p.y+.26f;
            return inlet.Height(x,z)<y&&inlet.Height(x-2,z)<y&&inlet.Height(x+2,z)<y
                &&inlet.Height(x,z-2)<y&&inlet.Height(x,z+2)<y;
        }
        public void Plant(Studio studio,Canopy trees,Material stone)
        {
            foreach(var (rocks,station) in blocks){
                trees.Flight?.River(rocks,true);
                RiverProof.Save(studio,rocks,4);
                rocks.Spawn(studio.Root,"河床 • "+station,stone,false);
            }
            Icefall.Build(studio,trees);
        }
        public Moraine()
        {
            var tools=new Talus(83041);
            float R(float min,float max)=>tools.Next(min,max);
            Geometry rocks=null;
            void Submit(int station){
                if(rocks.Count==0)return;
                if(station<=Seam+1200)inlet.IncludeSheet(rocks,true);
                blocks.Add((rocks,station));
            }
            for(int block=(int)Seam;block<End;block+=600){
                rocks=new Geometry();
                for(int sign=-1;sign<=1;sign+=2){
                    for(float s=block+R(0,12);s<Min(block+600,End);s+=R(10,26)){
                        float surge=Sin(s*.0081f+sign*1.7f)+.58f*Sin(s*.029f)+.35f*Cos(s*.073f+sign);
                        float fan=SmoothStep(0,1,InverseLerp(-.63f,1.33f,surge));
                        if(R(0,1)>.24f+fan*.91f)continue;
                        var bank=River(s,sign);
                        var side=(bank-River(s)).normalized;
                        var along=Vector3.Cross(side,Vector3.up)*sign;
                        float scale=R(4.5f,9.3f)*(1+fan*.76f);
                        var color=Color.Lerp(C(0x817C7C),C(0xFDEDD9),R(.43f,.98f));
                        var top=bank+side*R(-3,6)-Vector3.up*R(1,3);
                        tools.Block(rocks,top,new Vector3(scale,scale*R(.47f,1.03f),scale*1.21f),color,R(-19,20),R(-16,13),6);
                        int pieces=1+(int)(fan*3.83f);
                        for(int k=0;k<pieces;k++){
                            float sub=R(.98f,5.4f);
                            var p=bank+along*R(-12,12)-side*R(2,Min(15,HalfWidth(s)*.65f));
                            p.y-=sub*.27f+.52f;
                            tools.Block(rocks,p,new Vector3(sub*1.35f,sub*.69f,sub),color*R(.64f,.99f),R(-14,17),R(-14,16),5);
                        }
                        if(fan>.61f&&R(0,1)>.22f){
                            var bed=bank+side*R(11,29);
                            float rise=R(10,23)*fan;
                            float size=R(10,23);
                            tools.Block(rocks,bed,new Vector3(size,rise*1.26f,1.3f*size),color*1.06f,R(-17,27),R(-24,19),7);
                            if(fan>.86f){
                                bed+=side*(size*.63f)+along*(size*.28f)+Vector3.up*(rise*.5f);
                                tools.Block(rocks,bed,new Vector3(size*1.19f,rise*1.6f,size*1.53f),color,R(-22,24),R(-15,20),7);
                            }
                        }
                    }
                }
                Submit(block);
            }

            // At the head of the trough, calved blue ice lies below the final
            // gate. Tall seracs begin beyond the timing line, facing the lake.
            rocks=new Geometry();
            for(int i=0;i<41;i++){
                float s=R(16550,17140);
                var p=River(s,R(-.92f,.92f));
                float size=R(1.8f,9.6f);
                p.y-=size*.43f;
                tools.Block(rocks,p,new Vector3(size,size*R(.45f,.96f),size*1.63f),C(0xB2EBFF),R(-6,12),R(-13,19),6);
            }
            Submit(Source);
        }
    }
}
