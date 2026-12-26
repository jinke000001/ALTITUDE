using UnityEngine;
using static Altitude.Geometry;

namespace Altitude
{
    // The time control is on the far abutment. The public road continues
    // into Baishi, where a stone terrace gives the shuttle space to turn.
    static class Belvedere
    {
        public const int Entrance=1984;
        public static void Build(Studio studio,MountainPath path,Transform root,FlightSurface flight)
        {
            var walls=new Geometry();var deck=new Geometry();var fittings=new Geometry();var glow=new Geometry();
            var granite=C(0xACA08D);var shade=C(0x786B65);var board=C(0x53362D);
            var timber=C(0x382727);var metal=C(0x35393A);var curb=C(0xC2B9A2);
            var ochre=C(0xAD4522);var shine=C(0xFFAC55);
            var up=Vector3.up;
            var q=path.Rotation(2000);
            var forward=q*Vector3.forward;var right=q*Vector3.right;
            Vector3 P(float x,float s,float y=0)=>path.Point(2000)+right*x+forward*s+up*y;
            void Box(float x,float s,float y,float w,float d,float h,Color c)=>
                fittings.Box(P(x,s,y),new Vector3(w,h,d),c,q);
            void Lantern(Vector3 foot,float height)
            {
                fittings.Tube(foot,foot+height*up,.072f,.058f,metal,7);
                fittings.Box(foot+.18f*up,new Vector3(.21f,.41f,.21f),timber,q);
                var pole=foot+(height+.2f)*up;
                glow.Box(pole,new Vector3(.259f,.42f,.259f),shine,q);
                fittings.Box(pole+.228f*up,new Vector3(.42f,.068f,.42f),metal,q);
                fittings.Box(pole-.228f*up,new Vector3(.31f,.071f,.31f),timber,q);
            }
            // Bond both sides to the valley. Use distance UVs along the wall
            // so masonry courses continue through the banked left bend.
            foreach(int side in new[]{-1,1}){
                for(int j=0;j<=205;j++){
                    float m=1779+j;
                    Vector3 a=path.Point(m,side*4.84f,-.031f),b=path.Point(m,side*5.34f,-.114f);
                    int i=walls.V(a,curb,0,m);
                    walls.V(b,granite,.5f,m);
                    walls.V(b,granite,m,0);
                    var toe=path.Point(m,side*6.37f,-7.7f);
                    walls.V(toe,shade,m,7.6f);
                    if(j==0)continue;
                    if(side>0){walls.Q(i-4,i,i+1,i-3);walls.Q(i-2,i+2,i+3,i-1);}
                    else{walls.Q(i-4,i-3,i+1,i);walls.Q(i-2,i-1,i+3,i+2);}
                }
            }
            // Clockwise from the entrance. Avoid the neighbouring cottage on
            // the right by pulling the parapet in at the last corner.
            Vector2[] rim={
                new(-5.34f,-16),new(-9.12f,-11),new(-9.12f,-2.5f),new(-6.2f,2.45f),
                new(4.88f,2.45f),new(7.22f,.15f),new(8.54f,-4.35f),
                new(8.54f,-11.5f),new(5.34f,-16)
            };
            Vector3 V(Vector2 p)=>P(p.x,p.y,.065f);
            int centre=deck.V(P(0,-7,.065f),C(0xACA59E),0,-2.8f);
            for(int i=0;i<rim.Length;i++){
                var a=rim[i];
                int v=deck.V(V(a),C(0x867D71),a.x*.4f,a.y*.4f);
                if(i>0)deck.T(centre,v-1,v);
            }
            deck.T(centre,rim.Length,1);
            for(int i=0;i<rim.Length-1;i++){
                Vector3 a=V(rim[i]),b=V(rim[i+1]);
                Vector3 n=Vector3.Cross(up,b-a).normalized;
                var bottom=Vector3.down*14-n*.35f;
                float length=Vector3.Distance(a,b);
                walls.Quad(a,a+bottom,b+bottom,b,granite,length,14);
                fittings.Beam(a,b,.43f,.23f,curb);
                fittings.Beam(a+up*.81f,b+up*.81f,.148f,.147f,board);
                fittings.Beam(a+up*.43f,b+up*.43f,.085f,.088f,timber);
                int sections=Mathf.CeilToInt(length/2.1f);
                for(int k=0;k<sections;k++){
                    Vector3 foot=Vector3.Lerp(a,b,(float)k/sections);
                    fittings.Box(foot+.46f*up,new Vector3(.18f,.97f,.19f),board,q);
                    fittings.Box(foot+.985f*up,new Vector3(.21f,.081f,.22f),metal,q);
                    if(k==0){
                        fittings.Beam(foot-up*12,foot+up*.19f,.72f,.73f,shade);
                        fittings.Box(foot+.24f*up,new Vector3(.85f,.19f,.86f),curb,q);
                        if(i==1||i==3||i==5||i==7)Lantern(foot,2.81f);
                    }
                }
            }
            // A tiled waiting shelter at the end of the road, visible from
            // the meadow and the last wing gate. No gameplay marker here.
            Box(-1,.81f,.18f,6.54f,2.4f,.34f,curb);
            for(int i=-1;i<=1;i++){
                Box(-1+i*2.83f,1.63f,1.71f,.21f,.27f,3.21f,timber);
                if(i!=0)Box(-1+i*2.83f,-.08f,1.71f,.21f,.27f,3.21f,timber);
            }
            for(int i=0;i<10;i++)
                Box(-1,1.73f,.54f+i*.24f,5.63f,.12f,.228f,i%2==0?board:timber);
            Box(-1,.96f,.79f,5.33f,.59f,.143f,ochre);
            for(int i=-1;i<=1;i++)Box(-1+i*2.35f,.96f,.54f,.26f,.53f,.56f,board);
            Box(-1,.78f,3.14f,6.89f,2.4f,.211f,timber);
            for(int side=-1;side<=1;side+=2){
                fittings.Box(P(-1,.78f+.814f*side,3.55f),new Vector3(7.24f,.241f,1.89f),metal,
                    q*Quaternion.Euler(26*side,0,0));
                Box(-1,.78f+1.61f*side,3.07f,7.31f,.154f,.218f,ochre);
            }
            Box(-1,.78f,3.98f,7.4f,.33f,.28f,metal);
            for(int j=0;j<2;j++){
                float x=-3.19f+4.38f*j;
                glow.Box(P(x,.01f,2.79f),new Vector3(.285f,.59f,.285f),C(0xFF7824),q);
                Box(x,.01f,2.48f,.35f,.35f,.088f,timber);
            }
            // The two inset bays are open to the turning circle.
            for(int i=0;i<3;i++){
                Vector3 a=P(-8.42f,-11.26f+2.94f*i,.092f);
                fittings.Beam(a,a+right*4.62f+forward*.87f,.103f,.033f,curb);
                if(i<2)Box(-7.72f,-9.89f+2.94f*i,.18f,.21f,1.69f,.19f,granite);
            }
            flight?.Include(deck);flight?.Include(fittings);flight?.Include(walls);
            var stone=studio.Finish("Road masonry",.065f,0,11,"Granite",0);
            walls.Spawn(root,"Village embankment",stone,false);
            deck.Spawn(root,"Shuttle plaza",studio.Finish("Granite gravel",.034f,0,0,"Granite",.48f),false);
            fittings.Spawn(root,"Shuttle stop",studio.matte);
            glow.Spawn(root,"Shelter lights",studio.Night?studio.Finish("Shelter lamps",0,4.83f):studio.matte,false);
        }
    }
}
