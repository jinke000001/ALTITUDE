using UnityEngine;
using static Altitude.Geometry;
using static UnityEngine.Mathf;
using static Altitude.StoneLine;
namespace Altitude
{
    /// Two eroded saddles, visible from all five sports. Generate the rock
    /// surfaces in the same frame as the directed scoring planes.
    public sealed class StoneGate
    {
        readonly Studio s;
        readonly Highlands w;
        readonly Material granite;
        readonly System.Random rng=new System.Random(81277);
        float R(float lo,float hi)=>Lerp(lo,hi,(float)rng.NextDouble());
        public StoneGate(Studio studio,Highlands world)
        {
            s=studio;w=world;
            granite=s.Material("Ridges","Bedded quartzite");
            granite.SetTexture("_BaseMap",Resources.Load<Texture2D>("Surfaces/Cliff"));
            granite.SetTexture("_Normal",Resources.Load<Texture2D>("Surfaces/CliffN"));
            granite.SetTexture("_Ground",Resources.Load<Texture2D>("Surfaces/Fallen"));
            granite.SetFloat("_BedRock",.64f);
            granite.SetFloat("_Fluvial",.7f);
            for(int j=0;j<2;j++)for(int side=-1;side<=1;side+=2)Buttress(j,side);
            Field();
        }
        void Buttress(int j,int sign)
        {
            var g=new Geometry();
            var t=new Talus(771+j*55+sign*13);
            float z0=Gates[j].Centre.z;
            // Subdivide exposed faces with outcrops from surveyed elevations.
            // Their long axes and fractured ledges follow the same bedding.
            for(int i=0;i<89;i++){
                float z=z0+t.Next(-134,153);
                float x=StoneCreek.Axis(z)-sign*t.Next(49,114);
                if(x<45)continue;
                float y=w.land.Triangle(x,z);
                float diff=w.land.Triangle(x-sign*7,z)-w.land.Triangle(x+sign*7,z);
                if(diff<10||diff>63||y<176)continue;
                float size=t.Next(3.8f,9.2f);
                var p=new Vector3(x-sign*1.97f,y-size*.54f,z);
                var sc=new Vector3(size*.77f,Min(33,diff*.41f+size*1.02f),size);
                t.Block(g,p,sc,Color.Lerp(C(0x878989),C(0xECE6D8),t.Next(.16f,.95f)),t.Next(-13,1),-sign*t.Next(2,14),9);
            }
            w.Flight?.Include(g);
            RiverProof.Shore(s,g,7);
            g.Spawn(s.Root,"Stone saddle "+j+" "+sign,granite);
        }
        void Field()
        {
            // Blend into the actual five-metre survey. The landing test uses
            // the same radius as the outer edge of the broken white circle.
            var paint=new Geometry();
            const int sides=96;
            int center=paint.V(Meadow+Vector3.up*.024f,Color.white);
            for(int n=0;n<=sides;n++){
                float a=n*(2*PI/sides);
                int rim=paint.V(Meadow+new Vector3(Cos(a)*45.4f,.024f,Sin(a)*45.4f),Color.white);
                if(n>0)paint.T(center,rim,rim-1);
            }
            var turf=s.Material("Meadow","Chalk on cut grass");
            turf.SetTexture("_Turf",Resources.Load<Texture2D>("Surfaces/Meadow"));
            turf.SetTexture("_Thatch",Resources.Load<Texture2D>("Surfaces/MeadowN"));
            turf.SetVector("_Field",new Vector4(Meadow.x,Meadow.y,Meadow.z,LandingRadius));
            paint.Spawn(s.Root,"West meadow",turf,false);
            var poles=new Geometry();
            for(int k=0;k<6;k++){
                float a=PI*(.48f+.175f*k);
                var p=Meadow+new Vector3(44*Cos(a),0,44*Sin(a));
                var top=p+Vector3.up*(k==3?8.43f:4.2f);
                poles.Tube(p-Vector3.up,top,.065f,.043f,C(0xE3DAC3));
                if(k!=3){
                    poles.Box(top-Vector3.up*1.21f,new Vector3(.73f,2.44f,.086f),C(0xFC5815),Quaternion.Euler(0,-a*Rad2Deg-90,7));
                    continue;
                }
                for(int i=0;i<6;i++){
                    Vector3 P(int n)=>top+new Vector3(-.73f*n,-.036f*n*n,-.12f*n);
                    poles.Tube(P(i),P(i+1),.59f-.048f*i,.542f-.048f*i,C(i%2==0?0xFF4C19:0xFFF5DD),12,false);
                }
            }
            poles.Spawn(s.Root,"Meadow sock",s.matte);
            for(int k=0;k<1850;k++){
                float a=R(0,2*PI),r=R(14,75);
                var p=Meadow+new Vector3(r*Cos(a),0,r*Sin(a));
                p.y=w.land.Triangle(p.x,p.z);
                if(p.y<4||Abs(r-41.4f)<1.24f)continue;
                int n=R(0,1)<.74f?3:4;
                w.trees.Underbrush(p,R(.33f,1.21f)*(r>42?.82f:.28f),R(0,PI),n,R(.53f,.87f)*(s.Night?.46f:1));
            }
            w.trees.Flush("Field grass");
        }
    }
}
