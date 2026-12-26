using UnityEngine;
using static UnityEngine.Mathf;

namespace Altitude
{
    /// Surveyed horizontal station in metres, counting the original lake approach.
    /// The craft never moves along this line. It locates the river, signs and QA sights.
    public static class HeadwaterLine
    {
        public const float Join=AirTrack.FinishZ-AirTrack.StartZ, Seam=2632, End=17140;
        public const int Source=17672;
        public const float Fork=6250, Merge=8370;
        public const int Step=20;
        // Unrounded valley intersections (east, north, horizontal fillet radius).
        static readonly (float x,float z,float radius)[] Bends={
            (27.0661f,1940,0),(35,2260,410),(535,2870,395),(-270,3720,388),
            (442,4580,362),(-1140,4980,520),(-2190,5050,410),(-3500,5740,372),
            (-1130,7080,395),(-3310,8220,365),(-1570,9870,489),
            (-2380,10880,430),(-2260,11320,0)
        };
        // Station, glacial water datum, height of the flight target above water.
        static readonly (float s,float water,float above)[] Profile={
            (2312,219.24f,39.76f),(2632,260.2f,69),(3200,318,64),
            (3780,340,102),(4330,406,74),(5120,463,46),(5830,490,84),
            (6280,524,90),(6890,552,48),(7450,568,42),(7950,591,54),
            (8360,622,88),(9060,692,73),(9700,716,110),(10430,748,60),
            (11040,821,86),(11720,866,46),(12320,940,100),(13260,982,61),
            (13920,1023,122),(14440,1085,77),(14980,1140,87),
            (15570,1216,129),(16180,1301,92),(16680,1353,58),(17140,1375,70),
            (17640,1394,141)
        };
        public const int Count=(Source-(int)Join)/Step+1;
        static readonly Vector3[] Spine=new Vector3[Count],Tangent=new Vector3[Count];
        static readonly float[] Water=new float[Count],Widths=new float[Count];
        static float Blend(float x,float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,x));
        static HeadwaterLine()
        {
            int j=1;
            for(int i=0;i<Count;i++){
                float s=Join+i*Step;
                var p=Plan(s);
                while(j<Profile.Length-1&&s>Profile[j].s)j++;
                var a=Profile[j-1];var b=Profile[j];
                float t=InverseLerp(a.s,b.s,s);
                float level=Lerp(a.water,b.water,t+.38f*t*(1-t)*(2*t-1));
                if(s<=Seam)level=219.24f+(s-Join)*.128f;
                Water[i]=level;
                p.y=level+SmoothStep(a.above,b.above,t);
                Spine[i]=p;
                float width=44+11*Sin(s*.00523f)+7*Sin(s*.0125f);
                width+=41*Blend(s,8750,9460)*(1-Blend(s,9460,10130));
                width+=68*Blend(s,16480,17100);
                width=Lerp(width,1,Blend(s,17200,17660));
                Widths[i]=Lerp(29.474f,width,Blend(s,Seam,Seam+180));
            }
            for(int i=0;i<Count;i++){
                Vector3 v=Spine[Min(Count-1,i+1)]-Spine[Max(0,i-1)];
                v.y=0;Tangent[i]=v.normalized;
            }
        }
        static Vector3 Plan(float s)
        {
            if(s<Seam)return new Vector3(SmoothStep(-18,27.0661f,InverseLerp(Join,Seam,s)),0,s+AirTrack.StartZ);
            float remaining=s-Seam,prior=0;
            for(int i=1;i<Bends.Length;i++){
                var a=Bends[i-1];var b=Bends[i];
                float x=b.x-a.x,z=b.z-a.z;
                float heading=Atan2(x,z),angle=0;
                if(i+1<Bends.Length){
                    var c=Bends[i+1];
                    angle=DeltaAngle(heading*Rad2Deg,Atan2(c.x-b.x,c.z-b.z)*Rad2Deg)*Deg2Rad;
                }
                float trim=Abs(b.radius*Tan(.5f*angle));
                float span=Sqrt(x*x+z*z)-prior-trim;
                if(span<0)throw new System.InvalidOperationException("Overlapping river bends");
                if(remaining<=span||i+1==Bends.Length)
                    return new Vector3(a.x+Sin(heading)*(prior+remaining),0,a.z+Cos(heading)*(prior+remaining));
                remaining-=span;
                float arc=Abs(angle)*b.radius;
                if(remaining<=arc){
                    float r=Sign(angle)*b.radius,h=heading+remaining/r;
                    return new Vector3(b.x-trim*Sin(heading)+r*(Cos(heading)-Cos(h)),0,
                                       b.z-trim*Cos(heading)+r*(Sin(h)-Sin(heading)));
                }
                remaining-=arc;prior=trim;
            }
            throw new System.InvalidOperationException("River survey");
        }
        static int Index(float s,out float t)
        {
            float q=Clamp((s-Join)/Step,0,Count-1);
            int i=Min((int)q,Count-2);t=q-i;return i;
        }
        public static float Level(float s){int i=Index(s,out float t);return LerpUnclamped(Water[i],Water[i+1],t);}
        public static float HalfWidth(float s){int i=Index(s,out float t);return LerpUnclamped(Widths[i],Widths[i+1],t);}
        public static float Divide(float s)
        {
            if(s<=Fork||s>=Merge)return 0;
            float t=Sin(PI*(s-Fork)/(Merge-Fork));return t*t;
        }
        public static Vector3 Centre(float s,bool outer=false)
        {
            int i=Index(s,out float t);
            var p=Vector3.LerpUnclamped(Spine[i],Spine[i+1],t);
            // The ridge and the river have the same east coordinate. A fixed
            // displacement avoids a curvature spike at the river's arc joins.
            if(outer&&s>Fork&&s<Merge)p+=new Vector3(0,162,455)*Divide(s);
            return p;
        }
        public static Vector3 Forward(float s,bool outer=false)
        {
            if(outer&&s>Fork&&s<Merge){
                var v=Centre(s+10,true)-Centre(s-10,true);
                v.y=0;return v.normalized;
            }
            int i=Index(s,out float t);
            return Vector3.LerpUnclamped(Tangent[i],Tangent[i+1],t).normalized;
        }
        static Vector3 Middle(float s)
        {
            var p=Centre(s);
            float wave=11*Sin(s*.0131f)+4.8f*Sin(s*.0214f+.68f);
            p+=Vector3.Cross(Vector3.up,Forward(s))*(wave*Blend(s,Seam,Seam+270));
            p.y=Level(s);
            return p;
        }
        public static Vector3 River(float s,float fraction=0,float extra=0)
        {
            var p=Middle(s);
            if(fraction!=0){
                var axis=Vector3.Cross(Vector3.up,Middle(s+5)-Middle(s-5)).normalized;
                var right=Vector3.LerpUnclamped(Vector3.right,axis,Blend(s,Seam,Seam+70)).normalized;
                p+=right*(fraction*(HalfWidth(s)+extra));
            }
            return p;
        }
        /// Continue the old 5 m water sheet at z=1940 with signed bank UVs.
        public static Vector3 Sheet(float s,float across)
            =>River(s,across,Lerp(6,12,Blend(s,Seam,Seam+230)));
    }
}
