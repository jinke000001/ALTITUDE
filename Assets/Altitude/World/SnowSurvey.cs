using UnityEngine;
using static Altitude.Geometry;

namespace Altitude
{
    // A small weather station marks the high entrance. Dark avalanche fences
    // face the prevailing drift and peter out before the tree line.
    public sealed class SnowSurvey
    {
        readonly Geometry trim=new Geometry(),metal=new Geometry(),beacons=new Geometry(),windows=new Geometry();
        readonly Color iron=C(0x36414D),paint=C(0xE34221),cream=C(0xEEE8D8);
        readonly EastShelf hill;
        readonly EastPath route;
        public SnowSurvey(Studio studio,EastShelf east,Transform root)
        {
            hill=east;route=east.Path;
            WeatherStation(62,-1);
            Hurdles(418,647,1);
            Hurdles(916,1060,-1);
            Hurdles(2498,2709,-1);
            Hurdles(3358,3572,-1);
            for(int s=12;s<4360;s+=32){
                int side=(s/32)%2==0?1:-1;
                if(Mathf.Abs(route.Curvature(s))>.004f)continue;
                Staff(s,side);
                if(s%128==12)Staff(s,-side);
            }
            trim.Spawn(root,"Summit red",studio.matte);
            metal.Spawn(root,"Snow sheds",studio.metal);
            beacons.Spawn(root,"Snow markers",studio.amber,false);
            windows.Spawn(root,"Observatory glass",studio.Finish("Low sodium windows",.18f,2.15f),false);
        }
        Vector3 Anchor(float s,float offset)
        {
            var p=route.Point(s,offset);
            p.y=hill.Ground.Height(p.x,p.z);
            return p;
        }
        void Staff(int s,int side)
        {
            var q=route.Rotation(s);
            var p=route.Point(s,side*5.10f);
            var u=Vector3.up;
            metal.Tube(p+u*.16f,p+u*2.36f,.033f,.027f,iron,6,false);
            for(int n=0;n<4;n++){
                float h=1.21f+n*.265f;
                trim.Tube(p+u*h,p+u*(h+.268f),.039f,.039f,n%2==1?paint:cream,6,false);
            }
            beacons.Box(p+u*2.34f,new Vector3(.094f,.126f,.08f),C(0xFF5428),q);
        }
        void Hurdles(int start,int stop,int side)
        {
            const int step=5;
            var post=C(0x473B38);
            for(int i=0;i<2;i++){
                for(int s=start+i*17;s<stop;s+=step){
                    float a=24+i*13+5.1f*Mathf.Sin(s*.017f);
                    float b=24+i*13+5.1f*Mathf.Sin((s+step)*.017f);
                    var p=Anchor(s,a*side);var q=Anchor(s+step,b*side);
                    if(float.IsInfinity(p.y)||float.IsInfinity(q.y)||hill.Facing(s,side)<.47f
                        ||Mathf.Abs(p.y-q.y)>4||p.y<route.Point(s).y+3||s%75<11)continue;
                    Vector3 tip=route.Rotation(s)*Vector3.right*(side*.86f)+Vector3.up*3.21f;
                    for(int j=0;j<2;j++){
                        var f=j==0?p:q;
                        metal.Beam(f-Vector3.up*1.68f,f+tip,.166f,.17f,iron);
                        metal.Beam(f+tip*.77f,f+route.Rotation(s)*Vector3.right*(side*2.15f)-Vector3.up,.11f,.12f,iron);
                    }
                    for(int n=0;n<6;n++){
                        Vector3 lift=tip*(.18f+n*.16f);
                        trim.Beam(p+lift,q+lift,.117f,.32f,n==5?cream:post);
                    }
                }
            }
        }
        void WeatherStation(float s,int side)
        {
            var centre=Anchor(s,18.5f*side);
            var q=Quaternion.Euler(0,route.Bearing(s)*Mathf.Rad2Deg,0);
            var red=C(0xA3331F);
            var rim=C(0x1F2839);
            var up=Vector3.up;
            Vector3 P(float x,float y,float z)=>centre+q*new Vector3(x,y,z);
            float high=centre.y;
            for(int x=-4;x<6;x+=8)for(int z=-4;z<5;z+=8){
                var p=P(x,0,z);
                high=Mathf.Max(high,hill.Ground.Height(p.x,p.z));
            }
            if(float.IsInfinity(high))return;
            centre.y=high-.55f;
            void Box(float x,float y,float z,float w,float h,float d,Color color)
                =>trim.Box(P(x,y,z),new Vector3(w,h,d),color,q);
            Box(0,-8.87f,0,8.44f,18,8.31f,C(0x4B4D53));
            Box(0,1.92f,0,7.87f,4.03f,7.64f,red);
            Box(0,4,0,8.78f,.26f,8.65f,rim);
            Box(0,4.23f,0,8.85f,.22f,8.77f,cream);
            Box(0,3.2f,0,7.98f,.17f,7.77f,cream);
            Box(0,.36f,0,8.15f,.23f,8.05f,rim);
            for(int f=0;f<4;f++){
                var tilt=q*Quaternion.Euler(0,90*f,0);
                var front=centre+tilt*Vector3.forward*(f%2==0?3.88f:4.017f);
                for(int k=0;k<4;k++){
                    var w=front+up*2.15f+tilt*Vector3.right*((k-1.5f)*1.57f);
                    trim.Box(w,new Vector3(1.52f,1.19f,.11f),rim,tilt);
                    windows.Box(w+tilt*Vector3.forward*.064f,new Vector3(1.24f,.9f,.038f),C(0xFFAF60),tilt);
                    trim.Box(w+tilt*Vector3.forward*.104f,new Vector3(.072f,.94f,.034f),iron,tilt);
                }
            }
            for(int j=0;j<7;j++){
                var post=j%2==0?cream:paint;
                float y=4.27f+2.4f*j,lo=1.09f-j*.104f,hi=lo-.104f;
                for(int n=0;n<4;n++){
                    int x=n==0||n==3?-1:1,z=n<2?-1:1;
                    int xx=n<2?1:-1;
                    int zz=n==0||n==3?-1:1;
                    var a=P(x*lo,y,z*lo);
                    var b=P(x*hi,y+2.4f,z*hi);
                    var c=P(xx*hi,y+2.4f,zz*hi);
                    metal.Beam(a,b,.126f,.126f,post);
                    metal.Beam(b,c,.103f,.13f,post);
                    metal.Beam(a,c,.078f,.078f,post);
                }
            }
            var pole=P(0,21,0);
            metal.Tube(pole-up*.15f,pole+up*3.4f,.118f,.064f,rim,8);
            beacons.Box(pole+up*3.52f,new Vector3(.27f,.37f,.24f),C(0xFF2E15),q);
            metal.Box(P(1,16.6f,0),new Vector3(1.55f,.13f,.19f),rim,q);
            var dish=P(1.77f,16.6f,0);
            metal.Tube(dish,dish+q*new Vector3(.42f,.24f,0),.46f,1.21f,cream,18);
            metal.Tube(dish,dish+q*new Vector3(1.35f,.73f,0),.043f,.053f,rim,6);
        }
    }
}
