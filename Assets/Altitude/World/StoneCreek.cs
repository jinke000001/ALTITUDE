using UnityEngine;
using static UnityEngine.Mathf;
using static Altitude.Geometry;
namespace Altitude
{
    /// The east fork joins the main channel on the middle shelf of the falls.
    /// The stone gates are opposing ridges in this same heightfield: both banks
    /// continue naturally up to the shoulder of the mountain.
    public static class StoneCreek
    {
        static float S(float x,float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,x));
        static float N(float a,float b)=>PerlinNoise(a+734.1f,b+632.6f)-.5f;
        public static float Axis(float z)
        {
            float p=z-388;
            float u=97+p*.3639f+.00053f*Max(z-704,0)*Max(z-704,0);
            float high=u+(Sin(z*.023f+2.8f)*7.7f+Sin(z*.052f)*3.1f);
            return Lerp(12+(z-307)*1.89f,high,S(z,307,349));
        }
        public static float Width(float z)=>12.6f+3.1f*Sin(.042f*z+2.9f)+3.6f*Sin(z*.0239f);
        public static float Height(float z)
        {
            return 35+Max(0,z-320)*.26f+45*S(z,333,360)+17*S(z,367,394)
                        +24*S(z,472,496)+19*S(z,579,591)+25*S(z,755,771)+32*S(z,831,865);
        }
        // The side channel has its own stepped waterline above the main river.
        // Apply after the random jitter, for bank trees as well as forest patches.
        public static bool Flooded(Vector3 p)
        {
            if(p.z<302||p.z>1048||p.x< -35||p.x>510)return false;
            return Abs(p.x-Axis(p.z))<Width(p.z)+7.1f&&p.y<Height(p.z+1)+.62f;
        }
        public static float Elevate(float x,float z,float original)
        {
            if(z<282||z>1232||x<13||x>903)return original;
            float axis=Axis(z),dx=x-axis,side=Abs(dx),width=Width(z);
            if(side>483)return original;
            bool east=dx>0;
            float limit=S(x,15,48)*S(z,295,364)*S(z,1223,960);
            float floor=Height(z);
            float ribs=N(x*.013f-z*.018f,z*.0098f);
            float split=N(x*.078f+z*.047f,z*.023f);
            float line=N(x*.033f,z*.026f);
            float near=S(Abs(z-388+dx*.166f+19*ribs),113,27);
            float far=S(Abs(z-704+dx*.19f+27*line),156,46);
            float spur=Max(near,far);
            float brink=side+21*ribs+5.16f*split;
            float wall=S(brink,28+18*(1-spur),81+58*(1-spur));
            float ledge=S(brink,24,57)*S(brink,106,71);
            float face=wall*.75f+S(brink,42,59)*.25f;
            float altitude=125+28*S(z,430,700)+46*near+55*far;
            altitude+=(east?24:-9)+39*ribs+23*line+13*split;
            float rim=Max(0,side-width);
            float toe=Clamp((side-width)*.97f,-8,65);
            float crest=floor+toe+face*altitude+ledge*(16*split+6*line);
            crest+=Max(0,rim-93)*(.11f+.29f*ribs)+S(rim,24,105)*(32*line+9*split);
            float edge=east?S(side,444,142):S(side,193,82);
            float bench=Max(original,crest);
            // Blend to the second valley at the foot of the west buttress.
            float divide=S(x,31,Min(105,axis-8));
            if(!east)edge*=divide;
            float y=Lerp(original,bench,edge*limit);
            float river=S(z,298,339)*S(z,1083,993)*S(side,width+35,width+4);
            if(side<width+35)y=Lerp(y,crest,river);
            if(!east){
                float belt=S(z,318,392)*S(z,680,517);
                float edgeX=axis-49+9*line+4*split;
                float cap=floor+222+14*ribs+21*split+24*line-18*Sin(z*.026f);
                float west=S(x,16,39)*S(x,edgeX+19,edgeX);
                cap-=Max(0,x-47)*.28f;
                y=Lerp(y,Max(y,cap),belt*west);
            }
            return y;
        }
        public static void Build(Studio s,Valley land,Canopy trees,Material water,Material rock)
        {
            var t=new Talus(45021){Waterline=(x,z)=>Height(z)};
            for(int segment=303;segment<1030;segment+=124){
                var sheet=new Geometry();var banks=new Geometry();
                for(int z=segment;z<=segment+124;z++){
                    float centre=Axis(z),width=Width(z);
                    float h=Height(z);
                    // Erosion advances at different rates across each lip.
                    // Use a continuous cross-stream coordinate through the bends
                    // both for the ledges here and the waterfall threads on Metal.
                    const int bank=13,span=2*bank+1;
                    float dip=S(z,1016,1047)*16;
                    float band=S(Height(z+12)-Height(z-12),6.4f,13);
                    for(int k=-bank;k<=bank;k++){
                        float u=(float)k/bank;
                        float x=centre+u*(width+5);
                        float fold=2.76f*Sin(u*6.5f+z*.048f)+1.35f*Sin(u*12.4f-.019f*z)+.52f*Sin(u*25.5f+z*.13f);
                        float cut=z+band*fold*(1-.47f*u*u);
                        float crest=Height(cut);
                        float churn=Clamp01(.18f+Abs(Height(cut+1)-Height(cut-1))*.31f);
                        float toe=Min(Abs(cut-333),Min(Abs(cut-367),Min(Abs(cut-472),
                            Min(Abs(cut-579),Min(Abs(cut-755),Abs(cut-831))))));
                        var materialFlow=new Color(0,.25f,Clamp01(1-toe*.086f));
                        int v=sheet.V(new Vector3(x,crest-dip,z),materialFlow,u,churn);
                        if(k!=-bank&&z>segment)sheet.Q(v-span-1,v-1,v,v-span);
                    }
                    if(z<331||z>=segment+124||z>1025)continue;
                    if(z%5!=0)continue;
                    for(int side=-1;side<=1;side+=2){
                        float x=centre+side*(width+t.Next(-3,7));
                        float y=land.Triangle(x,z);
                        if(y>h+21||y<h-9)continue;
                        float size=t.Next(2.76f,7.3f);
                        // On a chute the fracture carries right down to the
                        // downstream pool. Short round stones belong in the pools.
                        float chute=S(Height(z+9)-Height(z-9),5.2f,11);
                        float drop=Max(0,h-Height(z-32))*chute;
                        float foot=Min(Max(h-1.75f,y)-1.6f,h-.29f*size);
                        float reach=Min(width+4.1f,Max(width+1.4f,Abs(x-centre)));
                        float px=Lerp(x,centre+side*reach,chute);
                        float deep=drop*.58f+size*.78f*chute;
                        float height=t.Next(.64f,1.19f)*size+deep;
                        var p=new Vector3(px,foot-deep+size*.14f*chute,z-.97f*chute);
                        t.Block(banks,p,new Vector3((.89f-.22f*chute)*size,height,size*(1+.27f*chute)),
                            C(0xC2B5A8),t.Next(-21,13)*(1-.81f*chute),side*Lerp(-15,2,chute));
                        if(z%10!=5)continue;
                        float u=x+side*t.Next(9,16);
                        float v0=land.Triangle(u,z);
                        if(v0<h||Abs(land.Triangle(u+4,z)-v0)>5)continue;
                        trees.Tree(new Vector3(u,v0-1.41f,z),t.Next(6,15),z%3==0?0:1,t.Next(0,3),t.Next(.72f,1),3);
                    }
                }
                trees.Flight?.Include(sheet);
                trees.Flight?.Include(banks);
                RiverProof.Shore(s,sheet,5);
                RiverProof.Shore(s,banks,6);
                sheet.Spawn(s.Root,"East fork "+segment,water,false);
                banks.Spawn(s.Root,"Stone banks "+segment,rock);
                trees.Flush("Creek birch");
            }
        }
    }
}
