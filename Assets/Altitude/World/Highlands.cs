using UnityEngine;
using static Altitude.Geometry;
namespace Altitude
{
    /// The same shore, deck, river and village are seen below and above the clouds.
    public sealed class Highlands
    {
        readonly Studio studio;
        readonly MountainPath path;
        public readonly Canopy trees;
        public readonly Valley land;
        public EastShelf East=>land.East;
        public readonly EastHighway Pass;
        public readonly FlightSurface Flight;
        readonly System.Random rng=new System.Random(7291);
        float R(float a,float b)=>Mathf.Lerp(a,b,(float)rng.NextDouble());

        public Highlands(Studio s,MountainPath road,bool flying=false)
        {
            studio=s;path=road;
            var sky=s.Material("StormSky","Cloud break");
            sky.SetTexture("_Sky",Resources.Load<Texture2D>("Surfaces/"+(s.Night?"Twilight":"Day")));
            sky.SetFloat("_Dusk",s.Night?1:0);
            s.Sky=sky;RenderSettings.skybox=sky;
            s.Cam.clearFlags=CameraClearFlags.Skybox;
            trees=new Canopy(s);
            land=new Valley(s,path,trees);
            if(flying){Flight=new FlightSurface(land);trees.Flight=Flight;}
            var inlet=new Moraine();
            trees.CanPlant=inlet.Clear;
            land.Build();
            trees.CanPlant=null;
            new LakeShore(studio,land,trees,inlet);
            SaddleStation.Build(studio,land,trees);
            Village();
            new StoneGate(s,this);
            Pass=new EchoHighway(s,path,East,trees,land.Soil,Flight).Pass;
            Cuttings();
            trees.ShoreTrees();
        }
        void Village()
        {
            var walls=new Geometry();var lights=new Geometry();
            var node=Node(studio.Root,"白石村");
            var details=new Geometry();
            // Never spend the layout stream on light switches. The aircraft,
            // driver and glider must all see the same hamlet.
            var windows=new System.Random(3491);
            // In this one batch alpha selects masonry, fired clay or plaster.
            // All surfaces remain opaque.
            static Color Coat(Color tone,float surface){tone.a=surface;return tone;}
            var timber=C(0x4B3328); var slate=C(0x3F464F);
            for(int k=0;k<62;k++){
                float x=-185-(k%9)*20+R(-3,3),z=-125+(k/9)*25+R(-5,5);
                if(StoneLine.Clearing(x,z)||land.OnBikePath(x,z)||Mathf.Abs(z)<22&&x>-310)continue;
                float y=land.Height(x,z);
                float a=land.Height(x-6,z-6),b=land.Height(x+6,z-6),d=land.Height(x+6,z+6),e=land.Height(x-6,z+6);
                float upper=Mathf.Max(Mathf.Max(a,b),Mathf.Max(d,e));
                float lower=Mathf.Min(Mathf.Min(a,b),Mathf.Min(d,e));
                if(upper-lower>9.5f||y<29)continue;
                y=Mathf.Max(y,upper-1.23f);
                if(y<9)continue;
                // Keep the hand-sited terraces out of the switchback and its
                // shoulders. Select after the original lot filter so the rest
                // of the village keeps its footprints, tree sizes and colours.
                if(k is 16 or 24 or 32 or 33 or 40){
                    var lot=k switch{
                        16=>new Vector2(-316.4f,-110f),
                        24=>new Vector2(-302f,-98.8f),
                        32=>new Vector2(-309.2f,-42.8f),
                        33=>new Vector2(-331.6f,-66.8f),
                        _=>new Vector2(-251.6f,-34.8f)
                    };
                    x=lot.x;z=lot.y;
                    y=land.Triangle(x,z);
                    for(int i=-1;i<=1;i+=2)for(int j=-1;j<=1;j+=2)
                        y=Mathf.Max(y,land.Triangle(x+6*i,z+6*j)-1.23f);
                }
                var p=new Vector3(x,y,z);
                var q=Quaternion.Euler(0,R(18,57),0);
                float h=R(3,7.7f),w=R(6.7f,10.8f),l=R(5,8.7f);
                Color white=Color.Lerp(C(0xABA19E),C(0xEDE5D8),R(0,1));
                white.a=.75f;
                walls.Box(p+Vector3.up*(h*.5f-4),new Vector3(w,h+8,l),white,q);
                walls.Box(p-Vector3.up*6.65f,new Vector3(w+.92f,13.5f,l+.93f),Coat(C(0x908477),.25f),q);
                walls.Box(p+Vector3.up*.25f,new Vector3(w+1.18f,.31f,l+1.18f),C(0x9A9585),q);
                Vector3 Local(float xx,float yy,float zz)=>p+q*new Vector3(xx,yy,zz);
                var ridge=Local(0,h+l*.244f,0);
                Color tile=Color.Lerp(slate,C(0x75463C),.21f+.18f*Mathf.Sin(k*.86f));
                walls.Box(ridge,new Vector3(w+1.43f,.25f,.41f),tile,q);
                walls.Box(Local(0,h-.21f,0),new Vector3(w+.13f,.27f,l+.17f),timber,q);
                if(h>5.28f)walls.Box(Local(0,h-3.04f,0),new Vector3(w+.16f,.17f,l+.18f),timber,q);
                for(int side=-1;side<=1;side+=2){
                    float flank=side*w*.5f;
                    int apex=walls.V(Local(flank,h+l*.244f,0),white);
                    int left=walls.V(Local(flank,h,-l*.5f),white);
                    int right=walls.V(Local(flank,h,l*.5f),white);
                    walls.T(apex,side>0?right:left,side>0?left:right);
                    var pitch=q*Quaternion.Euler(side*26,0,0);
                    walls.Box(Local(0,h+l*.122f,side*l*.25f),new Vector3(w+1.38f,.23f,l*.556f+1.5f),Coat(tile*1.19f,.5f),pitch);
                    details.Box(Local(0,h-.31f,side*(l*.5f+.61f)),new Vector3(w+1.44f,.25f,.17f),timber,q);
                    for(int corner=-1;corner<=1;corner+=2){
                        details.Box(Local(flank,.5f*h,corner*(l*.5f-.06f)),new Vector3(.18f,h,.22f),timber,q);
                        var end=Local(flank+side*.04f,h-1.53f,corner*l*.219f);
                        details.Box(end,new Vector3(.14f,1.64f,1.13f),C(0x232936),q);
                        if(studio.Night&&(k+side+corner)%4==0){
                            for(int panel=-1;panel<=1;panel+=2)
                                lights.Box(end+q*new Vector3(side*.09f,0,panel*.23f),new Vector3(.047f,1.33f,.39f),C(0xED8849),q);
                        }
                    }
                    for(int i=-1;i<2;i++){
                        var door=Local(i*w*.307f,h-1.58f,side*(l*.5f+.08f));
                        float pane=Mathf.Min(1.36f,w*.153f);
                        details.Box(door,new Vector3(pane+.26f,1.69f,.18f),C(0x292B2D),q);
                        details.Box(door+Vector3.down*.91f,new Vector3(pane+.52f,.17f,.41f),timber,q);
                        bool on=studio.Night&&windows.NextDouble()<.61;
                        Color lamp=Color.Lerp(C(0xFFD797),C(0xD76B25),.48f+.41f*Mathf.Sin(k+side+i*1.36f));
                        if(on){
                            for(int panel=-1;panel<=1;panel+=2)
                                lights.Box(door+q*new Vector3(panel*pane*.26f,0,side*.116f),new Vector3(pane*.44f,1.38f,.062f),lamp,q);
                        }
                        details.Box(door+q*new Vector3(0,.24f,side*.168f),new Vector3(pane,.088f,.067f),timber,q);
                        if(h>5.76f){
                            var lowerDoor=Local(i*w*.307f,h-4.48f,side*(l*.5f+.057f));
                            details.Box(lowerDoor,new Vector3(pane+.17f,1.9f,.173f),i==0?timber:C(0x2C3034),q);
                            if(studio.Night&&!on&&i!=0)
                                lights.Box(lowerDoor+q*Vector3.forward*(side*.088f),new Vector3(pane*.81f,1.37f,.092f),lamp*.78f,q);
                        }
                    }
                }
                // Short projecting galleries break the roof shadow. Keep
                // railings inside the eaves so they need no extra flight cells.
                Color stain=Color.Lerp(C(0x562F21),C(0xAB4A28),.5f+.41f*Mathf.Sin(2.3f*k));
                for(int side=-1;side<=1;side+=2){
                    float shelf=h-2.74f;
                    float edge=side*(l*.5f+.64f);
                    if(h>4.87f&&(side>0||k%2==0)){
                        details.Box(Local(0,shelf,edge-.17f*side),new Vector3(w+.26f,.169f,.94f),timber,q);
                        details.Box(Local(0,shelf+.91f,edge+.21f*side),new Vector3(w+.31f,.116f,.142f),stain,q);
                        for(int bar=-4;bar<=4;bar++)
                            details.Box(Local(w*.122f*bar,shelf+.46f,edge+.218f*side),
                                new Vector3(bar%2==0?.149f:.076f,.93f,.123f),bar%2==0?timber:stain,q);
                    }else if(h<4.87f){
                        for(int bay=-1;bay<=1;bay+=2){
                            float px=bay*(w*.386f+.52f);
                            details.Box(Local(px,h-1.58f,side*(l*.5f+.105f)),new Vector3(.41f,1.72f,.135f),stain,q);
                        }
                    }
                    // Stone corner quoins and a dividing course give the tall
                    // downhill face of a cellar a legible scale in the air.
                    for(int c=-1;c<=1;c+=2)
                        details.Box(Local(side*(w*.5f+.409f),-4.5f,c*(l*.5f+.416f)),
                            new Vector3(.33f,9.16f,.33f),C(0x72675A),q);
                    details.Box(Local(0,-2.93f,side*(l*.5f+.49f)),new Vector3(w+.96f,.178f,.174f),C(0x554B42),q);
                }
                var chimney=Local(-w*.33f,h+.82f,0);
                walls.Box(chimney,new Vector3(.79f,4.2f,.83f),C(0x907461),q);
                details.Box(chimney+Vector3.up*2.17f,new Vector3(.99f,.18f,1.02f),slate,q);
                var foot=p+new Vector3(R(5,8),0,-7);
                foot.y=land.Triangle(foot.x,foot.z)-.22f;
                if(!land.OnBikePath(foot.x,foot.z))trees.Tree(foot,R(6,16),k%3,R(0,3),R(.27f,.83f));
            }
            RiverProof.Village(studio,walls,details,lights);
            Flight?.Include(walls);
            walls.Spawn(node,"Plaster and slate",studio.Finish("Baishi stone and tile",.017f,0,12,"Granite"));
            details.Spawn(node,"Lintels and timber",studio.matte,false);
            lights.Spawn(node,"Lit windows",studio.Finish("Window",0,3.65f),false);
            trees.Flush("Orchard");
        }
        static float Up(float s,float start,float end)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,end,s));
        static float Face(float s,int side)
        {
            if(side>0)return (1-Up(s,798,840))*(1-Up(s,246,292)*(1-Up(s,361,423))*.91f);
            return Up(s,821,857)*(1-Up(s,1246,1283));
        }
        static float SignClearance(float s,int side)
        {
            float room=0;
            foreach(var turn in EchoRoute.Corners){
                if(side*turn.Sign>=0||turn.Start>EchoRoute.Length||s<turn.Start+6||s>turn.End+3)continue;
                for(float board=turn.Start+13;board<turn.End-5;board+=14){
                    float u=Mathf.Abs(s-board);
                    if(u<6)room=Mathf.Max(room,1.86f*(1-Up(u,1.1f,6)));
                }
            }
            return room;
        }
        void Cuttings()
        {
            var apron=studio.Finish("Washed gravel",.072f,0,studio.Night?7:0,"Fallen");
            apron.SetTexture("_Normal",Resources.Load<Texture2D>("Surfaces/GraniteN"));
            apron.SetVector("_Tuning",new Vector4(.71f,.072f,0,studio.Night?7:0));
            var transition=new Geometry();
            var crag=new Talus(9187);
            for(int s0=-75;s0<=1900;s0+=100){
                var face=new Geometry();var shoulder=new Geometry();
                int inside=0;
                for(int side=-1;side<=1;side+=2){
                    if(side>0)inside=shoulder.Count;
                    int last=-1; bool connected=false;
                    for(int j=0;j<=80;j++){
                        float s=s0+j*1.25f;
                        if(s>1475&&s<1779){last=-1;connected=false;continue;}
                        float v=Face(s,side);
                        float wave=Mathf.PerlinNoise(s*.043f+57,26.52f);
                        float clear=SignClearance(s,side);
                        float r=4.92f+.3f*wave+clear*v;
                        // Recess the outer skirt under the rock foot. Previously it
                        // dropped straight down before meeting the sloping face.
                        // The first metre of cut may recede by 2.1 m at full height.
                        float toe=r+v*2.22f;
                        var p=path.Point(s,toe*side,-.07f);
                        float h=(4.6f+wave*6.3f+2.87f*Mathf.Sin(s*.073f))*v;
                        // Keep the vertical retaining face from bending the gravel normals outwards.
                        // One metre of shoulder gets the same texel density at a sign and in a bend.
                        float len=(toe-4.78f)*.45f;
                        int a=shoulder.V(path.Point(s,4.78f*side,-.053f),C(0xC1BDC1),0,s*.45f);
                        int b=shoulder.V(p,C(0xA9A59B),len,s*.45f);
                        shoulder.V(p,C(0x786D62),.07f,s*.22f);
                        shoulder.V(p+Vector3.down*5,C(0x615A55),1.17f,s*.22f);
                        if(connected){
                            if(side>0){shoulder.Q(a-4,a,b,b-4);shoulder.Q(b-3,b+1,b+2,b-2);}
                            else{shoulder.Q(a-4,b-4,b,a);shoulder.Q(b-3,b-2,b+2,b+1);}
                        }
                        connected=true;
                        if(v<.005f){last=-1;continue;}
                        int row=face.Count;
                        Vector3 lip=p;
                        for(int i=0;i<=10;i++){
                            float u=i*.1f;
                            float noise=Mathf.PerlinNoise(133+s*.161f+u*3.4f,106+u*4.33f);
                            float bulge=(noise-.37f)*2.6f+Mathf.Sin(5.12f*u+wave)*.63f;
                            float outward=Mathf.Max(.034f,u*h*.47f+bulge*.74f*Mathf.Min(1,u*11))*v;
                            var pt=path.Point(s,side*(r+outward),-1+(h+1.4f)*u);
                            if(i==10)lip=pt;
                            float value=R(.6f,.89f);
                            int id=face.V(pt,new Color(value,value,value),s*.153f+u*.44f,u*h*.165f);
                            if(i!=0&&last>=0){
                                if(side>0)face.Q(last+i-1,id-1,id,last+i);
                                else face.Q(last+i-1,last+i,id,id-1);
                            }
                        }
                        // A narrow soil shelf sits behind the actual, irregular crest.
                        // Plant roots in that shelf, never in the air in front of the cliff.
                        var edge=lip+(path.Point(s,side)-path.Point(s))*(.54f+1.94f*wave);
                        edge.y=lip.y-.26f+.51f*wave;
                        face.V(edge,C(0x796950),s*.153f,(h+1.84f)*.165f);
                        face.V(path.Point(s,side*(r+h*.89f+4),-3),C(0x867D6B),s*.153f,4);
                        if(last>=0){
                            for(int i=10;i<12;i++){
                                if(side>0)face.Q(last+i,row+i,row+i+1,last+i+1);
                                else face.Q(last+i,last+i+1,row+i+1,row+i);
                            }
                        }
                        // Stratified 3D rocky outcrops embedded into the highway cut wall (strictly
                        // clear of s0 == -75 East Pass flight seam checks, road shoulder and signs).
                        if(s0>=25&&s>=50&&s<=1458&&v>.45f&&h>3.4f&&clear<.08f&&j>0&&j%6==2){
                            float tone=crag.Next(.54f,.86f);
                            var rockTint=new Color(tone*.94f,tone*.96f,tone*1.03f,1);
                            var inWall=(path.Point(s,side)-path.Point(s)).normalized;
                            var alongWall=(path.Point(s+1)-path.Point(s)).normalized;
                            // Lower/mid chiseled rock buttress catching headlights along the cut wall.
                            // Equal XZ radius + safe wall embed ensures vertices stay >5.6 m from road centre.
                            float rad=crag.Next(1.38f,1.98f),sy=crag.Next(1.85f,3.05f);
                            var midPt=face.Vertex(row+3);
                            var buttress=midPt+inWall*(rad*.92f+.38f)+Vector3.up*crag.Next(-.10f,.42f);
                            crag.Block(face,buttress,new Vector3(rad,sy,rad*crag.Next(.88f,1.06f)),rockTint,crag.Next(-16,16),side*crag.Next(-22,-6),7);
                            // Companion fractured slab stepped alongside for layered geological strata.
                            float subR=rad*crag.Next(.64f,.86f);
                            var flank=midPt+inWall*(subR*.90f+.34f)+alongWall*crag.Next(-2.3f,2.3f)+Vector3.up*crag.Next(.18f,1.05f);
                            crag.Block(face,flank,new Vector3(subR,sy*.82f,subR*crag.Next(.85f,1.06f)),rockTint*.88f,crag.Next(-18,18),side*crag.Next(-24,-6),7);
                            // Upper tilted slate rib breaking the top silhouette of the cliff cut.
                            if(h>5.0f&&crag.Next(0,1)<.84f){
                                float uRad=crag.Next(1.48f,2.18f),uy=crag.Next(1.85f,3.15f);
                                var hiPt=face.Vertex(row+7);
                                var rib=hiPt+inWall*(uRad*.90f+.34f)+Vector3.up*crag.Next(-.12f,.55f);
                                crag.Block(face,rib,new Vector3(uRad,uy,uRad*crag.Next(.88f,1.06f)),rockTint*.92f,crag.Next(-20,20),side*crag.Next(-26,-8),7);
                            }
                        }
                        if(h>1.7f&&j>0){
                            if(side>0&&(s==16.25f||s==31.25f)){
                                var toward=(path.Point(s)-path.Point(s,1)).normalized;
                                trees.ShelfLarch(Vector3.Lerp(lip,edge,.14f),toward,s<25?7.6f:4.1f,(int)(s*100));
                            }
                            // Small patches of bilberry and fern on broken ledges.
                            // Start slightly below a real face vertex, above the road.
                            if(h>5.6f&&wave>.42f&&j%3!=1){
                                int ledge=8+(j%3)/2;
                                var seam=face.Vertex(row+ledge);
                                float moss=Mathf.PerlinNoise(s*.14f+3.15f,26.34f);
                                if(moss>.36f){
                                    trees.Underbrush(seam-Vector3.up*.13f,.27f+1.37f*moss,s*.64f,2,.79f+.23f*wave);
                                    if(j%2==1)trees.Underbrush(seam-Vector3.up*.22f,.34f+.73f*moss,s*2.7f,1,.96f);
                                }
                            }
                            float tu=Mathf.PerlinNoise(.12f*s,38.3f);
                            float clump=Mathf.PerlinNoise(71.4f,.057f*s);
                            float ruffle=.5f+.5f*Mathf.Sin(s*36.27f);
                            if(clump>.34f){
                                trees.Underbrush(Vector3.Lerp(lip,edge,.09f)-Vector3.up*.14f,
                                    .69f+tu*1.86f,7.52f*ruffle,ruffle>.56f?1:2,.51f+.57f*clump);
                                trees.Underbrush(Vector3.Lerp(lip,edge,.47f)-Vector3.up*.19f,
                                    .74f+ruffle*1.35f,tu*4.1f,3,.67f+.24f*tu);
                            }
                            if(j%3==0&&R(0,1)<.21f+.83f*clump){
                                int species=R(0,1)<.41f?2:1;
                                var plant=Vector3.Lerp(lip,edge,R(.12f,.64f));
                                // Preserve all downstream samples when the opening is thinned.
                                float height=R(5.9f,13.2f),turn=R(0,3),tone=R(.35f,.94f);
                                if(side<0||s<7.5f||s>38.75f){
                                    if(s0>=25&&s>=50&&s<=1455&&h>2.8f&&j%6==0){
                                        var toward=(path.Point(s)-path.Point(s,side)).normalized;
                                        trees.CliffTree(Vector3.Lerp(lip,edge,.20f),toward,Mathf.Clamp(height*.82f,5.4f,10.2f),(int)(s*100)+side*17,species==2);
                                    }else{
                                        trees.Tree(plant,height,species,turn,tone,3,true);
                                    }
                                }
                            }
                        }
                        last=row;
                    }
                }
                if(s0==-75){
                    Pass.Stitch(transition,face,shoulder,-1,0);
                    Pass.Stitch(transition,face,shoulder,1,inside);
                    Flight?.River(transition,true);
                    transition.Spawn(studio.Root,"Windward road join",studio.Night?studio.cliff:land.Soil);
                    RiverProof.Transition(studio,transition);
                }
                RiverProof.Cut(studio,s0,face,shoulder);
                // A 1.5 m sample can land on the far side of a near-vertical
                // ledge. Use the same rock triangles as the rendered cutting.
                Flight?.River(face,true);Flight?.Include(shoulder);
                face.Spawn(studio.Root,"Cut stone "+s0,studio.cliff,true);
                shoulder.Spawn(studio.Root,"Roadbed "+s0,apron,false);
                trees.Flush("Maples "+s0);
            }
        }
    }
}
