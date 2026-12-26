using UnityEngine;
using static Altitude.Geometry;

namespace Altitude
{
    public static class Redbow
    {
        public const float Y=MountainPath.Deck;
        public static float Soffit(float x)=>Y-8.2f-36*x*x/(119*119);
        public static void Build(Studio s,MountainPath road)
        {
            var root=Node(s.Root,"赤弓桥 · Redbow");
            var steel=new Geometry();var stone=new Geometry();var paint=new Geometry();var glow=new Geometry();
            var mist=new Geometry();
            var red=C(0xC73B19);var vermilion=C(0xFA5223);var cream=C(0xDCCDB6);
            var inner=C(0x722D21);
            stone.Box(new Vector3(0,Y-1.13f,0),new Vector3(303,2.21f,12.8f),C(0x888587));
            for(int side=-1;side<=1;side+=2){
                stone.Box(new Vector3(side*124,25,0),new Vector3(11,80,14.4f),C(0x9A9892));
                stone.Box(new Vector3(side*144,24,0),new Vector3(5,80,13.3f),C(0x828078));
                for(int k=0;k<=9;k++){
                    float y=Y-3.5f-k*4.7f;
                    stone.Box(new Vector3(side*124,y,0),new Vector3(11.27f,.18f,14.59f),C(0x625F5B));
                }
                stone.Box(new Vector3(side*124,22.2f,0),new Vector3(15,5,16.7f),C(0xB2AEA0));
                stone.Box(new Vector3(side*124,Y-3.23f,0),new Vector3(14,3.3f,16),cream);
            }
            for(int face=-1;face<=1;face+=2){
                float z=face*5.36f;
                steel.Box(new Vector3(0,Y-2.86f,z),new Vector3(242,1.5f,1.24f),red);
                paint.Box(new Vector3(0,Y-3.52f,z),new Vector3(242,.24f,1.49f),inner);
                paint.Box(new Vector3(0,Y-1.19f,face*6.42f),new Vector3(294,.51f,.13f),cream);
                for(int i=0;i<=28;i++){
                    float x=(i-14)*8.5f;
                    var a=new Vector3(x,Soffit(x),z);
                    var b=new Vector3(x,Y-3.1f,z);
                    steel.Beam(a,b,.87f,.84f,red);
                    steel.Box(a,new Vector3(1.85f,2.56f,1.3f),red);
                    if(i==28)break;
                    float x2=x+8.5f;
                    var c=new Vector3(x2,Soffit(x2),z);
                    var d=new Vector3(x2,Y-3.1f,z);
                    steel.Beam(a,c,1.24f,2.17f,red);
                    steel.Beam(a+Vector3.up*1.11f,c+Vector3.up*1.11f,1.51f,.24f,vermilion);
                    steel.Beam(a-Vector3.up*1.15f,c-Vector3.up*1.15f,1.56f,.35f,vermilion);
                    steel.Beam(a,d,.42f,.46f,vermilion);
                    if(Mathf.Abs(x)>47)steel.Beam(c,b,.48f,.38f,red);
                    if(face>0){
                        var other=a-Vector3.forward*z*2;
                        steel.Beam(a,other,.8f,1.35f,red);
                        steel.Beam(other,c,.55f,.44f,inner);
                        steel.Beam(b,b-Vector3.forward*z*2,1.11f,.8f,inner);
                    }
                    if(s.Night)glow.Beam(a+Vector3.forward*face*.75f,c+Vector3.forward*face*.75f,.19f,.22f,C(0xFF6523));
                }
                for(int i=-7;i<=7;i++){
                    float x=20*i;
                    var a=new Vector3(x,Y,face*5.55f);
                    var b=a+Vector3.up*5.6f;
                    var c=b+new Vector3(0,.29f,-1.42f*face);
                    paint.Tube(a,b,.1f,.054f,C(0x424955),6);
                    paint.Beam(b,c,.08f,.083f,C(0x45494C));
                    paint.Box(c,new Vector3(.30f,.14f,.87f),C(0x4B5058));
                    if(s.Night){
                        glow.Box(c-Vector3.up*.056f,new Vector3(.305f,.132f,.813f),C(0xFFD27B));
                        glow.Box(a+Vector3.up*1.32f,new Vector3(.31f,.37f,.318f),C(0xFF9B36));
                        var u=c-Vector3.up*.113f;
                        mist.Quad(u,u,u,u,new Color(1,.474f,.141f,1));
                        u=a+Vector3.up*1.32f;
                        mist.Quad(u,u,u,u,new Color(1,.235f,.04f,.68f));
                    }
                }
            }
            steel.Spawn(root,"Riveted arch",s.Finish("Vermilion iron",.12f,s.Night?.12f:.01f));
            stone.Spawn(root,"Piers",s.matte);
            paint.Spawn(root,"Trim",s.metal);
            glow.Spawn(root,"Contour",s.amber,false);
            if(s.Night)mist.Spawn(root,"Redbow • wet air",s.Material("Lamplight","Sodium scatter"),false);
        }
    }
}
