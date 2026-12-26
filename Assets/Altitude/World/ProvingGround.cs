using UnityEngine;
using static Altitude.Geometry;

namespace Altitude
{
    public static class ProvingGround
    {
        public static void Build(Studio studio, MountainPath path, Transform marker)
        {
            Transform ground=Node(studio.Root,"01 • Echo / Handling course");
            var slab=new Geometry();var paint=new Geometry();var cones=new Geometry();
            var boards=new Geometry();
            slab.Ribbon(path,-50,760,-4.88f,4.88f,0,0,C(0x394248));
            for(int side=-1;side<=1;side+=2){
                float edge=4.45f*side;
                paint.Ribbon(path,-50,760,edge-.07f,edge+.07f,.014f,.014f,C(0xF6E2B6));
                slab.Ribbon(path,-50,760,side<0?-21:4.88f,side<0?-4.88f:21,-.05f,-.05f,C(0x849383));
                for(float s=-18;s<=720;s+=8){
                    var foot=path.Point(s,4.81f*side);
                    slab.Beam(foot,foot+Vector3.up*.74f,.09f,.12f,C(0x566570));
                    var next=path.Point(s+8,4.81f*side);
                    paint.Beam(foot+Vector3.up*.63f,next+Vector3.up*.63f,.12f,.24f,C(0xB3C3CA));
                    if(s<0)continue;
                    var a=path.Point(s,side*3.92f);
                    cones.Box(a+Vector3.up*.05f,new Vector3(.51f,.09f,.51f),C(0x262B34),path.Rotation(s));
                    cones.Tube(a,a+Vector3.up*.39f,.219f,.119f,C(0xFF5215));
                    cones.Tube(a+Vector3.up*.39f,a+Vector3.up*.56f,.12f,.077f,Color.white);
                    cones.Tube(a+Vector3.up*.56f,a+Vector3.up*.78f,.077f,.021f,C(0xFF5215));
                }
            }
            for(int s=-15;s<730;s+=10)paint.Ribbon(path,s,s+3,-.045f,.045f,.012f,.012f,C(0xB8C4C9));
            for(int s=120;s<720;s+=11){
                if(Mathf.Abs(path.Curvature(s))>.006f)Arrow(boards,path,s,1.24f);
            }
            for(int i=-25;i<32;i++){
                var d=new Vector3(Mathf.Sin(i*.11f),0,Mathf.Cos(i*.11f));
                var p=d*(500+190*Mathf.Sin(7.2f*i))+new Vector3(0,-150,118);
                var c=Color.Lerp(C(0x486574),C(0x6F929B),.5f+.42f*Mathf.Cos(i*2.75f));
                slab.Tube(p,p+Vector3.up*(256+48*Mathf.Sin(i*2.6f)),120,4,c,7);
            }
            slab.Spawn(ground,"Tarmac",studio.matte,false);
            paint.Spawn(ground,"Edge",studio.metal,false);
            cones.Spawn(ground,"Cones",studio.matte);
            boards.Spawn(ground,"Turn boards",studio.sign);
            var mark=new Geometry();
            mark.Box(new Vector3(0,.73f,0),new Vector3(.10f,1.5f,.10f),C(0x29323B));
            mark.Box(new Vector3(0,1.75f,0),new Vector3(1.7f,1.17f,.10f),C(0xFF5514));
            for(int j=-1;j<=1;j+=2)
                mark.Beam(new Vector3(-.42f,1.75f+.36f*j,-.062f),new Vector3(.36f,1.75f,-.062f),.044f,.19f,Color.white);
            var sign=mark.Spawn(ground,"Persistent test marker",studio.sign);
            sign.transform.SetPositionAndRotation(marker.position,marker.rotation);
        }
        public static void Arrow(Geometry g,IRoadLine path,float s,float height)
        {
            float dir=Mathf.Sign(path.Curvature(s));
            var q=path.Rotation(s)*Quaternion.Euler(0,-dir*12,0);
            var p=path.Point(s,-dir*5.17f,height);
            g.Box(p+q*new Vector3(0,-height*.54f,.046f),new Vector3(.076f,height*1.16f,.073f),C(0x576069),q);
            g.Box(p,new Vector3(1.516f,.988f,.065f),C(0x535A59),q);
            g.Box(p+q*new Vector3(0,0,-.035f),new Vector3(1.474f,.947f,.026f),C(0x13151A),q);
            for(int k=-1;k<=1;k+=2){
                var rivet=p+q*new Vector3(.69f*k,.388f,-.051f);
                g.Box(rivet,new Vector3(.02f,.02f,.009f),C(0x919190),q);
            }
            for(int a=-1;a<2;a+=2)for(int i=-1;i<=1;i+=2){
                var signal=C(!path.Lab&&s-path.EchoStart>=1430&&s-path.EchoStart<1479?0x4DFFDE:0xFF9811);
                float mid=.288f*a;
                var v1=p+q*new Vector3(mid-.23f*dir,i*.35f,-.057f);
                var v2=p+q*new Vector3(mid+.12f*dir,0,-.057f);
                var w=q*Vector3.right*.13f;
                g.Quad(v1-w,v2-w,v2+w,v1+w,signal);
                g.Quad(v1+w,v2+w,v2-w,v1-w,signal);
            }
        }
        public static void Proxy(Studio studio, Transform root)
        {
            var car=new Geometry();var trim=new Geometry();var tail=new Geometry();
            car.Box(new Vector3(0,.65f,0),new Vector3(1.82f,.65f,3.99f),C(0xEEE3D0));
            car.Box(new Vector3(0,1.11f,-.27f),new Vector3(1.59f,.51f,2.38f),C(0x24303E));
            car.Box(new Vector3(0,1.41f,-.27f),new Vector3(1.62f,.10f,2.42f),C(0xFFF4DF));
            car.Box(new Vector3(-.42f,1.47f,-.27f),new Vector3(.35f,.025f,2.39f),C(0xE65117));
            car.Box(new Vector3(-.42f,.67f,-2),new Vector3(.35f,.61f,.021f),C(0xE65117));
            trim.Box(new Vector3(0,.29f,-1.95f),new Vector3(1.84f,.23f,.2f),C(0x131920));
            trim.Box(new Vector3(0,1.48f,-1.59f),new Vector3(1.92f,.07f,.30f),C(0x19202A));
            for(int k=-1;k<=1;k+=2){
                for(int j=-1;j<=1;j+=2)
                    trim.Tube(new Vector3(.68f*k,.34f,j*1.31f),new Vector3(.96f*k,.34f,j*1.31f),.34f,.34f,C(0x181A1B),20);
                tail.Box(new Vector3(.651f*k,.789f,-2.023f),new Vector3(.42f,.123f,.04f),C(0xFF2109));
            }
            car.Spawn(root,"Test body",studio.paint); trim.Spawn(root,"Sills",studio.matte);tail.Spawn(root,"Lights",studio.tail);
        }
    }
}
