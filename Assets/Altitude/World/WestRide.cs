using UnityEngine;
using static UnityEngine.Mathf;
using static Altitude.WestSlope;

namespace Altitude
{
    // Both races begin at the station. The new trail peels out at the first
    // clearing, then returns to the existing descent in front of the jump.
    public sealed partial class WestRide
    {
        const float Exit=9,Join=84;
        readonly WestSlope old;
        readonly CourseLine loop;
        public readonly float Added;
        public bool Extended=>loop!=null;
        public float Length=>old.Length+Added;
        public float Seam=>Added+Join;
        public WestRide Line=>this;
        public float Choice=>Added+BikeMotion.Choice;
        public WestRide(WestSlope original,bool extended=true)
        {
            old=original;
            if(!extended)return;
            var a=old.Line.At(Exit);var b=old.Line.At(Join);
            loop=new CourseLine(true,a,a+old.Line.Direction(Exit)*6f,
                new Vector3(-533,248,617),new Vector3(-562,249,632),new Vector3(-614,253,656),
                new Vector3(-680,256,643),new Vector3(-730,259,658),new Vector3(-795,263,671),
                new Vector3(-844,264,689),new Vector3(-859,266,730),new Vector3(-828,268,754),
                new Vector3(-745,270,746),new Vector3(-693,274,767),new Vector3(-678,277,814),
                new Vector3(-701,275,855),new Vector3(-744,271,864),new Vector3(-779,266,838),
                new Vector3(-837,264,854),new Vector3(-888,261,892),new Vector3(-961,259,883),
                new Vector3(-1016,254,833),new Vector3(-1035,252,741),new Vector3(-1012,247,661),
                new Vector3(-1033,242,583),new Vector3(-993,237,542),new Vector3(-954,234,553),
                new Vector3(-896,237,582),new Vector3(-840,241,557),new Vector3(-769,245,558),
                new Vector3(-723,244,535),new Vector3(-724,241,490),new Vector3(-775,238,470),
                new Vector3(-831,234,486),new Vector3(-887,230,462),new Vector3(-913,225,409),
                new Vector3(-958,221,397),new Vector3(-1011,218,430),new Vector3(-1050,213,411),
                new Vector3(-1060,207,358),new Vector3(-1042,205,336),new Vector3(-988,207,347),
                new Vector3(-948,212,332),new Vector3(-922,218,280),new Vector3(-877,216,260),
                new Vector3(-860,212,225),new Vector3(-825,208,206),new Vector3(-766,214,219),
                new Vector3(-736,218,251),new Vector3(-749,217,281),new Vector3(-782,214,305),
                new Vector3(-802,217,345),new Vector3(-773,222,368),new Vector3(-712,229,379),
                new Vector3(-658,233,366),new Vector3(-625,229,396),new Vector3(-624,226,439),
                new Vector3(-642,232,487),new Vector3(-631,238,538),
                new Vector3(-595,240,569),new Vector3(-568,244,585),new Vector3(-553,244,586),
                b-old.Line.Direction(Join)*13,b);
            Added=Exit+loop.Length-Join;
        }
        public float Tail(float s)=>s-Added;
        public bool OnLoop(float s)=>Extended&&s>Exit&&s<Seam;
        float Original(float s)=>s<=Exit?s:Tail(s);
        public Vector3 At(float s)=>OnLoop(s)?loop.At(s-Exit):old.Line.At(Original(s));
        public Vector3 Direction(float s,float span=.75f)=>!Extended?old.Line.Direction(s,span):(At(s+span)-At(s-span)).normalized;
        public Vector3 Side(float s)=>!Extended?old.Line.Side(s):Vector3.Cross(Vector3.up,Direction(s)).normalized;
        public float Curvature(float s,float span=2)
        {
            if(!Extended)return old.Line.Curvature(s,span);
            var a=Side(s-span);var b=Side(s+span);
            return (a.z*b.x-a.x*b.z)/(2*span);
        }
        public float Grade(float s,float span=1)=>!Extended?old.Line.Grade(s,span):(At(s+span).y-At(s-span).y)/(span*2);
        static readonly float[] crests={136,244,359,514,644,720,818,929,1054,1122,1308,1412,1550,
            1630,1720,1836,1940,2060,2155,2270,2387,2508,2621,2720,2822,2926,3020,3133};
        public float ToLip(float s)
        {
            if(!Extended)return BikeMotion.ToLip(s);
            foreach(float crest in crests)if(s<crest+2.3f&&crest<Seam-32)return crest-s;
            return BikeMotion.ToLip(Tail(s));
        }
        public float Rolls(float s)
        {
            if(!OnLoop(s))return Rollers(Original(s));
            float y=.043f*Sin(s*.195f)+.058f*Sin(.092f*s+.56f);
            foreach(float crest in crests){
                if(crest>s+13||crest>Seam-32)break;
                if(crest+13<s)continue;
                float h=.58f+.19f*Cos(crest*.082f);
                y+=h*Window(s,crest-11,crest,crest+.7f,crest+9);
            }
            if(s<Exit+18)y=Lerp(Rollers(s),y,Mix(s,Exit,Exit+18));
            if(s>Seam-19)y=Lerp(y,Rollers(Tail(s)),Mix(s,Seam-19,Seam));
            return y;
        }
        // Blue slab at the windthrow and the higher creek planks are optional.
        // The final gate is exactly the original timber fork, in local metres.
        public const float Slab=453,Creek=1175;
        public float Decision(float s)
        {
            if(!Extended||s>=Creek+109)return Choice;
            return s<Slab+109?Slab:Creek;
        }
        public float Ramp(float s)=>s-Decision(s);
        public float Rail(float s)=>OnLoop(s)?Window(Ramp(s),-5,23,75,108):Fork(Original(s));
        public float Half(float s)=>OnLoop(s)?2.47f+.26f*Sin(s*.061f)+.22f*Cos(s*.029f):TrailHalf(Original(s));
        public float DirtLine(float s)=>!OnLoop(s)?Loose(Original(s)):-4.45f*Rail(s);
        public float WoodLine(float s)=>!OnLoop(s)?Planks(Original(s)):3.71f*Rail(s);
        public bool Board(float s)=>!OnLoop(s)?Raised(Original(s)):s>=Creek+19&&s<=Creek+85;
        public bool OnPlank(float s,float x)=>Board(s)&&Abs(x-WoodLine(s))<=WoodHalf;
        public float Rough(float s)=>!OnLoop(s)?Fork(Original(s)):.68f*Rail(s);
        public float Deck(float s,float x)
        {
            if(!OnLoop(s))return old.Deck(Original(s),x);
            float a=s-Creek;
            return At(s).y+Rolls(s)+.12f+.62f*Window(a,19,46,58,85)+.041f*(x-WoodLine(s))*Sin(s*.072f);
        }
        public float Edge(float s,float x)
        {
            if(!OnLoop(s))return TrailEdge(Original(s),x);
            float inner=Abs(x-DirtLine(s))-Half(s);
            float outside=Abs(x-WoodLine(s))-Lerp(2.4f,1.85f,Rail(s));
            return Min(inner,outside+3.86f*Window(s,Creek+19,Creek+24,Creek+78,Creek+85));
        }
        public bool Junction(float s)=>OnLoop(s)&&(s<66||s>Seam-70);
        internal float LegacyFoot(Vector3 p,bool end,out float d)
        {
            float t=end?67:25;
            for(int i=0;i<4;i++){
                var u=old.Line.At(t);
                var f=old.Line.Direction(t);f.y=0;
                t=Clamp(t+Vector3.Dot(p-u,f.normalized),-4,116);
            }
            d=Vector3.Dot(p-old.Line.At(t),old.Line.Side(t));
            return old.Dirt(t,d);
        }
        public float GradeAt(float s)
        {
            if(Junction(s))return (Ground(s+1.25f,0)-Ground(s-1.25f,0))*.4f;
            return Grade(s,1.72f)+(Rolls(s+1f)-Rolls(s-1f))*.5f;
        }
        public float Ground(float s,float x,bool dirt=false)
        {
            if(!OnLoop(s))return dirt?old.Dirt(Original(s),x):old.Ground(Original(s),x);
            if(!dirt&&OnPlank(s,x))return Deck(s,x);
            float h=Profile(s,x,At(s).y+Rolls(s),Curvature(s,3),Rail(s));
            if(s<Exit+12)h=Lerp(old.Dirt(s,x),h,Mix(s,Exit,Exit+12));
            if(s>Seam-15)h=Lerp(h,old.Dirt(Tail(s),x),Mix(s,Seam-15,Seam));
            if(Junction(s)){
                float y=LegacyFoot(At(s)+Side(s)*x,s>Seam-70,out float lateral);
                h=Lerp(y,h,Mix(Abs(lateral),3.4f,15));
            }
            return h;
        }
        float Profile(float s,float x,float y,float bend,float split)
        {
            float along=Ramp(s);
            float delta=x-Lerp(-4.45f*split,3.71f*split,Mix(x,-1.9f,1.4f));
            float bank=Clamp(-bend*delta*3.3f,-.13f,.72f);
            float h=y+bank+Mix(Abs(delta),1.25f,4.6f)*.48f;
            float high=Mix(x,-2.1f,1.6f)*split;
            if(s<Slab+110)h+=high*.45f*Window(along,11,36,62,94);
            if(s>Creek-12&&s<Creek+109){
                h-=high*(2.5f+.21f*Sin(s*.42f))*Window(along,19,32,70,85);
                h+=Mix(x,5.1f,7.4f)*split*1.47f;
                h=Lerp(h,y+.09f,high*(Window(along,12,17,19,23)+Window(along,81,85,88,95)));
            }
            return h;
        }
        public Vector3 Point(float s,float x=0,float lift=0,bool dirt=false)
        {
            if(!OnLoop(s))return old.Point(Original(s),x,lift,dirt);
            var p=At(s)+Side(s)*x;p.y=Ground(s,x,dirt)+lift;return p;
        }
        public Vector3 Way(float s,bool wood)=>Point(s,wood?WoodLine(s):DirtLine(s));
    }
}
