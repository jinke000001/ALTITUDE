using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Altitude
{
    /// Local terrain stamp. Call once per generated height sample. Preserve the
    /// lake, ski shelf and the east-pass footprint outside the active watershed.
    public static class HeadwaterValley
    {
        const int Cell=256,West=-4352,South=1536,N=21,Depth=44;
        struct Strip
        {
            public float x,z,dx,dz,inv,s;
            public bool high;
        }
        static readonly List<Strip>[] Tiles=new List<Strip>[N*Depth];
        static HeadwaterValley()
        {
            for(int j=0;j<=1;j++)
            for(int i=0;i<HeadwaterLine.Count-1;i++){
                float s=HeadwaterLine.Join+i*HeadwaterLine.Step;
                if(j==1&&(s<HeadwaterLine.Fork-20||s>HeadwaterLine.Merge))continue;
                var a=j==1?HeadwaterLine.Centre(s,true):HeadwaterLine.River(s);
                var b=j==1?HeadwaterLine.Centre(s+HeadwaterLine.Step,true):HeadwaterLine.River(s+HeadwaterLine.Step);
                var d=b-a;
                var segment=new Strip{x=a.x,z=a.z,dx=d.x,dz=d.z,inv=1/(d.x*d.x+d.z*d.z),s=s,high=j==1};
                float reach=j==1?590:880;
                int x0=Max(0,FloorToInt((Min(a.x,b.x)-West-reach)/Cell));
                int z0=Max(0,FloorToInt((Min(a.z,b.z)-South-reach)/Cell));
                int x1=Min(N-1,FloorToInt((Max(a.x,b.x)-West+reach)/Cell));
                int z1=Min(Depth-1,FloorToInt((Max(a.z,b.z)-South+reach)/Cell));
                for(int v=z0;v<=z1;v++)for(int u=x0;u<=x1;u++){
                    int n=v*N+u;
                    (Tiles[n]??=new List<Strip>()).Add(segment);
                }
            }
        }
        static float Smooth(float value,float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,value));
        static void Nearest(float x,float z,out float s,out float d,out float highS,out float highD)
        {
            s=highS=0;d=highD=1e9f;
            int a=FloorToInt((x-West)/Cell),b=FloorToInt((z-South)/Cell);
            if(a<0||a>=N||b<0||b>=Depth)return;
            var cell=Tiles[b*N+a];
            if(cell==null)return;
            foreach(var edge in cell){
                float u=x-edge.x,v=z-edge.z;
                float t=Clamp01((u*edge.dx+v*edge.dz)*edge.inv);
                u-=edge.dx*t;v-=edge.dz*t;
                float dd=u*u+v*v;
                if(edge.high){if(dd<highD){highD=dd;highS=edge.s+t*HeadwaterLine.Step;}}
                else if(dd<d){d=dd;s=edge.s+t*HeadwaterLine.Step;}
            }
            d=Sqrt(d);highD=Sqrt(highD);
        }
        internal static bool Near(float x,float z)
        {
            if(z<1940||z>11900||x>790||x< -3600)return false;
            Nearest(x,z,out _,out float d,out _,out float highD);
            return d<224||highD<136||SaddleStation.AtShelf(x,z);
        }
        internal static bool OnDryBank(float x,float z,float y)
        {
            if(z<=1940)return true;
            Nearest(x,z,out float s,out float d,out _,out _);
            return d>HeadwaterLine.HalfWidth(s)+12&&y>HeadwaterLine.Level(s)+4;
        }
        public static float Water(float x,float z)
        {
            if(z<=1940)return LakeShore.Surface(x,z);
            Nearest(x,z,out float s,out float d,out _,out _);
            return d<HeadwaterLine.HalfWidth(s)+2?HeadwaterLine.Level(s):-10000;
        }
        public static float Sculpt(float x,float z,float baseY)
        {
            if(z<=1690||x>=800||x<=-4200||z>=12550||x<=-440&&z<=4110)return baseY;
            Nearest(x,z,out float s,out float d,out float highS,out float highD);
            if(d>=875&&highD>=575)return baseY;
            float area=Smooth(z,1690,1900)*Smooth(z,12550,11800)*Smooth(x,800,620)*Smooth(x,-4200,-3700);
            area*=Max(Smooth(x,-440,-285),Smooth(z,4110,4550));
            float level=HeadwaterLine.Level(s),width=HeadwaterLine.HalfWidth(s);
            if(z<1940){
                // Meet the existing sheet at its exact last cross section.
                float oldX=27*Sin(z*.0104f)+5*Sin(z*.026f);
                float oldWidth=45+15*Sin(z*.0086f)+11*Sin(z*.021f)+5*Sin(z*.041f);
                d=Abs(x-oldX);level=65+(z-415)*.128f;width=oldWidth;
            }
            float fold=Sin(x*.009f+z*.003f)+Sin(z*.017f-x*.004f)*.48f+Cos(x*.033f+z*.021f)*.25f;
            float flank=Max(0,d-width);
            float rock=Sin(x*.054f-z*.023f)*3.4f+Cos(z*.085f+x*.021f)*2.7f;
            float channel=level+Max(-15,(d-width)*.51f)+Max(0,flank-58)*(.56f+.19f*fold);
            channel+=Smooth(flank,7,67)*(rock+9*fold);
            // Keep the surveyed waterline, then roll the flanks into the
            // watershed over hundreds of metres. High-pass spurs have their
            // own shoulder, so their saddle cannot jump to the summit.
            float spine=Sin(x*.0063f+z*.0028f)+.62f*Sin(z*.0069f-x*.0042f);
            float upland=Max(baseY,404+(z-1940)*.108f+59*spine+97*Abs(Sin(z*.0024f-x*.0017f)));
            float slope=level+Max(0,d-width-43)*(.91f+.078f*spine)+18*fold;
            float bank=Lerp(channel,slope,Smooth(d,119,264));
            float height=Lerp(bank,upland,Smooth(d,176,725));
            if(highD<575){
                float split=HeadwaterLine.Divide(highS);
                float ridge=HeadwaterLine.Level(highS)+split*92;
                float bench=ridge+Max(0,highD-50)*(.48f+.13f*fold);
                float ramp=ridge+Max(0,highD-78)*(.81f+.081f*spine)+11*fold;
                float cap=Lerp(bench,ramp,Smooth(highD,117,235));
                height=Lerp(height,Min(height,cap),Smooth(highD,575,156)*Smooth(split,.03f,.32f));
            }
            area*=Smooth(d,875,466);
            return SaddleStation.Shelf(x,z,Lerp(baseY,height,area));
        }
    }
}
