using UnityEngine;
using static UnityEngine.Mathf;
using static Altitude.HeadwaterLine;

namespace Altitude
{
    // One tongue of ice from the headwall to the lake. Build in cross-sections
    // normal to the final reach, fine at the waterline, coarse under the cirque.
    public static class Icefall
    {
        const int Width=132,Rows=119;
        static float S(float d,float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,d));
        // Use the zero contour of independent strained noise fields to open
        // fissures. A rectangular fault grid repeats from the cockpit.
        static float Rift(float a,float b,float breadth)
            =>1-S(Abs(PerlinNoise(a,b)-.51f),.009f,breadth);

        public static void Build(Studio studio,Canopy trees)
        {
            var g=new Geometry();
            var start=River(End);
            var along=Forward(End);
            var right=Vector3.Cross(Vector3.up,along);
            for(int row=0;row<=Rows;row++){
                float t=(float)row/Rows;
                float d=23+t*375+t*t*1120;
                float spread=298+91*S(d,82,582)+137*S(d,562,1167);
                float shift=32*Sin(d*.0037f)+111*S(d,406,960);
                float upper=S(d,472,1138);
                for(int col=0;col<=Width;col++){
                    float u=2f*col/Width-1;
                    float x=shift+spread*u;
                    float tide=PerlinNoise(x*.013f+56.7f,d*.0112f+15);
                    float fold=PerlinNoise(x*.0043f-7,d*.0032f+51);
                    float wrinkle=PerlinNoise(x*.031f+125,d*.013f+1);
                    float front=d-17*Sin(x*.031f+.51f)-11*Cos(x*.052f-.4f)+37*(tide-.5f)+22*(wrinkle-.5f)-46*u*u;
                    float toe=S(front,95,123);
                    float basal=33+.12f*d+63*S(d,145,385)+154*S(d,468,810)+539*S(d,735,1312);
                    float bank=(1-S(Abs(u),.47f,.99f))*(1-S(d,1270,1500));
                    float split=(x+15*fold+.18f*d+14*tide)*.021f;
                    float blocks=Rift(split+155,d*.004f+53,.101f);
                    float across=d+54*fold+21*tide-.31f*Abs(x);
                    float shear=Rift(x*.005f+36,across*.016f-33,.111f);
                    float crack=Max(blocks*(.28f+.72f*fold),shear*(.43f+.57f*tide));
                    float height=basal+(fold-.5f)*(65+96*upper)+(tide-.5f)*28+(wrinkle-.5f)*13;
                    height-=crack*(20+23*S(d,270,800));
                    float y=Lerp(-49,height,bank*toe);
                    Vector3 p=start+along*d+right*x+Vector3.up*y;
                    int i=g.V(p,new Color(crack,bank*toe,tide,upper),x,d);
                    if(row==0||col==0)continue;
                    int stride=Width+1;
                    if(((col+row)&1)==0)g.Q(i-stride-1,i-1,i,i-stride);
                    else g.Q(i-1,i,i-stride,i-stride-1);
                }
            }
            var ice=studio.Material("Icefall","北源 • 冰舌");
            ice.SetTexture("_Frost",Resources.Load<Texture2D>("Surfaces/SkiSnow"));
            ice.SetTexture("_Blue",Resources.Load<Texture2D>("Surfaces/GraniteN"));
            trees.Flight?.River(g,true);
            RiverProof.Save(studio,g,4);
            g.Spawn(studio.Root,"北源 • 冰瀑",ice,false);
        }
    }
}
