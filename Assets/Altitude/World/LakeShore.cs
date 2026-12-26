using UnityEngine;
using static Altitude.Geometry;
namespace Altitude
{
    /// Terrain and shader use the same three lips. Each lip erodes by a different
    /// amount across the channel, and the upstream and downstream pools stay flat.
    public sealed class LakeShore
    {
        readonly Studio s;
        readonly Valley land;
        readonly Canopy trees;
        readonly Material water,basalt;
        readonly Talus t=new Talus(49233){Waterline=Surface};
        float R(float a,float b)=>t.Next(a,b);
        public static float Surface(float x,float z)=>Valley.Cascade(Profile(x,z));
        static float Profile(float x,float z)
        {
            if(z<161||z>477)return z;
            float sway=6.7f*Mathf.Sin(x*.13f+z*.018f)+2.1f*Mathf.Sin(x*.49f-z*.026f)+1.2f*Mathf.Sin(x*.95f);
            float influence=Mathf.SmoothStep(0,1,Mathf.Clamp01((478-z)*.025f));
            return z+sway*influence;
        }
        public LakeShore(Studio studio,Valley valley,Canopy canopy,Moraine inlet)
        {
            s=studio;land=valley;trees=canopy;
            water=s.Material("Water","Glacial meltwater");
            water.SetTexture("_Waves",Resources.Load<Texture2D>("Surfaces/GraniteN"));
            water.SetTexture("_Foam",Resources.Load<Texture2D>("Surfaces/Cliff"));
            basalt=s.Material("Ridges","Split granite");
            basalt.SetTexture("_BaseMap",Resources.Load<Texture2D>("Surfaces/Cliff"));
            basalt.SetTexture("_Normal",Resources.Load<Texture2D>("Surfaces/CliffN"));
            basalt.SetTexture("_Ground",Resources.Load<Texture2D>("Surfaces/Fallen"));
            basalt.SetFloat("_BedRock",1);
            basalt.SetFloat("_Fluvial",1);
            Sheet(-1135,155,5,16);
            Sheet(155,475,1,56);
            Sheet(475,1940,5,16);
            Headwaters();
            inlet.Plant(studio,trees,basalt);
            Banks();
            StoneCreek.Build(studio,land,trees,water,basalt);
            if(!studio.Night)Blowback();
        }
        // A fixed number of GPU-animated cells along each impact line. Their
        // height follows the surveyed pool, including both displaced main lips
        // and the much smaller east fork. No per-frame allocations or sorting.
        void Blowback()
        {
            var rng=new System.Random(89626);
            float Between(float a,float b)=>Mathf.Lerp(a,b,(float)rng.NextDouble());
            var haze=s.Material("Plunge","Waterfall spray");
            haze.SetTexture("_Spray",water.GetTexture("_Waves"));
            void Clouds(bool eastern,int[] lips)
            {
                var g=new Geometry();
                foreach(int lip in lips){
                    float scale=eastern?.71f:1;
                    float width=eastern?StoneCreek.Width(lip):Valley.Shore(lip)*.86f;
                    float centre=eastern?StoneCreek.Axis(lip):Valley.RiverX(lip);
                    for(int row=0;row<3;row++){
                        for(float along=-width;along<width;along+=Between(3.1f,5.9f)*scale){
                            float x=centre+along;
                            float z=eastern?lip:lip+lip-Profile(x,lip);
                            z+=Between(-4.3f,1.7f)-row*1.4f;
                            float y=eastern?StoneCreek.Height(z):Surface(x,z);
                            float loft=row==2?1.78f:1;
                            float w=Between(5.9f,10.3f)*scale;
                            float h=Between(2.7f,4.7f)*loft*scale;
                            var center=new Vector3(x,y+Between(.33f,1.45f)*loft*scale,z);
                            var tint=new Color(w/16,h/16,Between(0,1),Between(.18f,.34f)/loft);
                            var edge=Vector3.right*w;
                            var lift=Vector3.up*h;
                            g.Quad(center-edge-lift,center+edge-lift,center+edge+lift,center-edge+lift,tint);
                        }
                    }
                }
                g.Spawn(s.Root,eastern?"Stone gate spindrift":"Three falls • spray",haze,false);
            }
            Clouds(false,new[]{198,275,394});
            Clouds(true,new[]{333,367,472,579,755,831});
        }
        void Headwaters()
        {
            const int span=9;
            for(int start=(int)HeadwaterLine.Seam;start<HeadwaterLine.Source;start+=720){
                int end=Mathf.Min(start+720,HeadwaterLine.Source);
                var stream=new Geometry();
                for(int s=start;s<=end;s+=10){
                    float gradient=Mathf.Clamp01(Mathf.Abs(HeadwaterLine.Level(s+2)-HeadwaterLine.Level(s-2))*.28f);
                    for(int j=-4;j<=4;j++){
                        float f=j*.25f;
                        // The long stream turns east and west. Keep the flow map in
                        // metres along the actual bed so the eddies follow each bend.
                        var flowMap=new Color(gradient,HeadwaterLine.HalfWidth(s)/160f,0);
                        int a=stream.V(HeadwaterLine.Sheet(s,f),flowMap,f,s);
                        if(s!=start&&j!=-4)stream.Q(a-span-1,a-1,a,a-span);
                    }
                }
                trees.Flight?.River(stream);
                RiverProof.Save(this.s,stream,2);
                stream.Spawn(this.s.Root,"冰川支流 "+start,water,false);
            }
        }
        void Sheet(int start,int end,int step,int cross)
        {
            var lake=new Geometry();
            int span=cross*2+1;
            for(int z=start;z<=end;z+=step){
                float width=Valley.Shore(z)+6;
                for(int j=-cross;j<=cross;j++){
                    float f=(float)j/cross,x=Valley.RiverX(z)+f*width;
                    float h=Surface(x,z);
                    float flow=Mathf.Clamp01(Mathf.Abs(Surface(x,z+2)-Surface(x,z-2))*.28f);
                    float profile=Profile(x,z);
                    float toe=Mathf.Min(Mathf.Abs(profile-198),Mathf.Min(Mathf.Abs(profile-275),Mathf.Abs(profile-394)));
                    var waterMap=new Color(1,1,Mathf.Clamp01(1-toe*.061f));
                    int a=lake.V(new Vector3(x,h,z),waterMap,f,flow);
                    if(z!=start&&j!=-cross)lake.Q(a-span-1,a-1,a,a-span);
                }
            }
            trees.Flight?.River(lake);
            RiverProof.Save(s,lake,3);
            RiverProof.Shore(s,lake,2);
            lake.Spawn(s.Root,"回青湖 • 三叠瀑 "+start,water,false);
        }
        void Banks()
        {
            for(int sum=-860;sum<1660;sum+=120){
                var shore=new Geometry();
                for(int side=-1;side<=1;side+=2){
                    for(float z=sum;z<sum+120;z+=R(3,9)){
                        float waterX=Valley.RiverX(z);
                        float bank=Valley.Shore(z);
                        float x=waterX+side*(bank+R(-2,6));
                        float y=Surface(x,z);
                        bool close=z>-242&&z<552;
                        var color=Color.Lerp(C(0x94979F),C(0xFFEFE4),R(.27f,1));
                        float size=R(2,7.1f);
                        t.Block(shore,new Vector3(x,y-.97f,z),new Vector3(size*1.24f,R(.56f,1.22f)*size,size),color,R(-21,24),R(-13,9));
                        for(int j=0;j<(close?5:1);j++){
                            float h=R(.61f,3.2f);
                            var at=new Vector3(x-side*R(2,7),y-.31f,z+R(-4,4));
                            t.Block(shore,at,new Vector3(h*1.34f,h*.68f,h),color*R(.72f,1.14f),R(-24,23),R(-11,15),5);
                        }
                        if(!close&&z<840)continue;
                        float radius=R(6.1f,12.9f);
                        float px=x+side*R(7,16);
                        float peak=land.Height(px,z);
                        float centre=Mathf.Lerp(peak,y,.4f);
                        float height=Mathf.Clamp(.61f*(peak-y)+R(1.7f,5.6f),4,18)*(.69f+.29f*Mathf.Sin(z*.086f+side*2.1f));
                        if(Mathf.Abs(z)<21)height=Mathf.Min(height,52-centre);
                        // Anchor the toe to the channel before adding the upper stone.
                        // The crests of the stone gates rise 300 m within one footprint.
                        centre=Mathf.Min(centre,y+height*.46f);
                        if(height>3.7f&&R(0,1)<.72f){
                            t.Block(shore,new Vector3(px,centre,z),new Vector3(radius*1.14f,height,radius),color,R(-16,24),R(-14,16));
                            if(R(0,1)>.48f)t.Block(shore,new Vector3(px+side*7,centre+height*.28f,z+5),new Vector3(radius*.83f,height*1.16f,radius*.93f),color,R(-24,17),R(-19,21));
                        }
                        // Clustered larch, above the high-water mark and clear of both bridgeheads.
                        if(Mathf.Abs(z)>41&&R(0,1)<.84f){
                            int species=R(0,1)<.6f?1:0;
                            for(int k=0;k<5;k++){
                                float tx=px+side*R(7,37),tz=z+R(-11,11);
                                if(tx< -148&&tz<134||tx>147&&tz<103)continue;
                                float ty=land.Height(tx,tz);
                                if(ty<Surface(tx,tz)+7||Mathf.Abs(ty-land.Height(tx+3,tz))>4.1f)continue;
                                trees.Tree(new Vector3(tx,ty-1.7f,tz),R(8,21),k==2?0:species,R(0,3),R(.74f,1),3);
                            }
                        }
                    }
                }
                trees.Flight?.Include(shore);
                RiverProof.Shore(s,shore,3);
                shore.Spawn(s.Root,"Lakeside "+sum,basalt,false);
                trees.Flush("Alders "+sum);
            }
            Falls();
        }
        void Falls()
        {
            foreach(int lip in new[]{207,287,404}){
                var rocks=new Geometry();
                float width=Valley.Shore(lip);
                float x0=Valley.RiverX(lip),deck=Valley.Cascade(lip+18);
                float floor=Valley.Cascade(lip-18);
                // Each shelf grows from its bank. Leave two uneven runs of open
                // water, not a single white sheet punctured with isolated spikes.
                int sign=lip==287?-1:1;
                for(int side=-1;side<=1;side+=2){
                    float reach=side==sign?.43f:.23f;
                    for(int tier=0;tier<4;tier++){
                        float across=width*(1.04f-tier*reach*.255f);
                        float far=deck+.13f*(deck-floor)+R(-.6f,4.6f);
                        float near=floor-6;
                        float h=(far-near)*.5f;
                        var push=new Vector3(x0+side*across,near+h,lip+side*4+R(-6,5));
                        float r=width*R(.17f,.325f)*(1-tier*.118f);
                        t.Block(rocks,push,new Vector3(r,h,11+R(0,6)),C(0xD6C9BA),R(-8,3),R(-6,7),9);
                        for(int k=0;k<3;k++){
                            float u=R(.33f,.85f);
                            t.Block(rocks,push+new Vector3(-r*side*u,-h*.34f,-R(8,22)),new Vector3(8.75f*u,h*.71f,8.6f),C(0xB3A8A2),R(-9,7),R(-14,14),8);
                        }
                    }
                }
                float centre=x0+width*(-.24f*sign+R(-.107f,.106f));
                for(int j=0;j<5;j++){
                    float x=centre+j*1.68f*sign;
                    float z=lip+9-j*5.4f;
                    float top=Mathf.Max(floor+2,Mathf.Lerp(deck,floor,j*.19f)+R(2,6));
                    float h=(top-floor)*.5f+2.4f;
                    t.Block(rocks,new Vector3(x,top-h,z),new Vector3(R(2.6f,5.2f),h,R(3.8f,8)),C(0xA39B96),R(-4,5),R(-8,8),8);
                }
                for(int j=0;j<27;j++){
                    float z=lip-R(8,31),x=x0+R(-.89f,.89f)*width;
                    float h=R(.6f,3.2f);
                    t.Block(rocks,new Vector3(x,floor-.35f,z),new Vector3(h*1.4f,h*.81f,h),C(0x938D90),R(-15,15),R(-6,8));
                }
                trees.Flight?.Include(rocks);
                RiverProof.Shore(s,rocks,4);
                rocks.Spawn(s.Root,"Rapids "+lip,basalt,false);
            }
        }
    }
}
