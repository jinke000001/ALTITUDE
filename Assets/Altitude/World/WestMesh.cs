using System;
using UnityEngine;
using static UnityEngine.Mathf;
using static Altitude.WestSlope;
using static Altitude.Geometry;

namespace Altitude
{
    public sealed partial class WestRide
    {
        public const int Sections=44;
        public float PatchEdge(int n)=>Lerp(Exit,Seam,n/(float)Sections);
        public float Shoulder(float s)
        {
            float k=Abs(Curvature(s,1.2f));
            k=Max(k,Abs(Curvature(s+1,1)));
            k=Max(k,Abs(Curvature(s-1,1)));
            return Min(Clamp(.74f/Max(k,.01f),4.6f,14.3f),Lerp(11.25f,14.3f,Mix(s,28,48)));
        }
        internal Vector3 Soil(float s,float x,float width,Func<float,float,float> terrain)
        {
            return Finish(s,x,width,terrain,Point(s,x,0,true),Edge(s,x));
        }
        Vector3 Finish(float s,float x,float width,Func<float,float,float> terrain,Vector3 p,float edge)
        {
            float mix=Mix(edge,.28f,3);
            p.y+=mix*(.117f*Sin(.84f*s+x*1.67f)+.086f*Cos(.69f*x-s*1.51f));
            float fringe=Mix(Abs(x),Max(3.3f,width-5.2f),width);
            if(fringe>0)p.y=Lerp(p.y,terrain(p.x,p.z)-1.42f,fringe);
            if(Junction(s)){
                float y=LegacyFoot(p,s>Seam-70,out float lateral);
                if(Abs(lateral)<4)p.y=Min(p.y,y-.11f*(1-Mix(Abs(lateral),1.3f,4)));
            }
            // Submerge both ends into the existing trail at the two tangencies.
            p.y-=.17f*(1-Window(s,Exit,Exit+9,Seam-9,Seam));
            return p;
        }
        public Geometry SoilPatch(int index,bool close,Func<float,float,float> terrain)
        {
            var g=new Geometry();
            int half=close?13:7,n=close?91:40;
            for(int i=0;i<=n;i++){
                float s=Lerp(PatchEdge(index),PatchEdge(index+1),i/(float)n);
                float width=Shoulder(s);
                var centre=At(s);var side=Side(s);
                float baseY=centre.y+Rolls(s),turn=Curvature(s,3),split=Rail(s);
                float inner=DirtLine(s),outer=WoodLine(s);
                float a=Half(s),b=Lerp(2.4f,1.85f,split);
                float lip=3.86f*Window(s,Creek+19,Creek+24,Creek+78,Creek+85);
                for(int j=-half;j<=half;j++){
                    float t=j/(float)half;
                    float x=t*width*(.60f+.40f*t*t);
                    float edge=Min(Abs(x-inner)-a,Abs(x-outer)-b+lip);
                    float rough=Mix(edge,-.85f,2.62f);
                    var p=centre+side*x;
                    p.y=Junction(s)||!OnLoop(s)?Ground(s,x,true):Profile(s,x,baseY,turn,split);
                    p=Finish(s,x,width,terrain,p,edge);
                    float slab=Window(s,Slab+9,Slab+25,Slab+74,Slab+98)*Mix(x,-1.48f,1.7f);
                    float creek=Window(s,Creek+19,Creek+31,Creek+70,Creek+86)*Mix(x,-1.5f,1.5f);
                    float bank=Window(s,Creek+22,Creek+30,Creek+72,Creek+81)*Window(x,-1.87f,-.74f,.17f,1.93f);
                    float grey=(1.02f-.28f*rough)*(1-.41f*creek)*(1-bank*.39f);
                    var tint=new Color(grey*(1-.19f*slab),grey*(1-.04f*slab),grey*(1+.10f*slab),1-slab);
                    int id=g.V(p,tint,edge,x-Lerp(inner,outer,Mix(x,-1.7f,1.1f)));
                    int row=2*half+1;
                    if(i>0&&j>-half)g.Q(id-row-1,id-1,id,id-row);
                }
            }
            return g;
        }
        public Geometry StreamDeck(bool close,out Geometry legs)
        {
            var g=new Geometry();legs=new Geometry();
            int n=close?226:54;
            Vector3 Spot(float s,float x)
            {
                x+=WoodLine(s);
                var q=At(s)+Side(s)*x;
                q.y=Deck(s,x);return q;
            }
            for(int k=0;k<n;k++){
                float s=Creek+19+66f*k/n;
                float a=s+(close?.006f:0);
                float b=Creek+19+66f*(k+1)/n-(close?.006f:0);
                float half=WoodHalf+.039f*Sin(k*2.814f);
                var l=Spot(a,-half);var r=Spot(a,half);
                var ll=Spot(b,-half);var rr=Spot(b,half);
                var tint=Color.Lerp(C(0xB9AC9C),C(0xFFF6EA),.56f+.32f*Sin(k*3.68f)+.115f*Cos(k*.352f));
                // Cut each board from another part of the cedar. Keep the
                // colour of both ends on a single strip of the same grain.
                float u=Repeat(k*.381966f+.14f*Cos(k*.74f),1);
                float v=.014f+.855f*Repeat(k*.75488f+.06f*Sin(k*.13f),1);
                float u1=u+(k%3==0?-1:1)*(1.28f+.12f*Cos(k*.41f));
                int j=g.V(l,tint,u,v);
                g.V(ll,tint,u,v+.097f);g.V(rr,tint,u1,v+.097f);g.V(r,tint,u1,v);
                g.Q(j,j+1,j+2,j+3);
                var lower=Vector3.down*.137f;
                legs.Quad(l+lower,ll+lower,ll,l,C(0x75503D));
                legs.Quad(r+lower,r,rr,rr+lower,C(0x775544));
                if(!close)continue;
                legs.Quad(l+lower,l,r,r+lower,C(0x714533));
                if(k%12!=0)continue;
                for(int dir=-1;dir<=1;dir+=2){
                    var top=Spot(s,dir*.98f);
                    var foot=top;
                    foot.y=Min(top.y-.39f,Ground(s,WoodLine(s)+dir*.98f,true)-.62f);
                    legs.Tube(foot,top,.147f,.14f,C(0x6A4A39),7,false);
                    // Both longitudinal sleepers run from bent to bent.
                    float stop=Min(Creek+85,s+12*66f/n);
                    var strut=Spot(stop,dir*.98f);
                    var sill=Vector3.down*.263f;
                    legs.Beam(top+sill,strut+sill,.213f,.279f,C(0x8B6545));
                    if(dir<0)legs.Beam(Spot(s,-1.31f)+sill,Spot(s,1.31f)+sill,.21f,.255f,C(0x845735));
                    if(foot.y<top.y-2.1f&&stop-s>1)
                        legs.Beam(top+Vector3.down*1.51f,Spot(s+.93f,dir*.98f)+sill,.134f,.15f,C(0x745039));
                }
            }
            return g;
        }
        public Geometry Runoff()
        {
            var water=new Geometry();
            const int n=192,half=12;
            for(int i=0;i<=n;i++){
                float s=Creek+23+58f*i/n;
                float u=Window(s,Creek+23,Creek+31,Creek+71,Creek+81);
                float mid=WoodLine(s)+.41f*Sin(s*.22f);
                for(int k=-half;k<=half;k++){
                    float t=k/(float)half,x=mid+t*(4.46f+.19f*Cos(.52f*s));
                    var p=Point(s,x,0,true);
                    float blend=u*(1-Mix(Abs(t),.73f,1));
                    float rough=.049f*Cos(s*2.45f+x*3.12f)+.038f*Sin(s*4.33f-x*1.98f);
                    float top=Min(Deck(s,x)-.63f,At(s).y-.81f+.082f*Sin(.73f*s)+rough);
                    p.y=Min(top,p.y-.42f+2.78f*blend);
                    int id=water.V(p,Color.white,t,s-Creek);
                    const int width=2*half+1;
                    if(k!=-half&&i>0)water.Q(id-width-1,id-1,id,id-width);
                }
            }
            return water;
        }
    }
}
