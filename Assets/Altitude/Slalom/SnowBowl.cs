using UnityEngine;

namespace Altitude
{
    /// S follows the horizontal arc of the north bowl. X is metres to the right.
    /// The same continuous surface drives the terrain bed, groomer, rider and eye.
    public sealed partial class SnowBowl
    {
        const int End=1150;
        const float CableOffset=51f;
        const float CableBegin=-22,CableEnd=1140;
        const float Wave=2*Mathf.PI/End;
        static readonly Vector3 origin=new Vector3(-685,583,1765);
        static readonly Vector3 axis=new Vector3(184,0,-1099).normalized;
        static readonly Vector3 lateral=Vector3.Cross(Vector3.up,axis);
        readonly Vector3[] line=new Vector3[End+1],side=new Vector3[End+1];
        static readonly int[] gates={87,152,217,288,369,449,525,596,675,742,816,884,952,1029,1100};
        static readonly float[] centre={7,-5.5f,6,-7,7,-6.5f,5,-7,6,-6,7,-6.5f,4,-6,5};
        static readonly int[] lips={332,630,1005};
        public float Length=>End;
        public int GateCount=>gates.Length;
        public int Gate(int n)=>gates[n];
        public float Lane(int n)=>centre[n];
        public const float Tight=1.85f, Wide=5.5f;

        public SnowBowl()
        {
            // Two long bends reveal the valley, fold behind a ridge and emerge
            // above the lift station. The mean horizontal projection is 1114.30 m.
            double x=origin.x,z=origin.z;
            for(int i=0;i<=End;i++){
                line[i]=new Vector3((float)x,0,(float)z);
                float a=Bend(i);
                side[i]=lateral*Mathf.Cos(a)-axis*Mathf.Sin(a);
                a=Bend(i+.5f);
                var next=axis*Mathf.Cos(a)+lateral*Mathf.Sin(a);
                x+=next.x;z+=next.z;
            }
        }
        static float Bend(float s)
        {
            float t=s*2*Wave-.72f;
            return .34785f*Mathf.Sin(t)+.065f*Mathf.Sin(2*t);
        }
        static float Blend(float v,float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,v));
        public float Track(float s)
        {
            int i=0;while(i<gates.Length&&s>gates[i])i++;
            float start=i==0?0:gates[i-1],end=i==gates.Length?End:gates[i];
            return Mathf.SmoothStep(i==0?0:centre[i-1],i==gates.Length?0:centre[i],(s-start)/(end-start));
        }
        // Analytic derivatives prevent false launches on 5 m terrain cells.
        // Each lip is a shallow, rounded wind roll. The packed crown adds pop.
        static float Elevation(float s)
        {
            if(s>End){
                float stop=Mathf.Min(s-End,19);
                return 262-.22289f*stop+.00586f*stop*stop;
            }
            float t=s*Wave,k=Mathf.Clamp01((s-1090)/60);
            float y=583-(325.32f/End)*s-.053f/(3*Wave)*Mathf.Sin(3*t)
                     -.031f/(5*Wave)*Mathf.Sin(5*t)-.024f/(2*Wave)*(1-Mathf.Cos(2*t))+4.32f*k*k;
            foreach(int lip in lips)
                if(Mathf.Abs(s-lip)<22)y+=.245f*(1+Mathf.Cos((s-lip)*Mathf.PI/22));
            return y;
        }
        public float Grade(float s)
        {
            if(s>End)return Mathf.Max(0,.22289f-.01172f*(s-End));
            float t=s*Wave;
            float grade=325.32f/End+.053f*Mathf.Cos(3*t)+.031f*Mathf.Cos(5*t)
                      +.024f*Mathf.Sin(2*t)-.144f*Mathf.Clamp01((s-1090)/60);
            foreach(int lip in lips)
                if(Mathf.Abs(s-lip)<22)grade+=.245f*Mathf.PI/22*Mathf.Sin((s-lip)*Mathf.PI/22);
            return grade;
        }
        public float Launch(float s,float x,float speed)
        {
            foreach(int lip in lips)if(s>=lip&&s<lip+1)
                return 2.78f*Blend(speed,13,25)*(1-Blend(Mathf.Abs(x-Track(s)),2,4.6f));
            return 0;
        }
        static float Flank(float s,float x)
        {
            float d=Mathf.Abs(x);
            float roll=.006f*Mathf.Sin(s*.017f-.32f);
            float lip=Blend(d,17,30)*(.84f+.22f*Mathf.Sin(s*.052f+x*.09f));
            float shoulder=Mathf.Max(0,d-26);
            float cut=.123f+.055f*Mathf.Cos(s*.028f-x*.024f)+.036f*Mathf.Sin(s*.081f+x*.115f);
            float banking=s>End?Blend(s,End+10,End+18)*(.58f+.27f*Mathf.Cos(x*.36f)):0;
            return x*roll+lip+shoulder*cut+banking;
        }
        void Frame(float s,out Vector3 p,out Vector3 r)
        {
            int i=s<=0?0:s>=End?End-1:(int)s;
            p=line[i]+(line[i+1]-line[i])*(s-i);
            r=side[i]+(side[i+1]-side[i])*Mathf.Clamp01(s-i);
        }
        public Vector3 At(float s,float x=0)
        {
            Frame(s,out var p,out var r);
            p+=r*x;
            p.y=Elevation(s)+Flank(s,x);
            return p;
        }
        public Vector3 Right(float s){Frame(s,out _,out var r);return r;}
        public Vector3 Down(float s){var r=Right(s);return new Vector3(-r.z,0,r.x);}

