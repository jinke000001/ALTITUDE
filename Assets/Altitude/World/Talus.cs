using UnityEngine;
using static Altitude.Geometry;
namespace Altitude
{
    /// Small groups of fractured rock. Long axes tip with the bedding plane, with
    /// an irregular footprint on each ledge, so there is no grid at the shoreline.
    public sealed class Talus
    {
        readonly System.Random random;
        public System.Func<float,float,float> Waterline;
        public Talus(int seed){random=new System.Random(seed);}
        public float Next(float a,float b)=>a+(b-a)*(float)random.NextDouble();
        public void Block(Geometry g,Vector3 p,Vector3 scale,Color shade,float pitch=0,float roll=0,int sides=7)
        {
            var q=Quaternion.Euler(pitch,Next(0,360),roll);
            float dx=Next(-.43f,.43f),dz=Next(-.32f,.32f);
            float start=Next(-1,1);
            for(int j=0;j<4;j++){
                float baseY=j==0?-1:j==1?-.31f:j==2?.56f:1;
                float k=j==0?.77f:j==1?1.09f:j==2?.91f:.53f;
                var tint=shade*(j==0?.32f:j==1?.68f:j==2?.88f:1.06f);tint.a=1;
                for(int l=0;l<sides;l++){
                    float a=start+Mathf.PI*2*l/sides;
                    float x=Mathf.Sin(a),z=Mathf.Cos(a);
                    // Match ridges of adjacent strata without repeating the whole rock.
                    float v=k*(1+.19f*Mathf.Cos(a*3+start))*Next(.9f,1.12f);
                    float h=baseY+Next(-.119f,.121f);
                    var point=Vector3.Scale(new Vector3(x*v+dx*h,h,z*v+dz*h),scale);
                    var world=p+q*point;
                    // In a shore batch, alpha carries signed height relative to
                    // its own stream. Keep the interval linear across large faces.
                    if(Waterline!=null)tint.a=Mathf.Clamp01(.5f+(world.y-Waterline(world.x,world.z))/64);
                    int id=g.V(world,tint,world.x*.17f+world.z*.119f,world.y*.14f+world.z*.14f);
                    int prev=l==0? id+sides-1:id-1;
                    if(j>0)g.Q(prev-sides,id-sides,id,prev);
                    if(l>=2&&j==3)g.T(id-l,id-1,id);
                    if(l>=2&&j==0)g.T(id-l,id,id-1);
                }
            }
        }
    }
}
