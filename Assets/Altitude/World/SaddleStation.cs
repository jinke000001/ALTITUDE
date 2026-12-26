using UnityEngine;
using static Altitude.Geometry;
using static Altitude.HeadwaterLine;
using static UnityEngine.Mathf;

namespace Altitude
{
    // Navigation references on the shoulders of the high route. The actual
    // saddles and the gate apertures are surveyed in world metres.
    internal static class SaddleStation
    {
        const int Radar=7770,Shift=188;
        static readonly Vector3 Anchor=Centre(Radar,true)+Vector3.forward*Shift;
        public static bool AtShelf(float x,float z)=>Abs(x-Anchor.x)<151&&Abs(z-Anchor.z)<168;
        // Seat the station into the actual survey, including the collision
        // mesh. Preserve the channel and both branches below the lip.
        public static float Shelf(float x,float z,float terrain)
        {
            if(!AtShelf(x,z))return terrain;
            float dx=x-Anchor.x,dz=z-Anchor.z;
            float a=Max(0,Abs(dx+9)-28)*.0107f;
            float b=Max(0,Abs(dz+1)-18)*.012f;
            float blend=SmoothStep(1,0,InverseLerp(.213f,1,Sqrt(a*a+b*b)));
            float bench=Anchor.y+.022f*dx+.046f*dz;
            return Lerp(terrain,bench,blend);
        }