        // Project by the tangent, then correct for curvature. Height is never
        // queried recursively. Outside the narrow north-west strip no work is done.
        bool Project(float x,float z,out float s,out float offset)
        {
            s=offset=0;
            if(x< -896||x> -342||z<552||z>1920)return false;
            var q=new Vector3(x,0,z);
            float baseX=Vector3.Dot(q-origin,lateral);
            if(baseX< -130||baseX>180)return false;
            s=Vector3.Dot(q-origin,axis)*(End/1114.3f);
            if(s< -143||s>End+129)return false;
            for(int j=0;j<4;j++){
                Frame(s,out var p,out var r);
                var v=q-p;
                float d=v.z*r.x-v.x*r.z;
                offset=Vector3.Dot(v,r);
                if(Mathf.Abs(d)<.006f||j==3)break;
                float factor=1;
                if(s>0&&s<End){
                    int i=(int)s;
                    var dr=side[i+1]-side[i];
                    factor=Mathf.Clamp(1+offset*(dr.z*r.x-dr.x*r.z),.48f,1.52f);
                }
                s+=d/factor;
            }
            return true;
        }
        public bool OnPiste(float x,float z)
        {
            if(!Project(x,z,out var s,out var d))return false;
            if(s>=-55&&s<=End+26&&d>=-55&&d<=52)return true;
            var v=new Vector3(x,0,z)-origin;
            float u=Vector3.Dot(v,axis)/.969f;
            float w=Vector3.Dot(v,lateral)+CableOffset;
            return u>=CableBegin-16&&u<=CableEnd+17&&w>=-17&&w<=8;
        }
        // The old strip carved directly into a slope up to 240 metres taller
        // than the piste. Carry the snow saddle out past the lift and leave a
        // broad descending shoulder toward Redbow. Keep the southern bike run,
        // lower river, northern skyline join and western map boundary intact.
        static float Bowl(float x,float z,float u,float b,float natural)
        {
            float w=Blend(x,-1116,-808)*(1-Blend(x,-284,-132))
                *Blend(z,642,786)*(1-Blend(z,1788,1934));
            if(w<=0)return natural;
            float h=Elevation(u),d=Mathf.Abs(b),depth=Mathf.Max(0,d-46);
            float rug=Blend(d,39,230);
            float roughness=Mathf.Sin(.018f*u+.033f*b)+.41f*Mathf.Sin(.047f*u-.075f*b)
                            +.27f*Mathf.Cos(.091f*u+.097f*b);
            float lift=b>=0?depth*(.094f+.18f*rug): -depth*(.317f+.107f*rug);
            float ceiling=h+3.3f+lift+roughness*(1.72f+11.3f*rug);
            ceiling+=Mathf.Clamp((natural-h)*.055f,-7,9)*rug;
            return Mathf.Lerp(natural,Mathf.Min(natural,ceiling),w);
        }
        public float Ground(float x,float z,float natural)
        {
            if(x< -1116||x> -132||z<553||z>1934)return natural;
            var v=new Vector3(x,0,z)-origin;
            float u=Vector3.Dot(v,axis)/.969f,b=Vector3.Dot(v,lateral);
            natural=Bowl(x,z,u,b,natural);
            if(!Project(x,z,out var s,out var d))return natural;
            float w=Blend(s,-94,-40)*(1-Blend(s,End+8,End+24))*(1-Blend(Mathf.Abs(d),53,110));
            if(w>0)natural=Mathf.Lerp(natural,Elevation(s)+Flank(s,d)-1.06f,w);
            float h=b+CableOffset;
            if(h>10||h< -34||u<CableBegin-52||u>CableEnd+38)return natural;
            float cut=Blend(h,-34,-9)*(1-Blend(h,4,10))*Blend(u,CableBegin-52,CableBegin)*(1-Blend(u,CableEnd,CableEnd+38));
            return Mathf.Lerp(natural,Elevation(u)+1.48f,cut);
        }
    }
}
