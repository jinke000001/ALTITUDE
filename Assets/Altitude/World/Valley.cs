using UnityEngine;
using static Altitude.Geometry;
namespace Altitude
{
    public sealed class Valley
    {
        readonly MountainPath road;
        public readonly EastShelf East;
        public readonly HeadwaterPanels Northern=new HeadwaterPanels(N);
        readonly Studio studio;
        readonly Canopy trees;
        readonly GroveStream grove=new GroveStream();
        const int N=451, Step=5, X0=-1125, Z0=-900, Depth=569;
        readonly float[] heights=new float[N*Depth];
        readonly int[] nearest=new int[N*Depth];
        readonly bool[] ridebed=new bool[N*Depth];
        public readonly SnowBowl Snow=new SnowBowl();
        public readonly WestCut.Treeline Limits;
        public readonly WestSlope West=new WestSlope();
        float R(float min,float max)=>grove.Range(min,max);
        static float Noise(float x,float z)=>Mathf.PerlinNoise(x+216.7f,z+827.1f);
        static float Ridge(float x,float z)=>1-Mathf.Abs(Noise(x,z)*2-1);
        static float Smooth(float x,float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,x));
        public static float RiverX(float z)=>Mathf.Sin(z*.0104f)*27+Mathf.Sin(z*.026f)*5;
        public static float Shore(float z)=>45+57*Smooth(z,220,0)+245*Smooth(z,0,-363)+15*Mathf.Sin(z*.0086f)+11*Mathf.Sin(z*.021f)+5*Mathf.Sin(z*.041f);
        public static float Cascade(float z)=>14*Smooth(z,198,216)+21*Smooth(z,275,300)+30*Smooth(z,394,415)+Mathf.Max(0,z-415)*.128f;
        public static float Land(float x,float z)
        {
            float h=Noise(x*.0018f,z*.0022f)*.55f+Ridge(x*.0063f,z*.0041f)*.33f+Noise(x*.021f,z*.018f)*.12f;
            float r=Mathf.Abs(x-RiverX(z))-Shore(z);
            float side=Mathf.Abs(x);
            float baseY=Cascade(z)+Mathf.Min(r*.67f,52)+Mathf.Max(r-76,0)*.21f;
            baseY+=(h-.4f)*Mathf.Clamp(r*2,0,140);
            baseY+=Mathf.Max(0,side-452)*(.23f+h*.43f);
            float pass=Smooth(x,425,-280)*Smooth(z,-900,-220);
            baseY=Mathf.Lerp(baseY,baseY*.39f+11,pass*Smooth(baseY,90,470));
            baseY-=65*Smooth(z,100,386)*Smooth(x,420,140)*Smooth(baseY,144,340);
            if(x<-434)baseY=Mathf.Min(baseY,157+Smooth(-x,434,1160)*(50+85*(h-.49f)));
            // The west escarpment descends in long diagonal ribs. Avoid the
            // former 139 m blend across a height difference of over 400 m.
            float ridgeFoot=Smooth(z,334,1268);
            float talus=53*(Noise(.0061f*x,.003f*z)-.5f)*ridgeFoot;
            float upland=Smooth(x+talus,-112,-310-195*ridgeFoot)*Smooth(z,-5,214);
            float lateral=Mathf.Max(-x-220,0);
            float alt=65+.231f*z+.115f*lateral+Mathf.Max(z-569,0)*.115f+(.51f*h-.246f)*142;
            alt+=Mathf.Max(-x-568,0)*(.21f+h*.54f);
            alt+=Mathf.Max(0,Mathf.Abs(x+508)-172)*.17f*Smooth(z,595,1037);
            alt+=ridgeFoot*Smooth(x,-516,-195)*(58*(h-.59f)+26*(Ridge(x*.018f,z*.011f)-.6f));
            baseY=Mathf.Lerp(baseY,alt,upland);
            if(x< -610 && z<2125){
                // A lower, forested watershed between the station and the high
                // western snowfield. It must continue into the first horizon rings.
                float saddle=Smooth(-x,610,997)*Smooth(z,-198,137)*(1-Smooth(z,1472,2125));
                float line=Ridge(x*.0036f+z*.0021f,z*.0019f);
                float spur=164+.14f*Mathf.Max(z,0)+.049f*(-x-610)
                     +(.74f*h+.26f*line-.51f)*186
                     +Mathf.Max(0,z-987)*.073f;
                baseY=Mathf.Lerp(baseY,Mathf.Min(baseY,spur),saddle);
            }
            float village=Smooth(x,-145,-254)*Smooth(x,-520,-385)*Smooth(z,316,52)*Smooth(z,-220,-34);
            baseY=Mathf.Lerp(baseY,76+(.13f*(-x-265))+.042f*z+(h-.5f)*20,village);
            if(z<-540){
                // Peninsula at the far end of the lake; the southern shore is visible on the return.
                float delta=-z-791+32*Mathf.Sin(.013f*x)+58*Mathf.Sin(x*.021f+1.38f)+41*Noise(.009f*x,z*.008f);
                baseY=Mathf.Max(baseY,delta*(.44f+.67f*h));
            }
            if(z>90&&r<85){
                float flood=LakeShore.Surface(x,z)+Mathf.Clamp(r*.73f,-17,55);
                baseY=Mathf.Lerp(baseY,flood,1-Smooth(r,6,54));
            }
            if(x>250&&z>838){
                float u=-(x-542)*.816f+(z-1170)*.578f;
                float f=-(x-542)*.578f-(z-1170)*.816f;
                float ledge=Smooth(Mathf.Abs(u),247,93)*Smooth(f,-532,-187);
                float flank=Smooth(Mathf.Abs(u),0,128);
                float crest=689.02f-19*flank-.16f*Mathf.Min(0,f+32);
                crest+=flank*(Mathf.Clamp(h-.5f,-.4f,.4f)*156+42*Ridge(u*.02f,f*.017f));
                float lip=f+flank*(39*Mathf.Sin(u*.037f)+63*(h-.45f));
                float drop=Smooth(lip,-3,35+flank*63)*.66f+Smooth(lip,-1,171+flank*79)*.34f;
                baseY=Mathf.Lerp(baseY,Mathf.Max(baseY,crest),ledge*(1-drop));
            }
            baseY=StoneCreek.Elevate(x,z,baseY);
            if(z>805){
                // A rising glacial river cannot sit above its banks. Extend the
                // embankment into the foothills before the source basin.
                float bank=Mathf.Clamp(r,0,303);
                float spur=Smooth(z,805,1010)*Smooth(r,1,32);
                float bed=Cascade(z)+bank*(.41f+.28f*h)+Smooth(r,24,88)*(h-.5f)*32;
                baseY=Mathf.Lerp(baseY,Mathf.Max(baseY,bed),spur);
                float lip=Smooth(z,1734+23*Mathf.Sin(x*.033f),1940)*Smooth(Mathf.Abs(x),408,135);
                baseY=Mathf.Lerp(baseY,Mathf.Max(baseY,Cascade(z)-14+105*h+42*Ridge(x*.019f,z*.013f)),lip);
            }
            if(z< -66&&x< -168){
                float pad=StoneLine.Range(x,z);
                if(pad<97)baseY=Mathf.Lerp(StoneLine.Meadow.y,baseY,Smooth(pad,48,97));
            }
            return z<=1940?HeadwaterValley.Sculpt(x,z,baseY):baseY;
        }
        // An eroded shoulder joins the south-facing approach to the lake.
        // Keep a rock abutment beside the deck and ease onto the existing
        // terrace well before the road. All sports sample the same section.
        static float Inlet(float x,float z)
        {
            if(x<91||x>487||z> -9||z< -328)return 0;
            float crest=z+.533f*x-40+7.8f*Mathf.Sin(x*.055f);
            return Smooth(x,91,129)*Smooth(x,487,406)*Smooth(z,-9,-33)
                *Smooth(crest,79,22)*Smooth(crest,-103,-52);
        }
        static float Foreshore(float x,float z,float original,float clear)
        {
            float amount=Inlet(x,z)*Smooth(clear,11,36);
            if(amount<.001f)return original;
            float bank=Mathf.Max(0,Mathf.Abs(x-RiverX(z))-Shore(z));
            float worn=.187f*bank+Mathf.Max(0,x-318)*.125f;
            float folds=Ridge(x*.013f+z*.008f,z*.016f)*15+6*(Noise(x*.048f,z*.058f)-.5f);
            return Mathf.Lerp(original,Mathf.Min(original,worn+folds),amount);
        }
        public Valley(Studio s,MountainPath path,Canopy forest)
        {
            road=path;studio=s;trees=forest;
            East=new EastShelf(path);
            int[] best=new int[N*Depth];
            for(int t=-100;t<=1990;t+=2){
                if(t>1496&&t<1762)continue;
                var p=path.Point(t);
                int a=Mathf.RoundToInt((p.x-X0)/Step),b=Mathf.RoundToInt((p.z-Z0)/Step);
                for(int j=b-15;j<=b+15;j++)for(int k=a-15;k<=a+15;k++){
                    float u=X0+k*Step-p.x,v=Z0+j*Step-p.z;
                    int dd=(int)(u*u+v*v)+1,idx=j*N+k;
                    if(dd>=best[idx]&&best[idx]!=0) continue;
                    nearest[idx]=t+101;best[idx]=dd;
                }
            }
            for(int j=0;j<Depth;j++)for(int k=0;k<N;k++){
                int idx=j*N+k;
                float x=X0+Step*k,z=Z0+Step*j,y=Land(x,z);
                if(nearest[idx]!=0){
                    float t=nearest[idx]-101;
                    var p=path.Point(t);
                    float d=Mathf.Sqrt(best[idx]-1);
                    bool wall=(x-p.x)*Mathf.Cos(path.Bearing(t))-(z-p.z)*Mathf.Sin(path.Bearing(t))>0;
                    if(t>827)wall=!wall;
                    if(t>1250)wall=false;
                    float bank=wall?Mathf.Max(d-9,0)*1.13f:-Mathf.Max(d-7,0)*.94f;
                    float bench=p.y-1.55f+bank;
                    float blend=Smooth(d,11,65);
                    if(t>1460&&t<1790&&Mathf.Abs(x)<135)blend=Mathf.Max(blend,Smooth(Mathf.Abs(x),135,104));
                    // The road continues round the lake beyond the finish.
                    // Keep its cut outside the west landing field, including
                    // the outermost triangles beneath the painted ring.
                    if(z< -95&&x< -201){
                        float pad=StoneLine.Range(x,z);
                        if(pad<68)blend=Mathf.Max(blend,(1-Smooth(pad,49.5f,68))*Smooth(d,18,29));
                    }
                    y=Mathf.Lerp(bench,y,blend);
                }
                y=Foreshore(x,z,y,best[idx]==0?90:Mathf.Sqrt(best[idx]-1));
                heights[idx]=NorthPiste.Sculpt(x,z,Snow.Ground(x,z,East.Cut(x,z,y)));
            }
            RideBench();
            Limits=new WestCut.Treeline(heights,ridebed,N,X0,Z0,Step);
            RidgeLight.Bake(s,heights,N,Depth,Step,X0,Z0);
        }
        public void Survey(RunEvidence log)
        {
            if(!log.Auto||string.IsNullOrEmpty(log.Folder)||RunEvidence.Arg("-altGrid")!="1")return;
            string file=System.IO.Path.Combine(log.Folder,"surface.bin");
            if(System.IO.File.Exists(file))return;
            using var w=new System.IO.BinaryWriter(System.IO.File.Open(file,System.IO.FileMode.CreateNew));
            w.Write(X0);w.Write(Z0);w.Write(N);w.Write(Depth);w.Write(Step);
            foreach(float y in heights)w.Write(y);
            log.Event("heightfield",$"{N}x{Depth} pitch={Step} x={X0} z={Z0}");
        }
        void RideBench()
        {
            var line=West.Line;
            var distances=new float[heights.Length];
            var where=new float[heights.Length];
            for(int n=-18;n<line.Length+11;n++){
                var p=line.At(n);
                int a=Mathf.RoundToInt((p.x-X0)/Step),b=Mathf.RoundToInt((p.z-Z0)/Step);
                for(int j=b-9;j<=b+9;j++)for(int k=a-9;k<=a+9;k++){
                    float u=X0+k*Step-p.x,v=Z0+j*Step-p.z;
                    float dd=u*u+v*v+1;
                    int idx=j*N+k;
                    if(distances[idx]!=0&&distances[idx]<dd)continue;
                    distances[idx]=dd;where[idx]=n;
                }
            }
            for(int i=0;i<distances.Length;i++){
                if(distances[i]==0)continue;
                float d=Mathf.Sqrt(distances[i]-1);
                ridebed[i]=d<14.5f;
                if(d>43)continue;
                var p=line.At(where[i]);
                float y=p.y-1.17f-Mathf.Max(0,8-d)*.18f;
                float weight=1-Smooth(d,9.5f,43);
                float z=Z0+i/N*Step;
                if(z<24)weight*=Smooth(z,8,24);
                heights[i]=Mathf.Lerp(heights[i],y,weight);
            }
        }
        public bool OnBikePath(float x,float z)
        {
            int a=Mathf.RoundToInt((x-X0)/Step),b=Mathf.RoundToInt((z-Z0)/Step);
            return a>=0&&b>=0&&a<N&&b<Depth&&ridebed[a+b*N];
        }
        // Mesh Q uses the 00 to 11 diagonal. Lerp in the actual triangle
        // for a wing or ski approaching a steep crease between samples.
        public float Triangle(float x,float z)
        {
            float a=(x-X0)/Step,b=(z-Z0)/Step;
            if(a<0||b<0||a>=N-1||b>=Depth-1)return Land(x,z);
            int k=(int)a,j=(int)b,i=k+j*N;a-=k;b-=j;
            return (1-Mathf.Max(a,b))*heights[i]+Mathf.Min(a,b)*heights[i+N+1]+
                (a>=b?(a-b)*heights[i+1]:(b-a)*heights[i+N]);
        }
        public float Height(float x,float z)
        {
            float a=(x-X0)/Step,b=(z-Z0)/Step;
            if(a<0||b<0||a>=N-1||b>=Depth-1)return Land(x,z);
            int k=(int)a,j=(int)b,i=k+j*N;
            return Mathf.Lerp(Mathf.Lerp(heights[i],heights[i+1],a-k),Mathf.Lerp(heights[i+N],heights[i+N+1],a-k),b-j);
        }
        Material rock;
        public Material Soil=>rock;
        public void Build()
        {
            rock=studio.Material("Ridges","Scree • alpine snow");
            rock.SetTexture("_BaseMap",Resources.Load<Texture2D>("Surfaces/Granite"));
            rock.SetTexture("_Normal",Resources.Load<Texture2D>("Surfaces/GraniteN"));
            rock.SetTexture("_Ground",Resources.Load<Texture2D>("Surfaces/Fallen"));
            const int step=GroveStream.Size;
            for(int z=0;z<Depth-1;z+=step)for(int x=0;x<N-1;x+=step)Patch(x,z,Mathf.Min(N-1,x+step),Mathf.Min(Depth-1,z+step));
            Horizon();
        }
        void Patch(int x0,int z0,int x1,int z1)
        {
            var g=new Geometry();
            grove.Begin(x0,z0);
            int span=x1-x0+1;
            for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){
                int k=z*N+x;
                var p=new Vector3(X0+x*Step,heights[k],Z0+z*Step);
                int a=g.V(p,Color.white);
                if(x==x0||z==z0)continue;
                g.Q(a-span-1,a-1,a,a-span);
                if(p.x>530&&East.Distance(p.x,p.z)<17)continue;
                if(ridebed[k]||Snow.OnPiste(p.x,p.z)||p.y<5||p.y>553||(p.z>-657&&Mathf.Abs(p.x-RiverX(p.z))<Shore(p.z)+9)||p.y<LakeShore.Surface(p.x,p.z)+5)continue;
                if(p.x>432&&p.x<535&&p.z<-124&&p.z>-230)continue;
                if(nearest[k]!=0){
                    var roadPoint=road.Point(nearest[k]-101);
                    if((roadPoint-p).sqrMagnitude<16*16)continue;
                }
                float density=Noise(p.x*.016f,p.z*.013f);
                bool village=p.x<-137&&p.x>-368&&p.z>-164&&p.z<100;
                if(village || R(0,1)>density*.64f-.14f)continue;
                if(Mathf.Abs(p.y-heights[k-1])>6||Mathf.Abs(p.y-heights[k-N])>6)continue;
                // Reflect a last-row jitter inward. Crossing the survey boundary
                // here otherwise samples the uncut mountain above the new road.
                float jx=R(-2,2),jz=R(-2,2);
                p.x+=x==N-1?-.031f-Mathf.Abs(jx):jx;
                p.z+=z==Depth-1?-.031f-Mathf.Abs(jz):jz;
                p.y=Triangle(p.x,p.z)-1.23f;
                int species=Noise(p.x*.007f,p.z*.009f)+R(-.11f,.11f)>.592f?1:0;
                trees.Tree(p,R(9,26)*(1-.46f*Inlet(p.x,p.z)),species,R(.3f,2.66f),R(.35f,1),2);
            }
            if(X0+x1*Step>=460)East.Ground.Include(g);
            g.Spawn(studio.Root,$"Terrace {x0} {z0}",rock,false);
            trees.Flush("Glade "+x0+" "+z0);
        }
        // Shattered ridge-lines in world metres. Ridges use skewed facets,
        // so the saddle sits between real spurs rather than a row of cones.
        static float Summit(float x,float z,float cx,float cz,float h,float skew)
        {
            float a=x-cx,b=z-cz;
            float u=a+skew*b,v=b-skew*a;
            return h-Mathf.Max(Mathf.Abs(u)*.66f+Mathf.Abs(v)*.14f,
                Mathf.Abs(v)*.81f+Mathf.Abs(u)*.18f)-u*.084f+v*.053f;
        }
        // Preserve the actual edge vertices, including corners. Increase
        // spacing gradually toward the horizon, instead of stretching one
        // sample radially through the first eight hundred metres.
        static float Skyline(float x,float z)
        {
            float r=Mathf.Sqrt(x*x+z*z);
            float a=Noise(x*.00044f,z*.00064f),b=Ridge(x*.00119f+z*.00043f,z*.0015f);
            float c=Ridge(x*.0036f-z*.0009f,z*.0033f),folds=Ridge(x*.0093f,z*.0081f);
            float gap=Smooth(r,1880,3310);
            float h=59+116*a+93*b*b+43*c+22*folds;
            float fissure=Ridge(x*.00054f+42f,z*.00045f);
            float fold=Ridge(x*.00081f+z*.00046f,z*.00127f);
            float pack=91+a*156+fissure*127+b*b*86+fold*117;
            float tx=x+(a-.5f)*368+(c-.69f)*45;
            float tz=z+(b-.75f)*125+(folds-.62f)*37;
            float peaks=Summit(tx,tz,956,-5566,1618,.39f);
            peaks=Mathf.Max(peaks,Summit(tx,tz,2084,-6097,1167,-.28f));
            peaks=Mathf.Max(peaks,Summit(tx,tz,-1442,-4774,1021,.33f));
            peaks=Mathf.Max(peaks,Summit(tx,tz,-5089,4144,1783,-.52f));
            peaks=Mathf.Max(peaks,Summit(tx,tz,-6531,2576,1198,.36f));
            peaks=Mathf.Max(peaks,Summit(tx,tz,-2137,5260,1460,.38f));
            peaks=Mathf.Max(peaks,Summit(tx,tz,512,5813,1427,-.58f));
            peaks=Mathf.Max(peaks,Summit(tx,tz,4734,2715,1324,-.17f));
            peaks=Mathf.Max(peaks,Summit(tx,tz,4382,-1577,1210,-.49f));
            // The catchment climbs into a continuous divide beyond the
            // headwaters. Leave the surveyed east road and ski ridge alone.
            if(z>4260){
                float north=Smooth(z,4260,8260);
                float shelf=Smooth(z,4460,12100)*Smooth(x,-10200,-5620)*Smooth(x,5690,670);
                pack+=north*(119+a*180+fissure*163)+shelf*(614+166*fold+138*b*b);
                float u=tx+(fold-.67f)*108,v=tz+(c-.65f)*79;
                float divide=Summit(u,v,-2440,13740,3310,.43f);
                divide=Mathf.Max(divide,Summit(u,v,-4160,12440,2630,-.24f));
                divide=Mathf.Max(divide,Summit(u,v,-492,12630,2565,.35f));
                divide=Mathf.Max(divide,Summit(u,v,-3650,10045,2180,-.58f));
                divide=Mathf.Max(divide,Summit(u,v,320,9477,1890,.49f));
                divide=Mathf.Max(divide,Summit(u,v,-4320,8190,1605,.41f));
                divide=Mathf.Max(divide,Summit(u,v,-109,6832,1550,-.39f));
                divide=Mathf.Max(divide,Summit(u,v,-6982,7410,1450,-.2f));
                peaks=Mathf.Max(peaks,divide);
            }
            // The south-west watershed climbs behind the split spire. Keep
            // the foreland low enough to separate the two river valleys.
            if(z < -1970 && x < -1520){
                float u=tx+(fold-.62f)*142,v=tz+(c-.64f)*105;
                float flank=Summit(u,v,-2630,-5280,1170,-.45f);
                flank=Mathf.Max(flank,Summit(u,v,-3450,-4630,1040,.33f));
                flank=Mathf.Max(flank,Summit(u,v,-4390,-5420,1420,.56f));
                flank=Mathf.Max(flank,Summit(u,v,-5830,-4790,1015,-.34f));
                flank=Mathf.Max(flank,Summit(u,v,-6370,-3550,1170,.29f));
                flank=Mathf.Max(flank,Summit(u,v,-8720,-3790,1510,-.54f));
                flank=Mathf.Max(flank,Summit(u,v,-7580,-2710,835,.2f));
                // Low, staggered shoulders pull the knife edges down into the
                // lower relief. A second chain can be seen through the cols.
                flank=Mathf.Max(flank,Summit(u,v,-4935,-3700,919,.21f));
                flank=Mathf.Max(flank,Summit(u,v,-3080,-3640,797,-.42f));
                flank=Mathf.Max(flank,Summit(u,v,-5148,-8220,1528,.54f));
                flank=Mathf.Max(flank,Summit(u,v,-6624,-7755,1746,-.12f));
                flank=Mathf.Max(flank,Summit(u,v,-10309,-6340,1791,.35f));
                float west=Smooth(z,-1970,-3340)*Smooth(x,-1520,-2640);
                peaks=Mathf.Max(peaks,flank*west);
            }
            float weight=Smooth(peaks,443,1197);
            float skyline=Mathf.Max(pack,peaks)+(fissure-.55f)*185+weight*(fold-.64f)*302
                    +c*98+folds*38+(b*b-.4f)*weight*113;
            h=Mathf.Lerp(h,skyline,gap);
            return h;
        }
        public static float Backcountry(float x,float z)
        {
            float h=NorthPiste.OuterSlope(x,z,NaturalRidges(x,z));
            return WestCut.Sculpt(x,z,z>1940?HeadwaterValley.Sculpt(x,z,h):h);
        }
        static float NaturalRidges(float x,float z)
        {
            const int north=Z0+Step*(Depth-1);
            float d=Mathf.Max(Mathf.Abs(x)+X0,Mathf.Max(z-north,Z0-z));
            if(d<=15)return Land(x,z);
            if(d>=1025)return Skyline(x,z);
            float blend=Smooth(d,15,1025);
            float close=Land(x,z);
            float far=Skyline(x,z);
            return Mathf.Lerp(close,far,blend);
        }
        void Horizon()
        {
            const int north=Z0+Step*(Depth-1);
            const int sections=2*(N-1)+2*(Depth-1);
            const int count=sections+1;
            var mount=new Geometry();
            var panels=new EastPanels(mount,East);
            var outer=new System.Random(1028);
            float extent=0;
            // Keep all former interior rows. Fan the last few rings out
            // beyond the corners of the full-catchment map camera.
            for(int ring=0;ring<=124;ring++){
                if(ring>0)extent+=ring<=115?Mathf.Min(127,Step+.053f*ring*ring):154+(ring-116)*(ring-116)*34;
                for(int k=0;k<=sections;k++){
                    int u,v;
                    if(k<=Depth-1){u=0;v=k;}
                    else if(k<=Depth+N-2){u=k-Depth+1;v=Depth-1;}
                    else if(k<=2*Depth+N-3){u=N-1;v=2*Depth+N-3-k;}
                    else {u=sections-k;v=0;}
                    float x=X0+Step*u,z=Z0+Step*v;
                    x+=extent*(x/-X0);
                    z+=extent*(z/(z>0?north:-Z0));
                    float h=ring==0?heights[v*N+u]:East.Cut(x,z,Backcountry(x,z));
                    var point=new Vector3(x,h,z);
                    int id=mount.V(point,Color.white);
                    bool split=v==Depth-1&&Northern.Edge(u,id,point);
                    if(k==0||ring==0)continue;
                    if(!split)panels.Quad(id-count-1,id-1,id,id-count);
                    if(extent<440&&h>6&&h<543&&outer.NextDouble()<.38f&&East.Distance(x,z)>17
                       &&Noise(x*.013f,z*.022f)>.46f){
                        point.y-=2;
                        // Keep every other grove unchanged when pruning the river.
                        float size=(float)outer.NextDouble()*14+11,turn=(float)outer.NextDouble()*3;
                        float tint=(float)outer.NextDouble()*.65f+.3f;
                        if(!Timberline.Inside(x,z)&&HeadwaterValley.OnDryBank(x,z,point.y))
                            trees.Tree(point,size,Noise(x*.007f,z*.009f)>.6f?1:0,turn,tint);
                    }
                }
            }
            panels.Append();
            Northern.Append(p=>mount.V(p,Color.white),mount.T,Backcountry);
            RidgeLight.Outer(studio,mount,heights,N,Depth,Step,X0,Z0);
            RiverProof.Save(studio,mount,1);
            RiverProof.Shore(studio,mount,1);
            East.Ground.Include(mount);
            mount.Spawn(studio.Root,"Twin summits",rock,false);
            trees.Flush("Foothill groves");
            Timberline.Plant(studio,mount,trees,East);
        }
    }
}
