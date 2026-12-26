using UnityEngine;
using static Altitude.Geometry;
namespace Altitude
{
    // Plane of the transponders and the painted chequered line coincide with the timing plane.
    public static class TimingGate
    {
        public static void Rally(Studio s,MountainPath path,Transform parent)
        {
            var frame=new Geometry();var retro=new Geometry();var lamps=new Geometry();
            const float line=EchoRoute.Length;
            var post=C(0x152433);var red=C(0xFA4614);var ivory=C(0xFFF1D9);
            var flags=new SummitBanner(s);
            var pt=path.Point(line);var q=path.Rotation(line);
            Vector3 P(float x,float y,float z)=>pt+q*new Vector3(x,y,z);
            for(int side=-1;side<=1;side+=2){
                var mid=side*5.72f;
                for(int face=-1;face<=1;face+=2)frame.Box(P(mid,3.44f,.42f*face),new Vector3(.46f,6.99f,.2f),post,q);
                frame.Box(P(mid,3.42f,0),new Vector3(.356f,5.19f,1f),red,q);
                for(int i=0;i<4;i++){
                    retro.Box(P(mid,1.14f+i*1.36f,-.549f),new Vector3(.45f,.31f,.12f),ivory,q);
                }
                lamps.Box(P(mid,6.93f,0),new Vector3(.58f,.17f,1.4f),C(0xFFD297),q);
                for(int i=0;i<6;i++){
                    float mark=line-7-i*8;
                    var p=path.Point(mark,side*5.25f);
                    flags.Place(p,path.Rotation(mark)*Vector3.forward,side,i%2==0?red:C(0xDDD2BE));
                }
            }
            frame.Box(P(0,6.3f,0),new Vector3(11.8f,1.35f,1.14f),post,q);
            lamps.Box(P(0,5.61f,-.48f),new Vector3(11.84f,.069f,.2f),C(0xFF9746),q);
            for(int i=0;i<32;i++){
                for(int j=0;j<3;j++){
                    float x=(i-15.5f)*.36f;
                    var c=(i+j)%2==0?post:ivory;
                    retro.Box(P(x,5.93f+.36f*j,-.58f),new Vector3(.36f,.36f,.06f),c,q);
                    if(i>2&&i<29)frame.Box(P(x,.009f,(j-1)*.36f),new Vector3(.36f,.012f,.36f),c,q);
                }
            }
            for(int side=-1;side<=1;side+=2){
                for(int j=0;j<6;j++){
                    float y=.32f+j*.88f;
                    frame.Beam(P(side*5.72f,y,-.45f),P(side*5.72f,y+.88f,.45f),.095f,.093f,post);
                }
                frame.Box(P(side*5.73f,.16f,0),new Vector3(.91f,.35f,1.64f),C(0x535768),q);
                frame.Box(P(side*5.73f,4.95f,-.65f),new Vector3(.31f,.52f,.28f),post,q);
                lamps.Box(P(side*5.73f,5.03f,-.805f),new Vector3(.17f,.27f,.061f),C(0xB9FBDC),q);
            }
            flags.Raise(parent);
            frame.Spawn(parent,"Finish",s.matte);
            retro.Spawn(parent,"Flags",s.sign,false);
            lamps.Spawn(parent,"Timing lights",s.amber,false);
        }
    }
}