        public static void Build(Studio studio,Valley land,Canopy trees)
        {
            var paint=studio.Finish("山口 • 航标漆",.12f,.12f);
            var orange=C(0xF14216);var white=C(0xFAEEDE);
            var blue=C(0x243A48);var steel=C(0x879CA3);var stone=C(0x777270);
            void Place(float s,float lateral,bool radar){
                var center=Centre(s,true)+Vector3.forward*lateral;
                float Y(float x,float z){
                    if(land.Northern.TryHeight(x,z,out float h))return h;
                    throw new System.InvalidOperationException("Station outside northern survey");
                }
                center.y=Y(center.x,center.z);
                var baseMesh=new Geometry();var lens=new Geometry();
                var apron=new Geometry();
                var talus=new Talus((int)s+1041);
                void Buttress(Vector3 foot,float span){
                    const int sides=16;
                    var granite=C(0xAFACAC);
                    var ledge=new System.Collections.Generic.List<Vector3>();
                    int mid=apron.V(foot-Vector3.up*.68f,granite);
                    for(int r=0;r<=4;r++){
                        for(int j=0;j<sides;j++){
                            float a=2*PI*j/sides;
                            float x=Sin(a),z=Cos(a);
                            float root=(span*.55f)/Max(Abs(x),Abs(z));
                            float reach=root+(span*.27f+1.1f)*r*(1+talus.Next(-.09f,.09f));
                            float e=foot.x+reach*x,n=foot.z+reach*z;
                            float ground=Y(e,n);
                            float lip=foot.y-.84f-r*.45f+(r==0?0:talus.Next(-1.7f,1.7f));
                            float height=Lerp(lip,ground-5.6f,SmoothStep(0,1,r*.25f));
                            int id=apron.V(new Vector3(e,height,n),granite*talus.Next(.76f,1.14f),e*.12f,n*.13f+height*.12f);
                            int prior=j>0?id-1:id+sides-1;
                            if(r==0)apron.T(mid,prior,id);
                            else apron.Q(prior-sides,prior,id,id-sides);
                            if(r==2&&height>ground&&talus.Next(0,1)>.25f)ledge.Add(new Vector3(e,height,n));
                        }
                    }
                    foreach(var p in ledge){
                        float k=talus.Next(1.9f,4.4f);
                        talus.Block(apron,p-Vector3.up*(k*.29f),new Vector3(k*1.3f,k,k),
                            granite,talus.Next(-13,11),talus.Next(-21,19));
                    }
                }
                Vector3 Local(float x,float y,float z)=>center+new Vector3(x,y,z);
                Vector3 Pad(float x,float z,float span){
                    float high=-1e5f,low=1e5f;
                    for(int i=-2;i<=2;i++)for(int j=-2;j<=2;j++){
                        float h=Y(center.x+x+i*span*.25f,center.z+z+j*span*.25f);
                        high=Max(high,h);low=Min(low,h);
                    }
                    var foot=Local(x,high-center.y+.71f,z);
                    if(!radar)Buttress(foot,span);
                    float height=high-low+3.71f;
                    baseMesh.Box(foot-Vector3.up*(height*.5f),new Vector3(span,height,span),stone);
                    return foot;
                }
                var up=Vector3.up;
                var pad=Pad(0,0,radar?12:6);
                float rise=radar?46:24;
                for(int k=0;k<7;k++){
                    float a=k/7f,b=(k+1)/7f;
                    float Radius(float t)=>radar?Lerp(3.8f,2.3f,t):Lerp(1.57f,.83f,t);
                    baseMesh.Tube(pad+up*(a*rise),pad+up*(b*rise),Radius(a),Radius(b),k%2==0?orange:white,12,false);
                }
                var top=pad+up*rise;
                if(radar){
                    baseMesh.Tube(top-up*.8f,top+up*.28f,3.4f,6.97f,blue,16);
                    baseMesh.Tube(top+up*.28f,top+up*2.93f,6.5f,6.5f,orange,16);
                    baseMesh.Tube(top+up*2.93f,top+up*5.27f,6.34f,6.6f,blue,16);
                    baseMesh.Tube(top+up*5.27f,top+up*5.84f,7.25f,7.25f,white,16);
                    // Faceted white radome above the service catwalk.
                    var mid=top+up*8.5f;
                    for(int k=-2;k<5;k++){
                        float a=k*PI/10,b=(k+1)*PI/10;
                        baseMesh.Tube(mid+up*(4.86f*Sin(a)),mid+up*(4.86f*Sin(b)),
                            4.86f*Cos(a),Max(.04f,4.86f*Cos(b)),white,16,k==4);
                    }
                    // Broken scree follows the contour below and behind the outpost.
                    for(int j=0;j<36;j++){
                        float x=talus.Next(-59,43);
                        float z=(j%3==0?1:-1)*talus.Next(13,27);
                        float radius=talus.Next(1.6f,5.7f);
                        if(Abs(x+12)<22&&Abs(z)<20)continue;
                        var p=center+new Vector3(x,0,z);
                        p.y=Y(p.x,p.z)-.19f*radius;
                        talus.Block(apron,p,new Vector3(radius*1.45f,radius,radius*.74f),
                            C(0xDADEDF),talus.Next(-12,13),talus.Next(-14,17));
                    }
                    var house=Pad(-19,-5,12);
                    var walk=house+new Vector3(5.72f,.2f,0);
                    var door=pad+new Vector3(-4.97f,.2f,0);
                    baseMesh.Beam(walk,door,2.4f,.38f,steel);
                    foreach(float edge in new[]{-1f,1f}){
                        var a=walk+Vector3.forward*edge;
                        var b=door+Vector3.forward*edge;
                        baseMesh.Beam(a+up*1.3f,b+up*1.3f,.12f,.15f,orange);
                        for(int j=0;j<=4;j++){
                            var p=Vector3.Lerp(a,b,.25f*j);
                            baseMesh.Tube(p,p+up*1.3f,.07f,.07f,steel,5);
                        }
                    }
                    baseMesh.Box(house+up*2.27f,new Vector3(11,4.54f,9),white);
                    baseMesh.Box(house+up*4.85f,new Vector3(12.5f,.62f,10.5f),orange);
                    for(int k=-1;k<=1;k++){
                        baseMesh.Box(house+new Vector3(5.54f,2.97f,k*2.13f),new Vector3(.15f,1.4f,1.76f),blue);
                    }
                    for(int k=0;k<8;k++){
                        float x=Sin(k*.25f*PI),z=Cos(k*.25f*PI);
                        var a=top+new Vector3(x*6.49f,3,z*6.49f);
                        baseMesh.Tube(a,a+up*2.3f,.14f,.14f,white,6);
                    }
                    top=mid+up*4.86f;
                }else{
                    baseMesh.Tube(top-up*.8f,top+up*.18f,1.04f,2.16f,blue,8);
                    baseMesh.Tube(top+up*.18f,top+up*1.62f,1.93f,1.93f,white,8);
                    baseMesh.Tube(top+up*1.62f,top+up*2.12f,2.26f,2.26f,orange,8);
                    top+=up*2.12f;
                }
                baseMesh.Tube(top,top+up*1.72f,.24f,.24f,steel,6);
                lens.Tube(top+up*1.64f,top+up*2.83f,.78f,.65f,C(0xFF4D1B),8);
                foreach(var mesh in new[]{apron,baseMesh,lens}){
                    trees.Flight?.River(mesh,true);
                    RiverProof.Save(studio,mesh,4);
                    mesh.Spawn(studio.Root,"侧脊台 "+s,mesh==lens?studio.amber:mesh==apron?land.Soil:paint,false);
                }
            }
            Place(6870,183,false);
            Place(7480,-190,false);
            Place(Radar,Shift,true);
        }
    }
}
