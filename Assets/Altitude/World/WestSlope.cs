using UnityEngine;
namespace Altitude
{
    /// West-facing larch forest and the route to the bridge. The 3D ground ribbon,
    /// wheel contacts, leaf scatter, short bridge and bench-cut overview share this profile.
    public sealed class WestSlope
    {
        public static Vector3 Station=>new Vector3(-501,253,636);
        public readonly CourseLine Line;
        public float Length=>Line.Length;
        public const float BoardStart=217,BoardEnd=277,WoodHalf=1.47f;
        public const float ForkIn=194,ForkOut=306;
        public WestSlope()
        {
            Line=new CourseLine(true,Station,
                new Vector3(-534,247,599),new Vector3(-543,239,566),new Vector3(-524,232,533),
                new Vector3(-474,225,517),new Vector3(-436,215,487),new Vector3(-410,205,438),
                new Vector3(-374,195,407),new Vector3(-324,183,389),new Vector3(-300,175,361),
                new Vector3(-306,168,329),new Vector3(-332,160,302),new Vector3(-349,153,262),
                new Vector3(-337,144,225),new Vector3(-306,135,201),new Vector3(-252,124,189),
                new Vector3(-207,112,166),new Vector3(-195,103,134),new Vector3(-215,94,96),
                new Vector3(-220,84,62),new Vector3(-197,76,39),new Vector3(-165,68,19));
        }
        public static float Mix(float x,float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,x));
        public static float Window(float x,float a,float b,float c,float d)=>Mix(x,a,b)*(1-Mix(x,c,d));
        public static float Fork(float s)=>Window(s,ForkIn,228,264,ForkOut);
        public static float Loose(float s)=>-5.6f*Fork(s);
        public static float Planks(float s)=>3.56f*Window(s,200,232,263,294)+1.25f*Window(s,225,244,249,273);
        public static bool Raised(float s)=>s>=BoardStart&&s<=BoardEnd;
        public static bool OnWood(float s,float x)=>Raised(s)&&Mathf.Abs(x-Planks(s))<=WoodHalf;
        public static float TrailHalf(float s)=>2.48f+.33f*Mathf.Sin(s*.036f)+.28f*Mathf.Sin(s*.079f)+.58f*Fork(s);
        public static float TrailEdge(float s,float x)
        {
            float main=Mathf.Abs(x-Loose(s))-TrailHalf(s);
            float board=Mathf.Abs(x-Planks(s))-Mathf.Lerp(2.1f,1.42f,Fork(s));
            return Mathf.Min(main,board+3.82f*Window(s,219,226,269,275));
        }
        public static float Rollers(float s)
        {
            float v=.109f*Mathf.Sin(.195f*s)+.074f*Mathf.Sin(.092f*s+.56f);
            v+=.64f*Window(s,84,96,97,105)+1.14f*Window(s,336,345,346,353);
            v+=.81f*Window(s,377,385,386,393)+1.25f*Window(s,597,606,607,615);
            v+=.91f*Window(s,691,699,700,707)+1.53f*Window(s,793,802,803,813);
            return v*Mix(s,1,18);
        }
        public float Dirt(float s,float x)
        {
            float turn=Line.Curvature(s,3);
            float centre=Loose(s);
            float delta=x-centre;
            float lip=-turn*delta;
            float outside=Mathf.Max(0,lip)*Mathf.Min(2.83f,Mathf.Abs(delta))*.92f;
            float berm=Mathf.Clamp(-turn*delta*3.25f+outside,-.21f,1.24f);
            float bank=Mix(Mathf.Abs(delta),1.11f,3.59f)*.32f;
            float ramp=Window(s,ForkIn,216,278,ForkOut)*Mix(x,-3,-1);
            float run=Window(s,219,234,260,276);
            float stream=Mix(x,-2.76f,1.2f);
            float lift=0;
            if(s<352||s>588)lift=.009f*Mathf.Sin(3.31f*s+x*.64f)+.011f*Mathf.Sin(1.82f*s-2.1f*x);
            var hill=(berm+bank+lift)*(1-ramp);
            if(x>centre+2&&s>ForkIn&&s<ForkOut)hill*=1-Mix(x,centre+2,centre+4.2f)*Fork(s);
            var mound=.28f*Mix(Mathf.Abs(x),1,7);
            float rail=Line.At(s).y;
            float ground=rail+Rollers(s)+hill+mound*(1-ramp)-stream*run*1.85f;
            // The left branch climbs a bank above a snowmelt channel.
            if(s>193&&s<300){
                float bankCurve=Window(s,197,218,257,291);
                ground+=.68f*bankCurve*Mix(-delta,1.28f,3.46f);
                float cut=Mix(x,6.7f,9.4f);
                ground+=.86f*cut*run;
            }
            if(s>Length-2)ground=Mathf.Lerp(ground,67.14f,Mix(s,Length-2,Length+9));
            return ground;
        }
        public float Deck(float s,float x)
        {
            float path=Line.At(s).y;
            float side=x-Planks(s);
            return path+Rollers(s)+.047f+.93f*Window(s,217,241,256,277)+.038f*side*Mathf.Cos(s*.072f);
        }
        public float Ground(float s,float x)=>OnWood(s,x)?Deck(s,x):Dirt(s,x);
        public Vector3 Point(float s,float x=0,float lift=0,bool dirt=false)
        {
            var p=Line.At(s)+Line.Side(s)*x;
            p.y=(dirt?Dirt(s,x):Ground(s,x))+lift;
            return p;
        }
        public Vector3 Way(float s,bool wood)=>Point(s,wood?Planks(s):Loose(s));
        public Vector3 Heading(float s,float x=0,float span=.82f)=> (Point(s+span,x)-Point(s-span,x)).normalized;
    }
}
