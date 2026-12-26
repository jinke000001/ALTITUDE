using UnityEngine;
using static UnityEngine.Mathf;
using static Altitude.WestSlope;

namespace Altitude
{
    /// A graded woodland valley, cut into the existing survey. Min-only
    /// shaping preserves the views from the road across to the snow peaks.
    public static class WestCut
    {
        const int X=-1410,Z=-120,Cell=5,N=194,Depth=246;
        static readonly float[] lower=new float[N*Depth],distance=new float[N*Depth];
        static readonly WestSlope Old=new WestSlope();
        static WestCut()
        {
            for(int i=0;i<lower.Length;i++){lower[i]=9999;distance[i]=1e7f;}
            var track=new WestRide(Old);
            // Min-envelope of broad sloped valley sides. They can meet on a
            // wooded spur without a vertical wall at the nearest-lane bisector.
            for(float s=17;s<track.Seam-7;s+=6){
                var p=track.At(s);
                float floor=p.y-2.17f-2.7f*Window(s,WestRide.Creek+8,WestRide.Creek+23,WestRide.Creek+82,WestRide.Creek+98);
                int ix=RoundToInt((p.x-X)/Cell),iz=RoundToInt((p.z-Z)/Cell);
                int l=Max(0,ix-60),r=Min(N-1,ix+60),b=Max(0,iz-60),t=Min(Depth-1,iz+60);
                for(int j=b;j<=t;j++){
                    float dz=Z+Cell*j-p.z;
                    for(int i=l;i<=r;i++){
                        float dx=X+Cell*i-p.x;
                        float d2=dx*dx+dz*dz;
                        if(d2>90000)continue;
                        int k=i+j*N;
                        if(d2<distance[k])distance[k]=d2;
                        float grade=Max(0,Sqrt(d2)-10)*.57f;
                        lower[k]=Min(lower[k],floor+grade);
                    }
                }
            }
            for(int i=0;i<lower.Length;i++)distance[i]=Sqrt(distance[i]);
        }
        static float Sample(float[] field,float a,float b)
        {
            int i=Clamp((int)a,0,N-2),j=Clamp((int)b,0,Depth-2),k=i+j*N;
            float left=Lerp(field[k],field[k+1],a-i);
            float right=Lerp(field[k+N],field[k+N+1],a-i);
            return Lerp(left,right,b-j);
        }
        // Ceiling sampled before sculpting. Kept with each Valley instance to
        // avoid sharing state between a night survey and a daylight load.
        public sealed class Treeline
        {
            readonly float[] ceiling=new float[N*Depth];
            public Treeline(float[] field,bool[] ridebed,int cols,int x0,int z0,int pitch)
            {
                if(pitch!=Cell)throw new System.ArgumentException("West slope requires the surveyed 5 m cells.");
                for(int j=0;j<field.Length/cols;j++){
                    int z=z0+j*pitch;
                    if(z<Z||z>Z+(Depth-1)*Cell)continue;
                    for(int i=0;i<cols;i++){
                        int x=x0+i*pitch;
                        if(x<X||x>X+(N-1)*Cell)continue;
                        int k=j*cols+i;
                        ceiling[(z-Z)/Cell*N+(x-X)/Cell]=field[k];
                        field[k]=Sculpt(x,z,field[k]);
                        if(Clear(x,z))ridebed[k]=true;
                    }
                }
            }
            public float Cap(Vector3 p,float h)
            {
                if(p.x> -690||p.z<0||p.z>952)return h;
                int i=Clamp(FloorToInt((p.x-X)/Cell),0,N-2);
                int j=Clamp(FloorToInt((p.z-Z)/Cell),0,Depth-2);
                // A crown extends up to 0.375 h from the trunk. Keep the whole
                // billboard below the old slope, including the downslope edge.
                int radius=CeilToInt(h*.375f/Cell);
                float y=9999;
                for(int r=Max(j-radius,0);r<=Min(j+1+radius,Depth-1);r++)
                    for(int c=Max(i-radius,0);c<=Min(i+1+radius,N-1);c++)
                        y=Min(y,ceiling[r*N+c]);
                return Min(h,Max(0,y-p.y-1));
            }
        }
        public static bool Clear(float x,float z,float radius=17)
        {
            if(x< -1125||x> -464||z<94||z>959)return false;
            return Sample(distance,(x-X)/Cell,(z-Z)/Cell)<radius;
        }
        // Call on the original trail skirt only, after its existing BedY.
        public static float Open(float s,float x,Vector3 p,float y,float terrain)
        {
            if(s>114||Abs(x)<2.8f)return y;
            float t=Sample(distance,(p.x-X)/Cell,(p.z-Z)/Cell);
            float f=Mix(Abs(x),2.8f,4.55f)*Mix(t,15,5.5f);
            return Lerp(y,Min(y,terrain-.64f),f);
        }
        public static float Sculpt(float x,float z,float y)
        {
            if(x<=X||x>=-450||z<=Z||z>=1100)return y;
            float a=(x-X)/Cell,b=(z-Z)/Cell;
            float cut=Sample(lower,a,b);
            if(cut>=y)return y;
            float d=Sample(distance,a,b);
            float east=Max(Mix(x,-530,-680),Mix(d,62,14));
            east*=1-Mix(x,-579,-548)*Mix(z,619,646)*Mix(d,10,32);
            if(z>646){
                float west=Lerp(-672,-669,Mix(z,730,860));
                float edge=Lerp(-562,-630,Mix(z,704,849));
                east*=1-Mix(x,west,edge)*Mix(z,646,785);
            }
            float weight=east*Window(z,-108,76,926,1100)*Window(x,-1410,-1215,-514,-450);
            weight*=Mix(d,292,195);
            if(x> -572&&z>410&&z<686){
                float d2=1e6f;
                for(float s=-15;s<173;s+=2){
                    var q=Old.Line.At(s);
                    float u=q.x-x,v=q.z-z;
                    d2=Min(d2,u*u+v*v);
                }
                weight*=Mix(Sqrt(d2),6.9f,12.7f);
            }
            float shoulder=Mix(d,16,49);
            cut+=shoulder*(2.35f*Sin(.037f*x+.054f*z)+1.49f*Sin(.062f*x-.036f*z));
            return Lerp(y,Min(y,cut),weight);
        }
    }
}
