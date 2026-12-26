using UnityEngine;
using static UnityEngine.Mathf;
using static Altitude.Geometry;

namespace Altitude
{
    public sealed partial class NorthPiste
    {
        // Use the same snow height as the flag poles. Keep both racing lines
        // and the full reachable runout free of structures, even at the forks.
        public GameObject Landmarks(Studio studio,Material rock,bool close)
        {
            var root=Node(studio.Root,"风口岩脊");
            var cirques=Node(root,"Cirque rock groups");
            var chipped=new Talus(93801);
            float R(float a,float b)=>chipped.Next(a,b);
            var rime=C(0xC0C9DA);
            var band=C(0x857F7C);
            for(int j=0;j<Patches;j++){
                var cliffs=new Geometry();
                float start=Join*j/Patches;
                for(int side=-1;side<=1;side+=2){
                    int groups=RoundToInt(R(.3f,4.3f));
                    for(int i=0;i<groups;i++){
                        float centre=start+R(8,202);
                        if(centre>Join-130)continue;
                        float peak=R(3.7f,8.1f);
                        bool wall=Sin(centre*.0054f)*side>.44f;
                        if(!wall)peak*=.62f;
                        int n=wall?10:5;
                        for(int k=0;k<n;k++){
                            float t=k/(n-1f),ridge=Sin(PI*t);
                            float s=centre+(t-.5f)*peak*5.7f+R(-1,1);
                            float r=peak*R(.26f,.53f)*(1+.84f*ridge);
                            var a=At(s,side*(R(32.7f,36.9f)+r*.55f));
                            a.y-=.13f+r*.28f;
                            chipped.Block(cliffs,a,new Vector3(r*.89f,r*(wall?1.13f:.85f),r*.97f),
                                Color.Lerp(band,rime,R(.24f,.92f)),R(-19,15),R(-17,24),7);
                            if(k%2==1){
                                var p=At(s+R(-8,8),side*R(28.9f,31));
                                float b=R(.44f,1.15f);
                                chipped.Block(cliffs,p-Vector3.up*b*.52f,new Vector3(b*.77f,b,b*1.2f),band,13,-8,6);
                            }
                        }
                    }
                }
                cliffs.Spawn(cirques,"Cirque "+j,rock,close);
            }
            var timber=new Geometry();
            var pole=C(0x614A36);var plank=C(0x735C49);
            // The higher rows block crosswind, short orange sleeves mark
            // gaps where patrol can reach either of the two lines.
            void Fence(int start,int end,int side)
            {
                Vector3 Post(float s)=>At(s,side*(30.2f+Sin(.017f*s)*.82f));
                for(int i=start;i<end;i+=4){
                    var p=Post(i);var q=Post(i+4);
                    var up=Vector3.up+side*Right(i)*.17f;
                    var tip=p+up*1.55f;
                    timber.Beam(p-Vector3.up*.32f,tip,.122f,.122f,pole);
                    if(i==start||i+4>=end){
                        timber.Beam(tip-up*.37f,tip,.143f,.143f,C(0xFB4927));
                        if(i+4>=end)break;
                    }
                    for(int n=0;n<4;n++){
                        var y=up*(.34f+n*.25f);
                        timber.Beam(p+y,q+y,.075f,.16f,plank);
                    }
                    if((i-start)%12==0)timber.Beam(tip-up*.3f,p+side*Right(i)*1.1f-Vector3.up*.27f,.103f,.103f,pole);
                }
            }
            Fence(14,108,-1);Fence(270,352,1);Fence(882,963,-1);
            Fence(1184,1290,-1);Fence(1518,1630,1);Fence(2320,2362,1);
            Fence(3110,3222,1);Fence(3236,3342,1);Fence(3685,3793,-1);
            Fence(4904,4976,1);
            timber.Spawn(root,"风口雪栅",studio.matte,close);
            return cirques.gameObject;
        }
    }
}
