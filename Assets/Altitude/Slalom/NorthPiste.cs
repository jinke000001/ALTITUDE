using UnityEngine;
using static UnityEngine.Mathf;

namespace Altitude
{
    /// Fixed horizontal stations. All positions at the saddle and below are delegated
    /// to the original SnowBowl, including the existing upper chairlift terminal.
    public sealed partial class NorthPiste
    {
        public const int Join=5260;
        public const int FirstFork=16,SecondFork=42,ForkCount=6;
        static readonly int[] gates={
            90,167,239,306,371,449,536,607,672,734,
            820,915,986,1051,1117,1184,1265,1341,1417,1489,
            1558,1635,1723,1820,1894,1959,2022,2102,2186,2280,
            2361,2435,2502,2564,2637,2729,2809,2876,2940,3006,
            3087,3174,3258,3338,3414,3490,3566,3646,3740,3820,
            3896,3962,4025,4106,4195,4273,4349,4416,4479,4544,
            4622,4711,4801,4881,4947,5010,5091,5178};
        static readonly float[] centre={
             6,-6, 7,-6, 6,-7, 8,-7, 6,-6,
             7,-8, 7,-6, 6,-6, 7,14, 6,14,
             6,13, 6,-8, 7,-6, 6,-7, 8,-9,
             8,-7, 6,-6, 7,-9, 7,-6, 6,-7,
             8,-7,-14,-6,-14,-6,-14,-7, 8,-7,
             7,-6, 6,-7, 8,-8, 7,-6, 6,-6,
             7,-9, 9,-7, 6,-6, 7,-6};
        static readonly float[] shelf={-13,-19,-17,-19,-16,-9, 9,16,19,17,19,13};
        static readonly int[] lips={387,841,1381,1740,2207,2656,3105,3451,3761,4124,4642,5026};
        // The natural crown and its measured fall are tabulated once at 1 m.
        // Beyond -40 the original straight uphill extension forms the splice.
        static readonly int[] knots={0,90,384,700,1030,1270,1650,1980,2190,2460,2800,3110,3530,3990,4390,4670,4870,Join};
        static readonly float[] yaw={0,0,38,73,18,-21,35,10,-22,7,65,28,-26,35,14,-20,19,42};
        static readonly float[] drops={0,.315f,.208f,.335f,.204f,.33f,.265f,.177f,.266f,.343f,.202f,.279f,.36f,.22f,.291f,.183f,.312f,.34f};
        readonly SnowBowl bowl;
        static readonly Vector3[] positions=new Vector3[Join+1],right=new Vector3[Join+1];
        static readonly float[] grades=new float[Join+1];
        public readonly int Prefix;
        public float Length=>Prefix+bowl.Length;
        public int NewGates=>Prefix==0?0:gates.Length;
        public int GateCount=>NewGates+bowl.GateCount;
        public int Gate(int n)=>n<NewGates?gates[n]:Prefix+bowl.Gate(n-NewGates);
        public bool Split(int n)=>n<NewGates&&((uint)(n-FirstFork)<ForkCount||(uint)(n-SecondFork)<ForkCount);
        public float Lane(int n,bool outer=false)
        {
            if(n>=NewGates)return bowl.Lane(n-NewGates);
            if(outer&&Split(n))return shelf[n>=SecondFork?n-SecondFork+ForkCount:n-FirstFork];
            return centre[n];
        }
        public NorthPiste(SnowBowl original,bool extended=true){bowl=original;Prefix=extended?Join:0;}
        static float Ease(float v,float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,v));
        static NorthPiste()
        {
            var original=new SnowBowl();
            const int splice=40;
            for(int i=Join-splice;i<=Join;i++){
                positions[i]=original.At(i-Join);right[i]=original.Right(i-Join);grades[i]=original.Grade(i-Join);
            }
            var start=positions[Join-splice];
            double x=start.x,y=start.y,z=start.z;
            var d=original.Down(-splice);
            var angle=Atan2(-d.z,d.x);
            int k=0;
            for(int u=splice+1;u<=Join;u++){
                if(u>knots[k+1])k++;
                int i=Join-u;
                float t=Ease(u,knots[k],knots[k+1]);
                float a=k==0?angle:Lerp(k==1?angle:yaw[k]*Deg2Rad,yaw[k+1]*Deg2Rad,t);
                float g=Lerp(k==0?original.Grade(-splice):drops[k],drops[k+1],k==0?Ease(u,splice,knots[1]):t);
                g+=Ease(u,splice,188)*(.022f*Sin(i*.033f)+.011f*Cos(i*.059f));
                foreach(int lip in lips)if(Abs(i-lip)<22)g+=.245f*PI/22*Sin((i-lip)*PI/22);
                grades[i]=g;
                right[i]=new Vector3(-Sin(a),0,-Cos(a));
                x+=(right[i+1].z+right[i].z)*.5;
                z-=(right[i+1].x+right[i].x)*.5;
                y+=(grades[i]+grades[i+1])*.5;
                positions[i]=new Vector3((float)x,(float)y,(float)z);
            }
        }
        static int Before(float s)=>Clamp((int)s,0,Join-1);
        static float Shoulder(float s,float x)
        {
            float d=Abs(x),bank=Max(0,d-26);
            float hillside=x*(.008f*Sin(.015f*s)+.012f*Cos(.007f*s));
            return hillside+Ease(d,17,30)*(.86f+.24f*Sin(.051f*s+.11f*x))
                 +bank*(.11f+.046f*Cos(s*.026f-x*.021f)+.041f*Sin(s*.072f+x*.106f));
        }
        internal static Vector3 Centre(float s)
        {
            int i=Before(s);return Vector3.LerpUnclamped(positions[i],positions[i+1],s-i);
        }
        static Vector3 Side(float s)
        {
            int i=Before(s);return Vector3.Lerp(right[i],right[i+1],s-i);
        }
        public Vector3 Right(float s)=>Prefix==0||s>=Join-40?bowl.Right(s-Prefix):Side(s);
        public Vector3 Down(float s){var r=Right(s);return new Vector3(-r.z,0,r.x);}
        public Vector3 At(float s,float x=0)
        {
            if(Prefix==0||s>=Join-40)return bowl.At(s-Prefix,x);
            var p=Centre(s)+Side(s)*x;
            float h=Shoulder(s,x);
            if(s>Join-95)h=Lerp(h,bowl.At(s-Join,x).y-bowl.At(s-Join).y,Ease(s,Join-95,Join-40));
            p.y+=h;
            return p;
        }
        public float Grade(float s)
        {
            if(Prefix==0||s>=Join-40)return bowl.Grade(s-Prefix);
            int i=Before(s);return Lerp(grades[i],grades[i+1],s-i);
        }
        static int Next(float s)
        {
            int lo=0,hi=gates.Length;
            while(lo<hi){int m=(lo+hi)>>1;if(s>gates[m])lo=m+1;else hi=m;}
            return lo;
        }
        public float Track(float s,bool outer=false)
        {
            if(Prefix==0||s>=Join)return bowl.Track(s-Prefix);
            int n=Next(s);
            int a=n==0?0:gates[n-1],b=n==gates.Length?Join-40:gates[n];
            return SmoothStep(n==0?0:Lane(n-1,outer),n==gates.Length?0:Lane(n,outer),(s-a)/(b-a));
        }
        public float Packed(float s,float x)
        {
            float line=Track(s);
            if(Prefix==0||s<gates[FirstFork-1]||s>gates[SecondFork+ForkCount]||
               s>gates[FirstFork+ForkCount]&&s<gates[SecondFork-1])return line;
            float other=Track(s,true);
            return Abs(x-other)<Abs(x-line)?other:line;
        }
        public float Launch(float s,float x,float speed)
        {
            if(Prefix==0||s>=Join)return bowl.Launch(s-Prefix,x,speed);
            foreach(int lip in lips)if(s>=lip&&s<lip+1)
                return 2.78f*Ease(speed,13,25)*(1-Ease(Abs(x-Track(s)),2,4.6f));
            return 0;
        }
        public void MoveLift(float dt)=>bowl.MoveLift(dt);
    }
}
