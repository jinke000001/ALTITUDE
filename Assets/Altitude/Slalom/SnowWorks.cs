using UnityEngine;
using static Altitude.Geometry;

namespace Altitude
{
    public sealed partial class SnowBowl
    {
        // Subdivide around the groomed tracks, not across the whole mountain.
        // The blue-grey furrows and their bright lips are part of the snow mesh.
        static readonly float[] groom={
            -61,-56,-51,-46,-41,-37,-34,-31,-29,-27,-25,-23,-20,-17,-14,-11,-8,-6,-4.5f,-3.5f,
            -2.3f,-1.5f,-.84f,-.52f,-.38f,-.33f,-.22f,-.17f,-.12f,-.07f,0,
            .07f,.12f,.17f,.22f,.33f,.38f,.52f,.84f,1.5f,2.3f,3.5f,4.5f,6,8,11,14,
            17,20,23,25,27,29,31,34,37,41,46,51,56,61};
        static readonly float[] far={
            -61,-53,-46,-39,-33,-29,-24,-19,-13,-8,-4,-2,0,2,4,8,13,19,24,29,33,39,46,53,61};
        const int Towers=10;
        readonly Vector3[] posts=new Vector3[Towers];
        Transform[] cabins;
        float travel;

        public void Build(Studio studio,Highlands world,bool close)
        {
            var root=Node(studio.Root,"北坡雪碗");
            var rock=new Talus(58315);
            bool pressed=Resources.Load<Texture2D>("Surfaces/SkiSnow")!=null&&Resources.Load<Texture2D>("Surfaces/SkiSnowN")!=null;
            var snow=studio.Finish("Wind-combed snow",.07f,0,10,pressed?"SkiSnow":"Snow",pressed?.39f:.16f);
            if(!pressed)snow.SetTexture("_BaseMap",Texture2D.whiteTexture);
            for(int i=0;i<12;i++){
                float start=-36+100*i;
                SnowPatch(snow,world.land,root,start,i==11?End+37:start+100,close,pressed);
                var blocks=new Geometry();
                int clusters=close?6:3;
                for(int j=0;j<clusters;j++){
                    float s=start+rock.Next(4,96);
                    float dir=(j+i)%2==0?1:-1;
                    if(dir<0&&(s>1095||s<12))continue;
                    float x=dir*rock.Next(32,40);
                    float r=rock.Next(1.9f,5.7f);
                    int count=close?5:3;
                    for(int k=0;k<count;k++){
                        float d=rock.Next(-6,6),b=rock.Next(0,3);
                        var pos=At(s+d,x+b*dir);
                        pos.y=Mathf.Max(pos.y,world.land.Height(pos.x,pos.z))-.63f;
                        float scale=r*rock.Next(.52f,1);
                        if(Mathf.Abs(Vector3.Dot(pos-origin,lateral)+CableOffset)<7)continue;
                        rock.Block(blocks,pos,new Vector3(scale*.64f,scale*.75f,scale),
                            C(k%3==0?0x9D9996:0xB7B5AE),rock.Next(0,22),rock.Next(-18,12),close?7:5);
                    }
                }
                blocks.Spawn(root,"Windward ledges "+i,studio.granite,close);
            }
            Markers(studio,root,close);
            Arrest(studio,root,close);
            Chairlift(studio,world.land,root,close);
        }
        void SnowPatch(Material snow,Valley land,Transform root,float a,float b,bool close,bool pressed)
        {
            var mesh=new Geometry();
            int n=b>End?(close?122:49):(close?80:32);
            var strip=close?groom:far;
            for(int j=0;j<=n;j++){
                float s=Mathf.Lerp(a,b,j/(float)n),tr=Track(s);
                float y=Elevation(s),seam=Blend(s,-36,-29);
                float guide=1-Blend(s,End+.4f,End+10.2f);
                Frame(s,out var centre,out var r);
                for(int k=0;k<strip.Length;k++){
                    float u=strip[k],d=Mathf.Abs(u);
                    float x=u+tr*(1-Blend(d,6,26));
                    var p=centre+r*x;
                    float soft=Blend(d,14,24);
                    float detail=Mathf.Sin(x*.57f+s*.063f)+.55f*Mathf.Cos(s*.173f-x*.83f);
                    float shade=.983f+.018f*detail+.024f*Mathf.Sin(.106f*x+.074f*s);
                    float lift=soft*.057f*detail;
                    if(close){
                        float cut=1-Blend(Mathf.Abs(d-.169f),.018f,.069f);
                        float bank=1-Blend(Mathf.Abs(d-.334f),.018f,.08f);
                        lift+=(.0095f*bank-.011f*cut)*guide;
                        shade-=(cut*.154f-bank*.092f+.052f*(1-Blend(d,.53f,2.03f)))*guide;
                    }else shade-=.079f*(1-Blend(d,0,3.7f))*guide;
                    p.y=y+Flank(s,x)+lift;
                    // Fall continuously through the underlying terrain mesh.
                    // Never drape a thin membrane along a steep valley wall.
                    float apron=20.9f+1.38f*Mathf.Cos(x*.241f)-.0039f*x*x;
                    float edge=seam*(1-Blend(s,End+apron-2.2f,End+apron+8.4f));
                    float fade=edge*(1-Blend(d,42+2.2f*Mathf.Sin(s*.044f+x*.2f),58));
                    if(fade<1){
                        float floor=Mathf.Min(land.Height(p.x,p.z)-2.85f,p.y-3.35f);
                        p.y=Mathf.Lerp(floor,p.y,fade);
                    }
                    float cool=soft*.052f+.012f*detail;
                    var tint=pressed?new Color(.761f*shade-cool,.845f*shade-.42f*cool,.955f*shade,1)
                        :new Color(.61f*shade-cool,.677f*shade-.42f*cool,.793f*shade,1);
                    float run=x-.041f*Mathf.Sin(s*.184f+x*.23f);
                    int id=mesh.V(p,tint,run/2.8f,s/7.2f);
                    if(j!=0&&k!=0)mesh.Q(id-strip.Length-1,id-1,id,id-strip.Length);
                }
            }
            mesh.Spawn(root,"Corduroy "+a,snow,false);
        }
        static void Pennant(Geometry g,Vector3 a,Vector3 b,Vector3 c,Color tint)
        {
            int v=g.V(a,tint);g.V(b,tint);g.V(c,tint);g.T(v,v+1,v+2);
            v=g.V(c,tint);g.V(b,tint);g.V(a,tint);g.T(v,v+1,v+2);
        }
        // A shallow, rounded stopping bowl terminates in a flexible orange
        // screen on timber posts. Curve both wings uphill instead of ending
        // the mesh in a straight cut above the bike trail.
        void Arrest(Studio studio,Transform root,bool close)
        {
            var frame=new Geometry();var mesh=new Geometry();
            var rope=C(0xD44921);var bright=C(0xFF7825);var wood=C(0x6A432C);
            var up=Vector3.up;
            Vector3 Edge(float x){
                float s=End+17.1f-.0061f*x*x+.35f*Mathf.Cos(x*.142f);
                return At(s,x);
            }
            for(int k=-10;k<=10;k++){
                float x=k*3;
                var p=Edge(x);
                frame.Tube(p-up*.46f,p+up*1.27f,.074f,.05f,wood,7);
                frame.Tube(p+up*1.06f,p+up*1.31f,.059f,.057f,bright,7);
                if(k==10)continue;
                var q=Edge(x+3);
                Vector3 Net(float u,float v)=>Vector3.Lerp(p,q,u)+up*(.118f+v-.067f*Mathf.Sin(u*Mathf.PI));
                int n=close?12:3;
                for(int i=0;i<n;i++){
                    float a=i/(float)n,b=(i+1)/(float)n;
                    mesh.Beam(Net(a,1),Net(b,1),.026f,.057f,bright);
                    mesh.Beam(Net(a,0),Net(b,0),.023f,.034f,rope);
                    if(close){
                        mesh.Beam(Net(a,0),Net(a,1),.009f,.012f,rope);
                        for(int l=1;l<=3;l++)mesh.Beam(Net(a,l*.25f),Net(b,l*.25f),.011f,.011f,rope);
                    }
                }
            }
            // Snow-covered rocky lip masks the end of the ground ribbon from
            // above and leaves the actual bike entry at the station unobstructed.
            var rock=new Talus(14418);var berm=new Geometry();
            for(int j=-13;j<=13;j++){
                var p=Edge(j*2.26f)+Down(End)*rock.Next(2.38f,3.65f);
                p.y-=rock.Next(2.01f,2.89f);
                rock.Block(berm,p,new Vector3(rock.Next(1.7f,2.8f),rock.Next(1.1f,2.16f),rock.Next(1.4f,2.54f)),
                    C(0x636571),rock.Next(-15,18),rock.Next(-11,14),6);
            }
            frame.Spawn(root,"Snow saddle posts",studio.matte,close);
            mesh.Spawn(root,"Runout screen",studio.matte,false);
            berm.Spawn(root,"Station moraine",studio.matte,close);
        }
        void Markers(Studio studio,Transform root,bool close)
        {
            var red=C(0xE91D13);var dark=C(0x222C3B);var white=C(0xFFF5D7);
            var g=new Geometry();
            var contacts=new Geometry();
            var up=Vector3.up;
            for(int k=0;k<GateCount;k++){
                float s=gates[k];var f=Down(s);
                for(int sign=-1;sign<=1;sign+=2){
                    var outwards=Right(s)*sign;
                    var foot=At(s,centre[k]+sign*Wide);
                    var pole=up*2.66f+outwards*.22f-f*.125f;
                    g.Tube(foot-up*.13f,foot+pole,.052f,.034f,red,close?8:5);
                    g.Tube(foot-up*.04f,foot+pole*.094f,.061f,.046f,dark,6);
                    if(close)g.Tube(foot+pole*.904f,foot+pole*.941f,.038f,.038f,white,6);
                    var tip=foot+pole*.748f-outwards*1.42f+f*(.14f+.092f*Mathf.Sin(k));
                    var top=foot+pole*.918f;var low=foot+pole*.514f;
                    if(close){
                        // Small folded pennants on breakaway posts. Paired faces
                        // keep the turns readable when approaching from either side.
                        var a=top;var b=low;
                        for(int j=1;j<=7;j++){
                            float t=j/7f;
                            var curl=f*(Mathf.Sin(8.3f*t+.37f*k)*.079f*Mathf.Sin(t*Mathf.PI));
                            var c=Vector3.Lerp(top,tip,t)+curl;
                            var d=Vector3.Lerp(low,tip,t)+curl*.56f;
                            var cloth=Color.Lerp(C(0xC40D10),C(0xF9331C),.52f+.42f*Mathf.Sin(t*8));
                            Pennant(g,a,b,c,cloth);
                            if(j<7)Pennant(g,c,b,d,cloth);
                            g.Beam(a,c,.014f,.016f,C(0xFF5231));
                            a=c;b=d;
                        }
                        g.Tube(foot+pole*.548f,foot+pole*.578f,.048f,.048f,dark,6);
                        float x=centre[k]+sign*Wide;
                        Vector3 Spot(float u,float v)=>At(s+u,x+v)+up*.046f;
                        contacts.Quad(Spot(-.25f,-.37f),Spot(.25f,-.37f),Spot(.25f,.37f),Spot(-.25f,.37f),Color.white);
                    }else Pennant(g,top,low,tip,red);
                }
            }
            // Finish leaves the entire wide bowl open for anyone using the shoulder.
            for(int sign=-1;sign<=1;sign+=2){
                float s=End;
                var p=At(s,13*sign);
                var q=Quaternion.LookRotation(Down(s));
                g.Box(p+up*1.85f,new Vector3(.68f,4.05f,.28f),dark,q);
                for(int i=0;i<5;i++)g.Box(p+up*(.5f+i*.67f),new Vector3(.7f,.48f,.3f),i%2==0?red:white,q);
            }
            for(int i=-26;i<26;i++){
                var a=At(End-.08f,i);var b=At(End+.08f,i);
                var c=At(End+.08f,i+1);var d=At(End-.08f,i+1);
                g.Quad(a+up*.056f,b+up*.056f,c+up*.056f,d+up*.056f,i%2==0?red:dark);
            }
            g.Spawn(root,"Fifteen pennants",studio.matte,close);
            if(close){
                var shade=studio.Material("Mist","Snow around marker");
                shade.SetColor("_MistColor",new Color(.071f,.122f,.21f,.43f));
                contacts.Spawn(root,"Post sockets",shade,false);
            }
        }
        void Chairlift(Studio studio,Valley land,Transform root,bool close)
        {
            var steel=C(0x3B454F);var yellow=C(0xF5A116);var white=C(0xCBD1D3);var up=Vector3.up;
            var g=new Geometry();
            var q=Quaternion.LookRotation(axis);
            var feet=new Vector3[Towers];
            for(int i=0;i<Towers;i++){
                float s=Mathf.Lerp(CableBegin,CableEnd,i/(float)(Towers-1));
                var p=origin+axis*(s*.969f)-lateral*CableOffset;
                p.y=land.Height(p.x,p.z);
                feet[i]=p;posts[i]=p+up*(i==0||i==Towers-1?10.8f:17.5f);
            }
            for(int i=0;i<Towers-1;i++){
                float lift=0;
                for(int j=1;j<25;j++){
                    var p=Cable(i+j/25f,0);
                    lift=Mathf.Max(lift,land.Height(p.x,p.z)+9.6f-p.y);
                }
                posts[i]+=up*lift;posts[i+1]+=up*lift;
            }
            for(int i=0;i<Towers;i++){
                var p=posts[i];var foot=feet[i];
                g.Tube(foot-up*1.7f,p,.53f,.27f,white,9);
                g.Tube(foot-up*1.85f,foot+up*1.09f,.85f,.74f,steel,8);
                g.Box(p-up*.39f,new Vector3(6.75f,.45f,.49f),steel,q);
                for(int k=-1;k<=1;k+=2){
                    g.Beam(p-up*2.64f,p+lateral*(2.74f*k)-up*.4f,.22f,.21f,steel);
                    g.Box(p+lateral*(k*2.46f)-up*.105f,new Vector3(.32f,.32f,2.3f),white,q);
                    if(i<Towers-1)for(int j=0;j<10;j++){
                        var from=Cable(i+j*.1f,k);var to=Cable(i+(j+1)*.1f,k);
                        g.Tube(from,to,.05f,.05f,steel,close?5:3,false);
                    }
                }
                if(i!=0&&i!=Towers-1)continue;
                // Enclosed warm waiting room alongside the open cable throat.
                var n=p-lateral*9.6f-up*6.23f;
                void Block(float x,float y,float z,float w,float h,float d,Color tint){
                    g.Box(n+q*new Vector3(x,y,z),new Vector3(w,h,d),tint,q);
                }
                Block(0,-7,0,10,13,14,C(0x716660));
                Block(0,.15f,0,10.8f,3.74f,14.74f,yellow);
                Block(0,.39f,0,11,1.77f,14.93f,C(0x253D52));
                for(int k=-3;k<=3;k++)Block(0,.37f,k*2.3f,11.07f,1.85f,.16f,yellow);
                for(int k=-2;k<=2;k++)Block(k*2.32f,.37f,0,.156f,1.85f,15.02f,yellow);
                Block(0,2.17f,0,12.52f,.46f,16.51f,steel);
                Block(0,2.5f,0,12.58f,.23f,16.56f,C(0xFAFAFF));
                Block(0,-1.36f,0,12.61f,.35f,16.3f,steel);
                Block(6.85f,-1.52f,0,13.48f,.46f,12.4f,C(0xA3A4A2));
            }
            g.Spawn(root,"雪鞍站",studio.matte,close);
            var shell=new Geometry();
            void Body(float y,float w,float h,float d,Color color){
                shell.Box(up*y,new Vector3(w,h,d),color);
            }
            shell.Tube(up*.12f,up*-.25f,.17f,.14f,steel,6);
            shell.Beam(up*-.21f,up*-1.57f+axis*.01f,.105f,.09f,steel);
            Body(-1.57f,2.25f,.22f,2.06f,steel);
            Body(-2.28f,2.07f,1.33f,1.97f,C(0x1C344D));
            Body(-2.98f,2.17f,.55f,2.03f,yellow);
            Body(-3.32f,1.71f,.19f,1.64f,steel);
            for(int k=-1;k<=1;k+=2){
                for(int j=-1;j<=1;j+=2)shell.Beam(new Vector3(j,-1.55f,k*.96f),new Vector3(j,-2.82f,k*.96f),.11f,.12f,yellow);
                shell.Beam(new Vector3(0,-1.55f,k*.99f),new Vector3(0,-2.82f,k*.99f),.08f,.07f,steel);
            }
            var car=shell.Spawn(root,"Citrus gondola",studio.matte,close);
            cabins=new Transform[close?18:12];
            cabins[0]=car.transform;
            for(int i=1;i<cabins.Length;i++)cabins[i]=Object.Instantiate(car,root,false).transform;
            MoveLift(0);
        }
        Vector3 Cable(float t,int sign)
        {
            int i=Mathf.Clamp((int)t,0,Towers-2);
            float u=t-i;
            return Vector3.Lerp(posts[i],posts[i+1],u)-Vector3.up*(12*u*(1-u))+lateral*(2.46f*sign);
        }
        public void MoveLift(float dt)
        {
            if(cabins==null)return;
            travel=Mathf.Repeat(travel+dt*.034f,2*(Towers-1));
            var q=Quaternion.LookRotation(axis);
            for(int i=0;i<cabins.Length;i++){
                float t=Mathf.Repeat(travel+(i+.32f)*(2*(Towers-1))/cabins.Length,2*(Towers-1));
                bool down=t<Towers-1;
                cabins[i].SetPositionAndRotation(Cable(down?t:2*(Towers-1)-t,down?1:-1),q);
            }
        }
    }
}
