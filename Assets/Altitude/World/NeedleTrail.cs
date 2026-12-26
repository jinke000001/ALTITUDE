using UnityEngine;
using static Altitude.Geometry;
using static Altitude.WestSlope;
namespace Altitude
{
    public sealed class NeedleTrail
    {
        readonly Studio studio;
        readonly Highlands world;
        readonly Valley land;
        readonly WestSlope path;
        readonly Canopy trees;
        readonly Material dirt, boards, chips;
        readonly Talus t=new Talus(2518);
        readonly bool close;
        float R(float a,float b)=>t.Next(a,b);
        Vector3 At(float s,float x,float dy=0)=>path.Point(s,x,dy,true);
        public NeedleTrail(Studio s,Highlands region,bool detail)
        {
            studio=s;world=region;land=region.land;path=land.West;trees=region.trees;close=detail;
            dirt=s.Material("Singletrack","Gold pine singletrack");
            dirt.SetTexture("_Earth",Resources.Load<Texture2D>("Surfaces/Trail"));
            dirt.SetTexture("_Floor",Resources.Load<Texture2D>("Surfaces/Fallen"));
            dirt.SetTexture("_Normal",Resources.Load<Texture2D>("Surfaces/TrailN"));
            dirt.SetTexture("_Scree",Resources.Load<Texture2D>("Surfaces/Granite"));
            boards=s.Finish("Larch deck",.019f,0,5,"Wood");
            chips=s.Material("Ridges","Lichen outcrops");
            chips.SetTexture("_BaseMap",Resources.Load<Texture2D>("Surfaces/Granite"));
            chips.SetTexture("_Normal",Resources.Load<Texture2D>("Surfaces/GraniteN"));
            chips.SetTexture("_Ground",Resources.Load<Texture2D>("Surfaces/Fallen"));
            chips.SetFloat("_BedRock",1);
            int chunk=close?42:110;
            for(int begin=-21;begin<path.Length+22;begin+=chunk){
                var end=Mathf.Min(begin+chunk,path.Length+22);
                BuildBed(begin,end);
                if(close)Forest(begin,end);
            }
            Deck();Landing();
            if(close){
                Rill();Ribbons();
            }
        }
        void Ribbons()
        {
            var marks=new Fanions(studio);
            foreach(float s in new[]{60f,79f,99f,148f,334f,381f,403f,422f,441f,516f,534f,571f,634f,699f,715f,736f,754f,795f,847f,868f}){
                int side=path.Line.Curvature(s,4)>0?-1:1;
                marks.Flag(At(s,(TrailHalf(s)+.34f)*side),path.Line.Direction(s),side);
            }
            // Seen well before the branch commits at 199 m. The same colours
            // continue on both sides after the two surfaces separate.
            foreach(float s in new[]{166f,183.5f,195f}) {
                float edge=TrailHalf(s)+.44f;
                marks.Flag(At(s,edge),path.Line.Direction(s),1,false,2.02f);
                marks.Flag(At(s,-edge),path.Line.Direction(s),-1,true,2.02f);
            }
            foreach(float s in new[]{211f,218f,279f,284f}){
                float x=Planks(s);
                marks.Flag(At(s,x+1.81f),path.Line.Direction(s),1,false,1.75f);
                marks.Flag(At(s,Loose(s)-TrailHalf(s)-.22f),path.Line.Direction(s),-1,true,1.75f);
            }
            for(int i=0;i<3;i++){
                float s=path.Length-13+6.5f*i;
                foreach(int side in new[]{-1,1})
                    marks.Flag(At(s,side*(TrailHalf(s)+.18f)),path.Line.Direction(s),side,false,2.49f);
            }
            marks.Build();
        }
        float BedHeight(float s,float x,Vector3 p,float edge)
        {
            p.y=path.Dirt(s,x);
            float noise=Mathf.PerlinNoise(117+p.x*.27f,p.z*.19f+8);
            float strength=s<114&&WestCut.Clear(p.x,p.z,8)?Mix(Mathf.Abs(x),3.1f,5.4f):1;
            p.y+=strength*Mix(edge,-.85f,2.62f)*((noise-.41f)*.86f+.11f*Mathf.Sin(s*.49f+x*.63f));
            float y=BedY(s,x,p);
            return s<=114&&Mathf.Abs(x)>=2.8f?WestCut.Open(s,x,p,y,land.Height(p.x,p.z)):y;
        }
        float BedY(float s,float x,Vector3 p)
        {
            float edge=Mix(Mathf.Abs(x),8.9f,14);
            float under=p.y;
            if(edge>0)under=Mathf.Lerp(p.y,land.Height(p.x,p.z)-1.67f,edge);
            // At the west bank the lookout runs diagonally towards the bridge.
            // Clip all levels of detail against one plane. Linear interpolation
            // between safe vertices then guarantees safe triangles as well.
            if(s>path.Length-24)under=WestAbutment(under,p.z);
            return under;
        }
        static float WestAbutment(float ground,float z)
        {
            return Mathf.Min(ground,Redbow.Y-.69f+1.73f*(z-6.41f));
        }
        void BuildBed(float start,float end)
        {
            var bed=new Geometry();
            int n=Mathf.CeilToInt((end-start)*(close?2.35f:.73f));
            int cross=close?31:11;
            int row=cross*2+1;
            for(int k=0;k<=n;k++){
                float s=Mathf.Lerp(start,end,k/(float)n);
                float cut=Fork(s);
                var center=path.Line.At(s);var right=path.Line.Side(s);
                for(int j=-cross;j<=cross;j++){
                    float u=j/(float)cross;
                    float x=u*(9.52f+4.87f*u*u);
                    var p=center+right*x;
                    float edge=TrailEdge(s,x);
                    float rough=Mix(edge,-.85f,2.62f);
                    p.y=BedHeight(s,x,p,edge);
                    float tint=(1.02f-.28f*rough)*(1-.42f*cut*Window(s,213,228,263,282)*Mix(x,-2,2));
                    if(s< -14)p.y-=Mix(s,-14,-21)*4;
                    float endFall=Mix(s,path.Length+16,path.Length+22);
                    p.y-=endFall*4.24f;
                    int a=bed.V(p,new Color(tint,tint,tint),edge,x-Loose(s));
                    if(k!=0&&j!=-cross)bed.Q(a-row-1,a-1,a,a-row);
                }
            }
            if(!close)world.Flight?.Include(bed);
            bed.Spawn(studio.Root,"Fir loam "+start,dirt,false);
        }
        void Deck()
        {
            var g=new Geometry();var frame=new Geometry();var hardware=new Geometry();
            int count=close?204:36;
            float step=(BoardEnd-BoardStart)/count;
            Vector3 Spot(float s,float x=0,float h=0)
            {
                float offset=Planks(s)+x;
                var p=path.Line.At(s)+path.Line.Side(s)*offset;
                p.y=path.Deck(s,offset)+h;
                return p;
            }
            for(int i=0;i<count;i++){
                float s=BoardStart+step*i;
                float a=WoodHalf+R(-.04f,.039f),b=WoodHalf+R(-.05f,.037f);
                float s1=s+.007f,s2=s+step-.007f;
                var l=Spot(s1,-a);var r=Spot(s1,b);
                var ll=Spot(s2,-a);var rr=Spot(s2,b);
                var c=Color.Lerp(C(0xC7BCAF),C(0xFFFFFF),R(.11f,1));
                float v0=R(.04f,.86f);
                int k=g.V(l,c,0,v0);
                g.V(ll,c,0,v0+.095f);g.V(rr,c,1.33f,v0+.095f);g.V(r,c,1.33f,v0);
                g.Q(k,k+1,k+2,k+3);
                if(!close)continue;
                var depth=Vector3.down*.118f;
                frame.Quad(l+depth,l,r,r+depth,C(0x624736));
                frame.Quad(l+depth,ll+depth,ll,l,C(0x917355));
                frame.Quad(r+depth,r,rr,rr+depth,C(0x77593F));
                foreach(int side in new[]{-1,1}){
                    float x=side*1.22f;
                    var p=Spot(s+step*.49f,x,.004f);
                    hardware.Box(p,new Vector3(.045f,.014f,.045f),C(0x514A46));
                    if(i%3==0){
                        var q=Quaternion.LookRotation(Spot(s2)-Spot(s1));
                        hardware.Box(Spot(s+.14f,side*1.381f,.015f),new Vector3(.067f,.021f,.19f),C(0xFF9D29),q);
                    }
                    if(i%12!=0)continue;
                    var top=Spot(s,.99f*side,-.31f);
                    var bottom=top;bottom.y=path.Dirt(s,Planks(s)+.99f*side)-.71f;
                    if(bottom.y>top.y-.15f)bottom.y=top.y-.45f;
                    frame.Beam(top,bottom,.21f,.21f,C(0x775235));
                    if(i+12<=count)frame.Beam(top,Spot(s+step*12,.99f*side,-.31f),.17f,.29f,C(0x614639));
                }
            }
            g.Spawn(studio.Root,"金松木道 • 60 m",boards);
            frame.Spawn(studio.Root,"Deck pilings",studio.matte);
            hardware.Spawn(studio.Root,"Amber reflectors",studio.metal,false);
        }
        void Landing()
        {
            var woodwork=new Geometry();
            var edge=new Geometry();
            var legs=new Geometry();
            float start=path.Length;
            for(int i=-2;i<=16;i++){
                var a=At(start+i,-4,-.22f);
                var b=At(start+i,4,-.22f);
                if(i<16){
                    var c=At(start+i+1,-4,-.21f);
                    var d=At(start+i+1,4,-.21f);
                    legs.Quad(a-Vector3.up*9,c-Vector3.up*9,c,a,C(0x786653));
                    legs.Quad(b-Vector3.up*9,b,d,d-Vector3.up*9,C(0x786653));
                }
                if(i%2==0&&i>=0){
                    foreach(int side in new[]{-1,1}){
                        var post=At(start+i,side*3.39f);
                        woodwork.Tube(post-Vector3.up*.77f,post+Vector3.up*1.04f,.085f,.068f,C(0x765539),7);
                        if(i==16||i>7&&side>0)continue;
                        foreach(float h in new[]{.36f,.92f})
                            woodwork.Beam(post+Vector3.up*h,At(start+i+2,side*3.39f,h),.107f,.118f,C(0xAD8561));
                    }
                }
            }
            for(int i=-3;i<=3;i++){
                var a=At(start+16,i*1.13f);
                woodwork.Tube(a-Vector3.up*.39f,a+Vector3.up*1.08f,.08f,.08f,C(0x67492D),7);
                if(i==3)break;
                var b=At(start+16,(i+1)*1.13f);
                foreach(float h in new[]{.42f,.95f})
                    woodwork.Beam(a+Vector3.up*h,b+Vector3.up*h,.09f,.14f,C(0xA97A55));
            }
            // The finish is a view point, with an open exit onto the west landing.
            for(int i=-6;i<6;i++){
                float x=.38f*i;float end=x+.38f;
                for(int j=0;j<2;j++){
                    float s=start+j*.38f;
                    var c=C((i+j)%2==0?0xF3EBCE:0x403429);
                    edge.Quad(At(s,x,.048f),At(s+.38f,x,.048f),At(s+.38f,end,.048f),At(s,end,.048f),c);
                }
            }
            if(!close){world.Flight?.Include(legs);world.Flight?.Include(woodwork);}
            legs.Spawn(studio.Root,"Bridgehead stone",studio.cliff);
            woodwork.Spawn(studio.Root,"West lookout",studio.matte);
            edge.Spawn(studio.Root,"Enduro finish",studio.matte,false);
        }
        void Rill()
        {
            var g=new Geometry();
            var stream=studio.Material("Water","Mountain creek");
            stream.SetTexture("_Waves",Resources.Load<Texture2D>("Surfaces/GraniteN"));
            stream.SetTexture("_Foam",Resources.Load<Texture2D>("Surfaces/Cliff"));
            // Both banks run below the *rendered* ground. No hanging ribbon
            // when looking across the stream from the lower dirt line.
            var boulders=new Geometry();
            var stones=new Talus(174);
            const int half=13,row=half*2+1;
            for(int j=0;j<=204;j++){
                float s=222+j*.25f;
                float a=Planks(s)+.87f*Mathf.Sin(s*.174f-1.3f)+.28f;
                float wet=Window(s,222,232,262,273);
                float width=(3.93f+.48f*Mathf.Cos(s*.51f))*(.71f+.29f*wet);
                float h=path.Dirt(s,4)+.54f+.083f*Mathf.Sin(s*.39f);
                for(int n=-half;n<=half;n++){
                    float f=n/(float)half;
                    float x=a+width*f;
                    var p=At(s,x);
                    float y=BedHeight(s,x,p,TrailEdge(s,x));
                    float cap=Mathf.Min(h+.046f*Mathf.Sin(x*3.15f+s*1.1f),path.Deck(s,x)-.74f);
                    float w=wet*(1-Mix(Mathf.Abs(f),.67f,1));
                    p.y=Mathf.Min(cap,Mathf.Lerp(y-.52f,y+.77f,w));
                    int v=g.V(p,Color.white,f,.18f+.18f*Mathf.Sin(s*1.12f+f));
                    if(n!=-half&&j!=0)g.Q(v-row-1,v-1,v,v-row);
                    if(w<.25f||w>.87f||stones.Next(0,1)>.28f)continue;
                    var r=stones.Next(.083f,.5f);
                    p.y=y-.09f;
                    stones.Block(boulders,p,new Vector3(r,r*stones.Next(.36f,1.05f),r*.78f),
                        Color.Lerp(C(0x728285),C(0xADB3AC),stones.Next(0,1)),stones.Next(-38,28),12,6);
                }
            }
            boulders.Spawn(studio.Root,"Shingle and river stones",chips,false);
            g.Spawn(studio.Root,"Snowmelt",stream,false);
        }
        void Forest(float start,float end)
        {
            var rocks=new Geometry();var flecks=new Geometry();Geometry offPath=null;
            for(int side=-1;side<=1;side+=2){
                for(float s=start;s<end;s+=R(2.23f,5.6f)){
                    float x=R(4.11f,10.63f)*side;
                    if(s>190&&s<304)x=R(8.4f,11.4f)*side;
                    var p=At(s,x);
                    if(p.z<27||s>219&&s<275&&x>0&&x<9.8f||TrailEdge(s,x)<1.65f||(side<0&&s>180&&s<263))continue;
                    p.y=BedY(s,x,p)-.52f;
                    float size=R(11.2f,25.4f);
                    bool gold=R(0,1)<(.51f+.32f*Mathf.Sin(s*.043f));
                    bool clear=s<114&&WestCut.Clear(p.x,p.z,10);
                    if(R(0,1)>.42f||Mathf.Abs(x)<6.8f){
                        int seed=(int)R(10,80000);
                        if(!clear)trees.Near(p,size,seed,gold);
                    }else{
                        float angle=R(.01f,3.1f),tone=R(.79f,1);
                        if(!clear)trees.Tree(p,size,gold?1:0,angle,tone,3);
                    }
                }
                for(float s=start;s<end;s+=R(.7f,2.62f)){
                    float x=R(3.5f,11.1f)*side;
                    if(TrailEdge(s,x)<.34f||Raised(s)&&Mathf.Abs(Planks(s)-x)<1.98f)continue;
                    var p=At(s,x);
                    p.y=BedY(s,x,p)-.17f;
                    float r=R(.36f,1.48f);
                    float core=TrailEdge(s,x);
                    r=Mathf.Min(r,Mathf.Max(.082f,core*.48f));
                    if(s>BoardStart-6&&s<BoardEnd+6){
                        // A rock is randomly rotated and stratified, so its radius can
                        // extend beyond its placement centre and the adjacent slat.
                        float room=Mathf.Abs(x-Planks(s))-WoodHalf-.32f;
                        r=Mathf.Min(r,Mathf.Max(.02f,room*.39f));
                    }
                    if(s>path.Length-2)r*=.31f;
                    if(p.z<7.64f)continue;
                    var visible=s<114&&WestCut.Clear(p.x,p.z,8)?(offPath??=new Geometry()):rocks;
                    t.Block(visible,p,new Vector3(r*1.11f,r*.67f,r),C(0xD7CAB6)*R(.72f,1),R(-8,8),R(-12,13),6);
                }
                for(float s=start;s<end;s+=.165f){
                    float x=side*R(1.65f,8.05f);
                    float gap=TrailEdge(s,x);
                    if(gap<-.25f||Raised(s)&&Mathf.Abs(Planks(s)-x)<1.78f)continue;
                    var p=At(s,x);
                    float rough=Mix(gap,-.85f,2.62f);
                    float noise=Mathf.PerlinNoise(117+p.x*.27f,p.z*.19f+8);
                    p.y+=rough*((noise-.41f)*.86f+.11f*Mathf.Sin(s*.49f+x*.63f));
                    p.y=BedY(s,x,p)-.004f;
                    var autumn=R(0,1)+Mathf.Sin(s*.23f)>.88f;
                    float tone=R(.65f,1);
                    float size=R(.29f,.81f)*Mix(gap,-.59f,1.13f);
                    float u=R(0,1)+Mathf.PerlinNoise(p.x*.22f,p.z*.22f)*.51f;
                    int plant=autumn?(u<.48f?2:u<.95f?1:3):(u<.75f?0:u<1.1f?4:3);
                    if(plant==2)size*=1.16f;
                    float turn=R(.1f,6.28f);
                    if(!(s<114&&WestCut.Clear(p.x,p.z,7)))trees.Underbrush(p,size,turn,plant,tone);
                }
                for(float s=start;s<end;s+=.061f){
                    float x=side*(.83f+3.6f*Mathf.Sqrt(R(0,1)))+Loose(s);
                    float gap=TrailEdge(s,x);
                    if(gap<-.91f&&R(0,1)<.62f)continue;
                    var p=At(s,x,.024f);
                    float size=R(.017f,.11f);
                    var a=path.Line.Side(s)*size;
                    var b=path.Line.Direction(s)*size*R(.33f,1.3f);
                    var c=Color.Lerp(C(0x674734),C(0xD39748),R(0,1));
                    if(!(s<114&&WestCut.Clear(p.x,p.z,7)))flecks.Quad(p-a,p+b,p+a,p-b,c);
                }
            }
            trees.Flush("Near the trail "+start,true);
            rocks.Spawn(studio.Root,"Moraine "+start,chips,true);
            flecks.Spawn(studio.Root,"Fallen needles "+start,studio.matte,false);
        }
    }
}
