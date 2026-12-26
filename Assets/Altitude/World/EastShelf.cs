using UnityEngine;
using System.Collections.Generic;

namespace Altitude
{
    // Cross-sections on the east plateau. The coarse field blends several
    // switchbacks, the last few metres are cut from the exact wheel centreline.
    public sealed class EastShelf
    {
        public readonly EastPath Path;
        public PassSurface Ground {get;private set;}=new PassSurface();
        public void Done()=>Ground=null;
        public string Audit {get;private set;}
        public void Check()
        {
            if(RunEvidence.Arg("-altGrid")!="1")return;
            float clearance=float.PositiveInfinity,worst=0,across=0;
            int n=0,blocked=0,miss=0;
            for(int t=Start*2;t<=End*2;t++){
                float s=.5f*t;
                for(int k=-5;k<=5;k++){
                    var p=Path.Point(s,.992f*k);
                    float y=Ground.Height(p.x,p.z);
                    if(float.IsInfinity(y)){miss++;continue;}
                    float margin=p.y-y;
                    if(margin<.08f)blocked++;
                    if(margin<clearance){worst=s;across=.992f*k;clearance=margin;}
                    n++;
                }
            }
            Audit=$"samples={n} missing={miss} low={blocked} min={clearance:F3} s={worst:F1} across={across:F2}";
        }
        public const int Start=-80,End=(int)EastRoute.Offset-80;
        const int Pitch=24,West=336,South=-1590,Cols=233,Rows=319,Span=8;
        const int Steps=(End+160)/Span+1;
        readonly float[] coverage=new float[Cols*Rows];
        readonly float[] surface=new float[Cols*Rows];
        readonly List<int>[] cells=new List<int>[Cols*Rows];
        readonly Vector3[] points=new Vector3[Steps+1];
        static float Fade(float v,float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,v));
        public EastShelf(MountainPath approach)
        {
            Path=new EastPath(approach);
            for(int n=0;n<points.Length;n++){
                float s=n*Span-160;
                var p=points[n]=Path.Point(s);
                if((n&1)==0)Ground.Cover(p,p.y<680&&p.x>1240?228:94);
                int col=(int)((p.x-West)/Pitch),row=(int)((p.z-South)/Pitch);
                int radius=29;
                for(int j=Mathf.Max(0,row-radius);j<Rows&&j<=row+radius;j++){
                    float dz=South+j*Pitch-p.z;
                    for(int k=Mathf.Max(0,col-radius);k<Cols&&k<=col+radius;k++){
                        float dx=West+k*Pitch-p.x;
                        float d=dx*dx+dz*dz;
                        if(d>670*670)continue;
                        int i=j*Cols+k;
                        float reach=1-d/(670f*670);
                        float fall=8400f/(8400+d);
                        float w=reach*reach*fall*fall;
                        // The valley faces south-west. Adjacent switchbacks
                        // share a continuous shoulder, even at a drainage divide.
                        coverage[i]+=w;
                        surface[i]+=w*(p.y+dx*.38f+dz*.087f);
                        if(d<153*153&&n<Steps){
                            var cell=cells[i]??=new List<int>(34);
                            cell.Add(n);
                        }
                    }
                }
            }
            for(int i=0;i<surface.Length;i++)if(coverage[i]>0){
                surface[i]/=coverage[i];
                coverage[i]=Fade(coverage[i],.002f,.174f);
            }
        }

        bool Grid(float x,float z,out int index,out float u,out float v)
        {
            float a=(x-West)/Pitch,b=(z-South)/Pitch;
            index=0;u=v=0;
            if(a<0||a>=Cols-1||b<0||b>=Rows-1)return false;
            int i=(int)a,j=(int)b;
            index=j*Cols+i; u=a-i;v=b-j;
            return true;
        }
        static float Bilinear(float[] table,int k,float u,float v)=>
            Mathf.LerpUnclamped(Mathf.LerpUnclamped(table[k],table[k+1],u),
                Mathf.LerpUnclamped(table[k+Cols],table[k+Cols+1],u),v);

        float Nearest(float x,float z,int index,out float chain,out float y)
        {
            var list=cells[index];
            float best=125*125;
            chain=0;y=0;
            if(list==null)return 125;
            for(int l=0;l<list.Count;l++){
                int n=list[l];
                var a=points[n]; var b=points[n+1];
                float dx=x-a.x,dz=z-a.z,ax=b.x-a.x,az=b.z-a.z;
                float t=Mathf.Clamp01((dx*ax+dz*az)/(ax*ax+az*az));
                dx-=t*ax;dz-=t*az;
                float d=dx*dx+dz*dz;
                if(d>=best)continue;
                best=d;chain=(n+t)*Span-160;y=a.y+(b.y-a.y)*t;
            }
            return Mathf.Sqrt(best);
        }
        public float Distance(float x,float z)
        {
            if(!Grid(x,z,out var i,out var u,out var v))return 125;
            return Nearest(x,z,i+(u>.5f?1:0)+(v>.5f?Cols:0),out _,out _);
        }
        public float Facing(float s,int side)
        {
            float yaw=Path.Bearing(s);
            return side*(Mathf.Cos(yaw)-.238f*Mathf.Sin(yaw)+.39f*Mathf.Sin(s*.00716f+.41f));
        }
        public float Cut(float x,float z,float natural)
        {
            if(x<521||!Grid(x,z,out var i,out float u,out float v))return natural;
            float cover=Bilinear(coverage,i,u,v);
            if(cover==0)return natural;
            float broad=Fade(x,611,1150);
            float d=Nearest(x,z,i+(u>.5f?1:0)+(v>.5f?Cols:0),out var s,out var y);
            if(broad<=0&&d>=95)return natural;
            float layer=Bilinear(surface,i,u,v);
            float relief=74*(Mathf.PerlinNoise(804+x*.0061f,175+z*.0046f)-.48f)
                +133*(Mathf.PerlinNoise(41+x*.0022f,3+z*.0029f)-.49f);
            float flank=layer-8+relief*Fade(d,8,122);
            float contact=Fade(x,542,710)*(1-Fade(s,End-22,End+4));
            float weight=Mathf.Max(broad,contact*(1-Fade(d,26,95)));
            float hill=Mathf.Lerp(natural,flank,cover*weight);
            if(d>=48)return hill;
            float bench=y-1.12f-Mathf.Max(0,7-d)*.056f;
            if(d>10.4f){
                var foot=Path.Point(s);
                float turn=Path.Bearing(s);
                float xlat=(x-foot.x)*Mathf.Cos(turn)-(z-foot.z)*Mathf.Sin(turn);
                float across=Facing(s,xlat<0?-1:1);
                float mass=Mathf.PerlinNoise(41f+s*.007f,30.84f+xlat*.012f);
                float rise=Fade(across+.4f*(mass-.5f),-.26f,.71f);
                float stratum=(Mathf.PerlinNoise(x*.082f,z*.068f)-.496f)*2.26f;
                float run=d-10.4f;
                float slope=Mathf.Lerp(-.83f,.63f+mass*.78f,rise);
                bench+=run*slope+Fade(d,10.4f,23)*(stratum*2.6f+9*(mass-.52f));
            }
            float cut=Fade(s,End-28,End+12);
            // Old path already excavates the final shared forty metres.
            return Mathf.Lerp(hill,bench,(1-Fade(d,20f,47f))*(1-cut));
        }
    }
}
