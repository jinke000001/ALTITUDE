using UnityEngine;
using static Altitude.Geometry;

namespace Altitude
{
    // The rain field lives in world space. Quad vertices carry seed positions, not screen coordinates.
    public static class Fallout
    {
        public static void Shower(Studio studio)
        {
            var rng=new System.Random(9731);
            float R()=>(float)rng.NextDouble();
            var rain=new Geometry();
            var shower=studio.Material("Shower","Passing squall");
            for(int i=0;i<16800;i++){
                var seed=new Vector3(R(),R(),R());
                rain.Quad(seed,seed,seed,seed,new Color(R(),R(),R(),i>=12400?0:1));
            }
            var obj=rain.Spawn(studio.Root,"Rain and wheel spray",shower,false);
            obj.GetComponent<MeshFilter>().sharedMesh.bounds=new Bounds(Vector3.zero,Vector3.one*32000);
        }
        public static void Beams(Studio studio,Transform chassis)
        {
            var g=new Geometry();
            var mat=studio.Material("HeadlightBeam","Headlight rain cone");
            const int seg=24;
            const float len=26f, r0=.14f, r1=3.55f;
            foreach(float side in new[]{-1f,1f}){
                var start=new Vector3(side*.68f,.70f,1.98f);
                var end=new Vector3(side*1.58f,.16f,1.98f+len);
                var axis=(end-start).normalized;
                var right=Vector3.Cross(Vector3.up,axis).normalized;
                var up=Vector3.Cross(axis,right).normalized;
                int baseV=g.Count;
                for(int k=0;k<=seg;k++){
                    float a=Mathf.PI*2f*k/seg;
                    var d=right*Mathf.Cos(a)+up*Mathf.Sin(a);
                    float u=(float)k/seg;
                    g.V(start+d*r0,Color.white,u,0);
                    g.V(end+d*r1,Color.white,u,1);
                }
                for(int k=0;k<seg;k++){
                    int i0=baseV+k*2, i1=i0+2;
                    g.Q(i0,i1,i1+1,i0+1);
                }
            }
            g.Spawn(chassis,"Headlight beams",mat,false);
        }
    }
}
