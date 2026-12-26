using UnityEngine;
using static UnityEngine.Mathf;

namespace Altitude
{
    public sealed partial class NorthPiste
    {
        // Strictly increasing X. Bound the nearest-edge search without storing
        // a second terrain grid. The wide mountain shoulder is not a track stamp.
        static int ByX(float x)
        {
            int a=0,b=Join;
            while(b>a+1){int m=(a+b)/2;if(positions[m].x<x)a=m;else b=m;}
            return a;
        }
        static float Nearest(Vector3 p,out float station,out float across)
        {
            const int stride=10;
            int first=ByX(p.x-272)/stride*stride;
            int last=Min(Join,ByX(p.x+272)+stride);
            float d=1e8f;
            station=0;
            for(int i=first;i<last;i+=stride){
                var a=positions[i];var v=positions[i+stride]-a;
                float u=p.x-a.x,w=p.z-a.z;
                float f=Clamp01((u*v.x+w*v.z)/(v.x*v.x+v.z*v.z));
                u-=v.x*f;w-=v.z*f;
                float dd=u*u+w*w;
                if(dd<d){d=dd;station=i+stride*f;}
            }
            var c=Centre(station);
            var r=Side(station);
            across=(p.x-c.x)*r.x+(p.z-c.z)*r.z;
            if(station==0)station=Clamp((p.z-c.z)*r.x-(p.x-c.x)*r.z,-156,0);
            return Sqrt(d);
        }
        /// Stamp once onto Snow.Ground within the near grid and once onto each
        /// final Backcountry sample outside it. Keep the west chairlift, low
        /// bridge, air course and original snow bowl independent of the ridge.
        public static float Sculpt(float x,float z,float natural)
        {
            if(x<=-6510||x>=-440||z<=1100||z>=4110)return natural;
            float far=Ease(x,-1170,-4320);
            float reach=Ease(x,-6510,-5430)*Ease(x,-440,-680)
                       *Ease(z,1100,Lerp(1840,2700,far))*Ease(z,4110,Lerp(2900,3560,far));
            float fold=Sin(.0051f*x+.0026f*z)+.64f*Cos(.0085f*z-.0017f*x)+.25f*Sin(.028f*x-.017f*z);
            float spur=Sin(.047f*x+.034f*z)*2.9f+Cos(.014f*x-.051f*z)*3.6f;
            float h=583+.284f*(-685-x)+.116f*(z-1765);
            float hill=h+54+fold*57+spur*1.9f;
            // Tear down the southern shoulder toward the bridge, leave a
            // serrated ridge to the left when looking down the fall line.
            float north=1765+(-685-x)*.36f;
            float dz=z-north;
            hill+=Clamp(dz,-1400,0)*(.21f+.06f*fold)+Clamp(dz,0,900)*.08f;
            float broad=Lerp(natural,hill,reach*Ease(Abs(dz),1740,540)*Ease(x,-735,-1280));
            if(x<positions[0].x-276)return broad;
            float d=Nearest(new Vector3(x,0,z),out float s,out float u);
            if(d>=268||s>=Join-32)return broad;
            float remote=Ease(Max(-1125-x,z-1940),35,1450);
            float floor=Centre(s).y-Lerp(1.58f,8f,remote);
            float ridge=Max(0,d-122);
            floor+=ridge*(Lerp(.36f,-.09f,Ease(u,-86,94))+.11f*fold)+Ease(d,97,228)*(spur+13*fold);
            float influence=Ease(d,223,129)*Ease(s,Join-32,Join-46);
            return Lerp(broad,floor,influence);
        }
    }
}
