using UnityEngine;
using static UnityEngine.Mathf;
using static Altitude.WestSlope;
namespace Altitude
{
    public sealed partial class WestRide
    {
        public void Build(Studio stage,Highlands world,bool close,WestCut.Treeline limit)
        {
            if(!Extended)return;
            var soil=stage.Material("Singletrack","West larch loop");
            soil.SetTexture("_Earth",Resources.Load<Texture2D>("Surfaces/Trail"));
            soil.SetTexture("_Floor",Resources.Load<Texture2D>("Surfaces/Fallen"));
            soil.SetTexture("_Normal",Resources.Load<Texture2D>("Surfaces/TrailN"));
            soil.SetTexture("_Scree",Resources.Load<Texture2D>("Surfaces/Granite"));
            soil.SetTexture("_Face",Resources.Load<Texture2D>("Surfaces/Cliff"));
            soil.SetTexture("_RockN",Resources.Load<Texture2D>("Surfaces/GraniteN"));
            var deck=stage.Finish("Creek crossing",.019f,0,5,"Wood");
            var root=Geometry.Node(stage.Root,"西坡环线");
            for(int j=0;j<Sections;j++){
                var g=SoilPatch(j,close,world.land.Height);
                if(!close)world.Flight?.Include(g);
                g.Spawn(root,"Windthrow "+j,soil,false);
                if(close)Plant(j,world,limit);
            }
            var upper=StreamDeck(close,out var legs);
            if(!close)world.Flight?.Include(upper);
            upper.Spawn(root,"雪溪栈道",deck,close);
            legs.Spawn(root,"Cedar supports",deck,close);
            if(!close)return;
            Thaw(stage,root,world,limit);
            var water=stage.Material("Water","Thaw creek");
            water.SetTexture("_Waves",Resources.Load<Texture2D>("Surfaces/GraniteN"));
            water.SetFloat("_Creek",1);
            water.SetTexture("_Foam",Resources.Load<Texture2D>("Surfaces/Cliff"));
            Runoff().Spawn(root,"Snow creek",water,false);
            var markers=new Fanions(stage);
            foreach(float gate in new[]{Slab,Creek}){
                foreach(float d in new[]{-36,-19,-6,17,32,69,86}){
                    float s=gate+d;
                    markers.Flag(Point(s,DirtLine(s)-Half(s)-.52f),Direction(s),-1,true,1.78f);
                    markers.Flag(Point(s,WoodLine(s)+(Board(s)?1.40f:2.52f)),Direction(s),1,false,1.78f);
                }
            }
            foreach(float s in crests){
                if(s>=Seam-32||Rail(s)>0)continue;
                int side=Curvature(s,3)>0?-1:1;
                markers.Flag(Point(s-6,side*(Half(s-6)+.47f)),Direction(s-6),side);
            }
            markers.Build();
        }
        internal void Plant(int n,Highlands world,WestCut.Treeline limit)
        {
            var rng=new System.Random(33451+n*37);
            float R(float lo,float hi)=>lo+(hi-lo)*(float)rng.NextDouble();
            var forest=world.trees;
            float start=Max(PatchEdge(n),67),end=Min(PatchEdge(n+1),Seam-76);
            for(int k=-1;k<=1;k+=2){
                for(float s=start;s<end;s+=R(4.8f,10.4f)){
                    float x=R(6,12)*k;
                    float width=Shoulder(s);
                    if(Edge(s,x)<2.47f||Abs(x)>width||Rail(s)>.11f&&Abs(x)<9)continue;
                    var p=Soil(s,x,width,world.land.Height)-Vector3.up*.45f;
                    float height=limit.Cap(p,R(8.8f,18.8f));
                    if(height<5.12f)continue;
                    bool gold=R(0,1)<.52f+.29f*Sin(s*.018f);
                    if(Abs(x)<8.4f&&R(0,1)<.29f)forest.Near(p,height,(int)R(55,80000),gold);
                    else forest.Tree(p,height,gold?1:0,R(0,3.14f),R(.82f,1),3);
                }
                for(float s=start;s<end;s+=R(.30f,.84f)){
                    float width=Shoulder(s),x=R(2.57f,8.71f)*k;
                    if(Edge(s,x)<.26f||Abs(x)>=width||Rail(s)>.08f&&Abs(x)<8)continue;
                    var p=Soil(s,x,width,world.land.Height)-Vector3.up*.03f;
                    int plant=R(0,1)<.72f?(int)R(0,3):(int)R(3,5);
                    forest.Underbrush(p,R(.22f,.86f),R(0,6.28f),plant,R(.68f,.98f));
                }
            }
            if(n%2==1||n==Sections-1)forest.Flush("West undergrowth "+n,true);
        }
    }
}
