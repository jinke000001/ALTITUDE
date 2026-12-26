using UnityEngine;
using static Altitude.Geometry;

namespace Altitude
{
    // At twilight both approaches share the same reflective road and bridge.
    // Only the closest runs of rail, blades and reflector posts are activated.
    public sealed class EastHighway
    {
        const int Span=192;
        const int Start=EastShelf.Start,End=EastShelf.End;
        readonly GameObject[] panels=new GameObject[(End-Start+Span-1)/Span];
        readonly EastShelf shelf;
        readonly EastPath path;
        readonly Studio studio;
        readonly Canopy trees;
        readonly Talus rubble=new Talus(21332);
        readonly System.Random random=new System.Random(77146);
        float R(float a,float b)=>a+(float)random.NextDouble()*(b-a);
        int shown=-100;
        readonly Vector3[][] ends={new Vector3[8],new Vector3[8]};

        public EastHighway(Studio s,EastShelf east,Material pavement,Canopy canopy,Material soil)
        {
            shelf=east;path=east.Path;
            studio=s;trees=canopy;
            var root=Node(s.Root,"东山口 · 风台至望桥台");
            if(s.Night)shelf.Check();
            var audit=shelf.Audit!=null?new System.Collections.Generic.List<Geometry>():null;
            for(int k=0;k<panels.Length;k++){
                int a=Start+k*Span,b=Mathf.Min(a+Span,End);
                var deck=new Geometry();var rock=new Geometry();
                deck.Ribbon(path,a,b,-4.98f,4.98f,0,0,Color.white,s.Night?.8f:2);
                for(int side=-1;side<=1;side+=2)Berm(rock,a,b,side);
                trees.Flight?.IncludeApproach(deck);
                deck.Spawn(root,"Approach "+a,pavement,false);
                rock.Spawn(root,"Embankment "+a,soil,false);
                var stones=new Geometry();
                Outcrops(stones,a,b);
                if(trees.Flight!=null&&path.Point(b).x<1550){
                    trees.Flight.River(rock,true);
                    trees.Flight.River(stones,true);
                }
                if(b==End)RiverProof.EndSlope(s,rock,stones);
                audit?.Add(stones);
                stones.Spawn(root,"Schist ribs "+a,soil,false);
                Plant(a,b);
                if(!s.Night)continue;
                panels[k]=studio.Layer("East rail "+a,()=>Detail(a,b));
                panels[k].SetActive(false);
            }
            new SnowSurvey(studio,shelf,root);
            if(audit!=null){
                foreach(var g in audit)shelf.Ground.Include(g);
                shelf.Check();
            }
            shelf.Done();
            Visit(End);
        }
        public void Visit(float s)
        {
            if(!studio.Night)return;
            int block=Mathf.FloorToInt((s-Start)/Span);
            if(block==shown)return;
            shown=block;
            int low=Mathf.Min(panels.Length-2,block-2);
            for(int i=0;i<panels.Length;i++){
                bool near=i>=low&&i<=block+3;
                if(panels[i].activeSelf!=near)panels[i].SetActive(near);
            }
        }
        void Detail(int a,int b)
        {
            var rail=new Geometry();var posts=new Geometry();
            var light=new Geometry();var arrows=new Geometry();
            for(int side=-1;side<=1;side+=2)
                EchoHighway.Barrier(path,a,b,side,rail,posts,light);
            foreach(var bend in EastRoute.Corners){
                if(bend.End<=a||bend.Start>=b||Mathf.Abs(bend.Degrees)<51)continue;
                float spacing=Mathf.Abs(bend.Degrees)>122?11:17;
                for(float s=bend.Start+14;s<bend.End-6;s+=spacing){
                    if(s>=a&&s<b)ProvingGround.Arrow(arrows,path,s,1.71f);
                }
            }
            rail.Spawn(studio.Root,"Armco",studio.armco,false);
            posts.Spawn(studio.Root,"Posts",studio.matte,false);
            arrows.Spawn(studio.Root,"Turn",studio.sign,false);
            light.Spawn(studio.Root,"Beacons",studio.amber,false);
        }
        static float Fade(float t,float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        void Berm(Geometry g,int a,int b,int side)
        {
            // Fill terminates below the actual triangle at each point. Facing,
            // snow cover and the width of the eroded shoulder vary continuously.
            int prev=-1;
            for(int s=a;s<=b;s++){
                var p=path.Point(s);
                float snow=Fade(p.y,616,784);
                float roll=Mathf.PerlinNoise(s*.032f+757,48.12f+side*4.18f);
                float fold=Mathf.PerlinNoise(s*.0124f+11,42.75f-side*17.7f);
                float tip=Mathf.PerlinNoise(s*.096f+22,12.5f+6.18f*side);
                float cut=Fade(shelf.Facing(s,side),-.12f,.80f)*Fade(fold,.25f,.63f);
                float level=(.22f+.85f*roll)*snow+cut*(.58f+2.51f*tip+4.07f*roll);
                float outer=12.94f+fold*4.5f;
                float start=5.44f+roll*.86f;
                float rib=start+1.6f+.33f*level+tip*.43f;
                var end=path.Point(s,outer*side);
                float bottom=shelf.Ground.Height(end.x,end.z)-p.y;
                if(float.IsInfinity(bottom))bottom=-2;
                int row=g.Count;
                void V(float distance,float height,float hue){
                    var v=path.Point(s,distance*side,height);
                    g.V(v,new Color(hue,hue,hue));
                }
                V(4.75f,-.047f,.48f);
                V(start,-.13f+.048f*tip,.72f);
                V(start+.28f,-.12f+.114f*level,.83f);
                V(start+.68f+.11f*level,.54f*level-.32f+.35f*tip,.86f);
                V(rib,level-.31f+.39f*tip,.97f);
                V(rib+1.17f,level*.76f-.48f+.92f*roll,.95f);
                V((rib+1.17f+outer)*.5f,Mathf.Lerp(level*.74f,bottom,.54f)-.55f,.97f);
                V(outer,bottom-2.68f,1);
                if(s==End)for(int n=0;n<8;n++)ends[side>0?1:0][n]=g.Vertex(row+n);
                if(prev>=0){
                    for(int n=0;n<7;n++)
                        if(side>0)g.Q(prev+n,row+n,row+n+1,prev+n+1);
                        else g.Q(prev+n,prev+n+1,row+n+1,row+n);
                }
                prev=row;
            }
        }
        // The last East bank ends at -80 and the Echo cutting starts at
        // -75. Stitch the two measured profiles without changing the road.
        internal void Stitch(Geometry span,Geometry rock,Geometry gravel,int side,int row)
        {
            var start=ends[side>0?1:0];
            var finish=new Vector3[side>0?14:8];
            finish[0]=gravel.Vertex(row);
            Vector3 edge=gravel.Vertex(row+1);
            if(side>0){
                for(int j=0;j<13;j++)finish[j+1]=rock.Vertex(j);
                // Overlap the inside of the cut with a short gravel lip.
                span.Quad(start[0],finish[0],edge,start[1],C(0x9B897A));
            }else{
                finish[1]=edge;
                for(int j=2;j<8;j++)
                    finish[j]=edge+Vector3.down*(j-1)*1.34f;
            }
            // Join two profiles of different resolution. A repeated far index
            // is a triangle fan, never a zero-area quad.
            int last=0;
            for(int j=1;j<finish.Length;j++){
                int i=Mathf.RoundToInt(7f*j/(finish.Length-1));
                var tint=j<=2?C(0x8A827A):C(0xC4C0B9);
                var a=start[last];var b=finish[j-1];var c=finish[j];
                int v=span.V(a,tint);
                span.V(b,tint);span.V(c,tint);
                if(side>0)span.T(v,v+1,v+2);else span.T(v,v+2,v+1);
                if(i!=last){
                    span.V(start[i],tint);
                    if(side>0)span.T(v,v+2,v+3);else span.T(v,v+3,v+2);
                }
                last=i;
            }
        }
        void Outcrops(Geometry g,int a,int b)
        {
            float Pick(float low,float high)=>rubble.Next(low,high);
            for(int j=a;j<b;j+=3)for(int side=-1;side<=1;side+=2){
                float s=j+Pick(-1.35f,1.33f);
                float exposed=Fade(shelf.Facing(s,side),-.27f,.7f);
                float crag=Mathf.PerlinNoise(733+s*.006f,42.11f+side*8.34f);
                if(Pick(0,1)>.085f+crag*(.37f+.62f*exposed))continue;
                float width=Pick(.53f,1.52f)+crag*crag*Pick(1.2f,6.1f);
                float shoulder=Pick(0,1);
                float t=7.2f+width*1.79f+shoulder*shoulder*35;
                if(side<0&&Mathf.Abs(s-62)<13&&t<32)continue;
                var core=path.Point(s,t*side);
                if(shelf.Distance(core.x,core.z)<7.8f+width*2.09f)continue;
                float ground=shelf.Ground.Height(core.x,core.z);
                if(float.IsInfinity(ground))continue;
                float height=width*Pick(.85f,1.35f)*(1+.92f*exposed);
                core.y=ground+height*Pick(-.27f,.45f);
                float tilt=Pick(-19,19);
                var shade=Color.Lerp(C(0x868282),C(0xF8FAFF),Pick(.33f,1));
                rubble.Block(g,core,new Vector3(width,height,width*.83f),shade,tilt,Pick(-12,12),7);
                if(shoulder>.61f)continue;
                for(int k=0;k<3;k++){
                    float u=Pick(.33f,.82f);
                    var q=path.Point(s+Pick(-2,2)*width,t*side);
                    q.y=shelf.Ground.Height(q.x,q.z);
                    if(float.IsInfinity(q.y)||shelf.Distance(q.x,q.z)<7.4f+width*u*2.09f)continue;
                    rubble.Block(g,q,new Vector3(width,height*.88f,width*.66f)*u,shade,tilt,Pick(-25,25),6);
                }
            }
        }
        void Plant(int a,int b)
        {
            for(int i=a;i<b;i++){
                if(path.Point(i).y>736)continue;
                for(int side=-1;side<=1;side+=2){
                    float u=R(0,1),offset=12+79*u*u;
                    var p=path.Point(i,offset*side);
                    float mass=Mathf.PerlinNoise(p.x*.012f,p.z*.011f);
                    if(R(0,1)>mass*1.19f||shelf.Distance(p.x,p.z)<12)continue;
                    float y=shelf.Ground.Height(p.x,p.z);
                    if(float.IsInfinity(y)||y>627+68*mass||y<11)continue;
                    p.y=y-.67f;
                    float t=R(0,1);
                    float foliage=Fade(y+67*(mass-.45f),597,418);
                    int species=t<.26f*foliage?2:t<foliage*(.44f+.55f*mass)?1:0;
                    float h=R(8,23)*Mathf.Lerp(1,.52f,Mathf.InverseLerp(433,684,y));
                    trees.Tree(p,h,species,R(0,3.1f),R(.41f,.94f),offset<22?3:2);
                    if(offset<20&&y<574&&mass>.4f)
                        trees.Underbrush(p+Vector3.up*.66f,R(.92f,3.23f),R(0,5.2f),species==0?2:1,R(.45f,.92f));
                    if(p.x>1270&&offset>30){
                        for(int k=0;k<2;k++){
                            var mid=path.Point(i+R(-5,5),R(84,220)*side);
                            float mount=shelf.Ground.Height(mid.x,mid.z);
                            if(float.IsInfinity(mount)||mount<19||mount>612+41*mass||shelf.Distance(mid.x,mid.z)<17)continue;
                            mid.y=mount-1.65f;
                            trees.Tree(mid,R(13,28),mount>575?0:species,R(0,3),R(.38f,.94f));
                        }
                    }
                }
            }
            if(path.Point(b).y<767)trees.Flush("East fir "+a);
        }
    }
}
