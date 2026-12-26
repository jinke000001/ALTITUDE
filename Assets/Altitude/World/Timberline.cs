using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Altitude
{
    // Continue the conifers beyond the surveyed valley, across both shoulders.
    // Candidate count follows true projected area, even across changing LOD.
    // Each triangle has its own starting sample, independent of mesh order.
    internal static class Timberline
    {
        const int Mask=65535;
        static readonly float[] Samples=Prepare();
        static float[] Prepare(){
            var r=new System.Random(22371);
            var table=new float[Mask+1];
            for(int j=0;j<table.Length;j++)table[j]=(float)r.NextDouble();
            return table;
        }
        static float S(float d,float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,d));
        public static bool Inside(float x,float z)=>Abs(x)>1125&&z<2240||z< -900;

        public static void Plant(Studio studio,Geometry rock,Canopy trees,EastShelf east)
        {
            string folder=RunEvidence.Arg("-altOut");
            bool survey=!studio.Night&&RunEvidence.Arg("-altRun")=="river"&&
                RunEvidence.Arg("-altGrid")=="1"&&!string.IsNullOrEmpty(folder);
            using var w=survey?new BinaryWriter(new FileStream(Path.Combine(folder,"treeline.bin"),
                FileMode.CreateNew,FileAccess.Write,FileShare.Read,65536)):null;
            int count=0;
            rock.Triangles((a,b,c)=>{
                var m=(a+b+c)/3f;
                if(!Inside(m.x,m.z)||m.y<9||m.y>575||m.x< -4120||m.x>3460||m.z< -3890)return;
                var n=Vector3.Cross(b-a,c-a);
                if(n.y<1e-4f||n.y*n.y<.42f*n.sqrMagnitude)return;
                float dx=Max(0,Abs(m.x)-1125),dz=Max(0,-m.z-900);
                float d=Sqrt(dx*dx+dz*dz);
                float region=PerlinNoise(m.x*.00173f+64,m.z*.00123f+135);
                float edge=1-S(d,705+region*494,1400+region*1510);
                float snow=S(m.y,411+region*60,496+region*75);
                float fade=edge*(1-snow)*(1-S(m.z,1800,2240));
                if(fade<=0)return;
                float pocket=PerlinNoise(m.x*.0076f+321,m.z*.0073f+165);
                float density=Lerp(.0085f,.0023f,S(d,62,1055))*fade*S(region*.61f+pocket*.39f,.275f,.654f);
                // Blend into the highway's close plantings. Avoid its excavated
                // shoulder and the exposed stripe above the pass.
                if(m.x>700){
                    float floor=S(m.y,386+70*region,558);
                    density*=S(m.x,3390,1940)*(1-.48f*floor);
                    density*=1-S(m.z,1540,2240);
                }
                int index=unchecked(RoundToInt(m.x*8)*73856093^RoundToInt(m.z*8)*19349663);
                float Next()=>Samples[index++&Mask];
                int number=Min(32,FloorToInt(n.y*.5f*density+Next()));
                for(int i=0;i<number;i++){
                    float u=Next(),v=Next();
                    if(u+v>1){u=1-u;v=1-v;}
                    var p=a+(b-a)*u+(c-a)*v;
                    if(!Inside(p.x,p.z)||p.y<9||p.y>552)continue;
                    if(p.x>700&&(east.Distance(p.x,p.z)<34.5f||!HeadwaterValley.OnDryBank(p.x,p.z,p.y-1.11f)))continue;
                    float h=Lerp(13,31,Next())*(1-.31f*snow);
                    int species=region*.47f+pocket*.53f+Next()*.21f>.735f?1:0;
                    float turn=Next()*PI,tint=.45f+.51f*Next();
                    trees.Tree(p-Vector3.up*1.11f,h,species,turn,tint,2);
                    count++;
                    if(survey){w.Write(p.x);w.Write(p.y);w.Write(p.z);w.Write(h);}
                }
            });
            trees.Flush("Forest margins");
            if(survey)Debug.Log("Outer trees "+count);
        }
    }
}
