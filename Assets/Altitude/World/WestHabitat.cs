using UnityEngine;
using static UnityEngine.Mathf;
using static Altitude.Geometry;
using static Altitude.WestSlope;

namespace Altitude
{
    public sealed partial class WestRide
    {
        // Close trail scenery only. The timber lane's contact ribbon and all
        // fork decisions are independent of the pebbles, roots and shadow cards.
        void Thaw(Studio stage,Transform root,Highlands world,WestCut.Treeline limit)
        {
            var stone=stage.Material("Ridges","Stream granite");
            stone.SetTexture("_BaseMap",Resources.Load<Texture2D>("Surfaces/Granite"));
            stone.SetTexture("_Normal",Resources.Load<Texture2D>("Surfaces/GraniteN"));
            stone.SetTexture("_Ground",Resources.Load<Texture2D>("Surfaces/Fallen"));
            stone.SetFloat("_BedRock",1);
            var trees=world.trees;
            var land=world.land;
            for(int group=0;group<3;group++){
                var geo=Habitat(group,trees,land.Height,limit);
                geo.Spawn(root,"Till "+group,stone,true);
                trees.Flush("Stream bank "+group,true);
            }
        }
        internal Geometry Habitat(int group,Canopy trees,System.Func<float,float,float> terrain,WestCut.Treeline limit)
        {
            var g=new Geometry();
            var source=new Talus(3355+group*711);
            float R(float a,float b)=>source.Next(a,b);
            float gate=group==0?0:group==1?Slab:Creek;
            float start=group==0?12:gate-52,end=group==0?81:gate+104;
            float Gap(float s,float x,Vector3 pos){
                float d=Edge(s,x);
                if(group==0){
                    LegacyFoot(pos,false,out var other);
                    d=Min(d,Abs(other)-3.2f);
                    LegacyFoot(pos,true,out var back);
                    d=Min(d,Abs(back)-3.2f);
                }
                if(Board(s))d=Min(d,Abs(x-WoodLine(s))-WoodHalf);
                return d;
            }
            void SlabStone(Vector3 p,float size,float scale,float shade){
                var c=Color.Lerp(C(0x8E897C),C(0xD6D4C8),shade);
                source.Block(g,p,new Vector3(size,scale*size,.83f*size),c,R(-19,17),R(-15,17),6);
            }
            for(int side=-1;side<=1;side+=2){
                for(float s=start;s<end;s+=R(.14f,.37f)){
                    float width=Shoulder(s),x=side*R(2.35f,Min(width-1,10.65f));
                    var pos=Soil(s,x,width,terrain);
                    float room=Gap(s,x,pos);
                    if(room<.08f)continue;
                    float r=R(.22f,1.01f)*Mix(room,-.42f,.85f);
                    if(R(0,1)<.26f){
                        float a=Min(room*.4f,R(.16f,1.26f));
                        if(a>.11f)SlabStone(pos-Vector3.up*a*.24f,a,R(.48f,.87f),R(.15f,.9f));
                    }else{
                        bool warm=R(0,.86f)+Sin(s*.27f)>.6f;
                        int plant=warm?(R(0,1)>.67f?1:2):(R(0,1)<.66f?0:4);
                        trees.Underbrush(pos-Vector3.up*.064f,r,R(.1f,6.25f),plant,R(.58f,.97f));
                    }
                }
                for(float s=start+1;s<end;s+=R(5.55f,12.45f)){
                    float width=Shoulder(s);
                    float x=side*R(4.8f,Min(width-1,10.4f));
                    if(group!=0&&Rail(s)>.17f)x=side*R(8.9f,11.42f);
                    if(Abs(x)>width-.57f)continue;
                    var pos=Soil(s,x,width,terrain)-Vector3.up*.32f;
                    if(Gap(s,x,pos)<2.53f)continue;
                    float h=limit.Cap(pos,R(11.5f,20.5f));
                    if(h>6.8f)trees.Near(pos,h,(int)R(811,94513),R(0,1)<.71f);
                }
            }
            if(group==0){
                // The snow run-out meets the first earthen bank here.
                for(float s=10;s<40;s+=R(1.42f,2.75f)){
                    float width=Shoulder(s),x=R(5.51f,7.48f);
                    var pos=Soil(s,x,width,terrain);
                    float size=Min(.46f*Gap(s,x,pos),R(1.03f,1.98f));
                    if(size>.6f)SlabStone(pos-Vector3.up*.53f,size,R(.77f,1.22f),R(.43f,.89f));
                }
            }
            if(group==2){
                // Keep the crown below the boards, even where the bank rises
                // rapidly. Stones emerge only at the two sides of the stream.
                for(float s=Creek+27;s<Creek+80;s+=R(.29f,.92f)){
                    for(int side=-1;side<=1;side+=2){
                        float x=WoodLine(s)+side*R(1.95f,3.59f);
                        var p=Soil(s,x,Shoulder(s),terrain);
                        float free=Abs(x-WoodLine(s))-WoodHalf;
                        float scale=Min(R(.24f,.95f),free*.6f);
                        p.y=Min(Deck(s,x)-.33f-scale*1.4f,p.y+.074f);
                        SlabStone(p,scale,R(.57f,1.18f),R(.2f,.99f));
                    }
                }
                // Break the uphill lip into wet shingle shelves. Vary the
                // density as well as the size so the bank has open stretches.
                for(float s=Creek+26;s<Creek+78;s+=R(.11f,.38f)){
                    float wet=Sin(s*.54f)+.4f*Cos(s*.82f);
                    float x=R(-.96f,1.25f)+.24f*Sin(.77f*s);
                    var p=Soil(s,x,Shoulder(s),terrain);
                    float room=Min(x-DirtLine(s)-Half(s),WoodLine(s)-x-WoodHalf);
                    if(room<.35f)continue;
                    float channel=At(s).y-.81f;
                    if(R(0,1)<.58f+.27f*wet){
                        float r=Min(room*.48f,R(.20f,1.21f));
                        float baseY=Max(p.y-.16f*r,channel-.64f*r);
                        p.y=Min(baseY,p.y+.74f*r);
                        SlabStone(p,r,R(.67f,1.22f),R(.22f,1));
                    }else if(p.y>channel-.23f){
                        float height=Min(R(.19f,.67f),room*.68f);
                        trees.Underbrush(p-Vector3.up*.077f,height,R(0,6.28f),R(0,1)>.72f?2:4,R(.56f,.88f));
                    }
                }
            }
            return g;
        }
    }
}
