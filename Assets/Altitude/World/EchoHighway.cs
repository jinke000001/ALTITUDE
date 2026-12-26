using UnityEngine;
using static Altitude.Geometry;
namespace Altitude
{
    public sealed class EchoHighway
    {
        public readonly EastHighway Pass;
        public EchoHighway(Studio studio,MountainPath path,EastShelf east,Canopy forest,Material soil,FlightSurface flight)
        {
            var root=Node(studio.Root,"回声公路 · 1.79 km");
            var pavement=studio.Material("Pavement","Rain on tarmac");
            pavement.SetTexture("_BaseMap",Resources.Load<Texture2D>("Surfaces/Road"));
            pavement.SetTexture("_Normal",Resources.Load<Texture2D>("Surfaces/RoadN"));
            pavement.SetTexture("_Bumps",Resources.Load<Texture2D>("Surfaces/GraniteN"));
            pavement.SetTexture("_Rough",Resources.Load<Texture2D>("Surfaces/RoadR"));
            pavement.SetTexture("_Leaf",Resources.Load<Texture2D>("Surfaces/Fallen"));
            var rng=new System.Random(7411);
            for(int n=-80;n<1950;n+=160){
                var slab=new Geometry();var rail=new Geometry();var light=new Geometry();
                var posts=new Geometry();var signs=new Geometry();var scatter=new Geometry();
                slab.Ribbon(path,n,n+160,-4.98f,4.98f,0,0,Color.white,.8f);
                for(int side=-1;side<=1;side+=2){
                    bool wall=side>0?n<720:n>=880&&n<1200;
                    if(wall)continue;
                    Barrier(path,n,Mathf.Min(n+160,Belvedere.Entrance),side,rail,posts,light);
                    for(int m=n;m<n+160;m+=4){
                        var rot=path.Rotation(m);
                        if(m<1468||m>1786){
                            for(int k=0;k<13;k++){
                                float u=(float)rng.NextDouble();
                                var p=path.Point(m+4*(float)rng.NextDouble(),side*(3.58f+1.27f*Mathf.Sqrt(u)),.018f);
                                var q=rot*Quaternion.Euler(0,(float)rng.NextDouble()*360,0);
                                float r=.022f+(float)rng.NextDouble()*.066f;
                                var a=q*Vector3.forward*r;var b=q*Vector3.right*(r*.46f);
                                scatter.Quad(p-a,p-b,p+a,p+b,Color.Lerp(C(0xB44113),C(0xFFB632),u));
                            }
                        }
                    }
                }
                CornerBoard.Echo(signs,path,n,n+160);
                foreach(var turn in EchoRoute.Corners){
                    if(Mathf.Abs(turn.Degrees)<53||turn.Start>EchoRoute.Length)continue;
                    for(float s=turn.Start+13;s<turn.End-5;s+=14){
                        if(s>=n&&s<n+160)ProvingGround.Arrow(signs,path,s,1.74f);
                    }
                }
                flight?.IncludeHighway(slab,n,n+160);
                RiverProof.Approach(studio,n,slab);
                slab.Spawn(root,"Asphalt "+n,pavement,false,true);
                rail.Spawn(root,"Armco "+n,studio.armco,false);
                posts.Spawn(root,"Posts "+n,studio.matte);
                signs.Spawn(root,"Exit markers "+n,studio.sign);
                scatter.Spawn(root,"Fallen gold "+n,studio.matte,false);
                light.Spawn(root,"Reflectors "+n,studio.amber,false);
            }
            Pass=new EastHighway(studio,east,pavement,forest,soil);
            Redbow.Build(studio,path);
            Belvedere.Build(studio,path,root,flight);
            TimingGate.Rally(studio,path,root);
        }
        internal static void Barrier(IRoadLine path,int start,int end,int side,Geometry rail,Geometry posts,Geometry light)
        {
            float x=side*4.93f;
            var tint=C(0x8B8584);
            rail.Ribbon(path,start,end,x+side*.078f,x+side*.081f,.43f,.68f,tint);
            for(int i=0;i<4;i++){
                float f=(i%2==0?0:.055f)*side;
                float g=(i%2==0?.055f:0)*side;
                float h=.435f+.079f*i;
                if(side>0)rail.Ribbon(path,start,end,x-f,x-g,h,h+.079f,tint,.8f);
                else rail.Ribbon(path,start,end,x-g,x-f,h+.079f,h,tint,.8f);
            }
            rail.Ribbon(path,start,end,x-.067f,x+.067f,.753f,.753f,C(0xDDD3C2),.8f);
            var curb=C(0x7C7874);
            posts.Ribbon(path,start,end,x-.13f,x+.13f,.065f,.065f,curb);
            posts.Ribbon(path,start,end,x-.13f*side,x-.13f*side,side>0?-.07f:.066f,side>0?.066f:-.07f,curb);
            int shift=(int)path.EchoStart;
            int first=start+(shift-start+65536)%4;
            for(int m=first;m<end;m+=4){
                var rot=path.Rotation(m);
                posts.Box(path.Point(m,x+side*.084f,.34f),new Vector3(.126f,.85f,.145f),C(0x626A74),rot);
                posts.Box(path.Point(m,x+side*.067f,.111f),new Vector3(.205f,.10f,.233f),C(0x43444A),rot);
                if((m-shift)%8==0){
                    posts.Box(path.Point(m,x-side*.105f,.605f),new Vector3(.117f,.185f,.308f),C(0x282E38),rot);
                    light.Box(path.Point(m,x-side*.165f,.614f),new Vector3(.066f,.103f,.189f),C(0xFF3607),rot);
                }
            }
        }
    }
}
