using UnityEngine;
using static UnityEngine.Mathf;
using static Altitude.Geometry;

namespace Altitude
{
    public sealed partial class NorthPiste
    {
        // Force the edge under the existing upper chair patch. Its first full
        // row in close detail is at -28.5 m. Keep the old geometry independent.
        internal const float Start=-57,End=Join-22;
        internal const int Patches=24;
        static readonly float[] outer={-102,-83,-63,-48,-38,-31,-25};
        static readonly float[] groove={-1.14f,-.53f,-.334f,-.24f,-.17f,-.09f,.09f,.17f,.24f,.334f,.53f,1.14f};
        static readonly float[] distant={-102,-73,-48,-32,-25,-18,-12,-7,-3,0,3,7,12,18,25,32,48,73,102};
        internal const int Stride=45;
        static float Cross(int j,float a,float b)
        {
            // Sorted dual strips remain monotonic even at nineteen metres of
            // lateral displacement. The unused groove fades away at each fork.
            if(j<7)return outer[j];
            if(j<9)return -25+(j-6)*Min(4,(23.86f+a)/3);
            if(j<21)return a+groove[j-9];
            if(j<24)return Lerp(a+1.14f,b-1.14f,(j-20)/4f);
            if(j<36)return b+groove[j-24];
            if(j<38)return 25-(38-j)*Min(4,(23.86f-b)/3);
            return -outer[44-j];
        }
        static float Shade(float d,float guide,out float raise)
        {
            float cut=1-Ease(Abs(d-.17f),.018f,.069f);
            float lip=1-Ease(Abs(d-.334f),.018f,.08f);
            raise=(lip*.0095f-cut*.011f)*guide;
            return (cut*.154f-lip*.092f+.052f*(1-Ease(d,.53f,2.03f)))*guide;
        }
        internal Geometry Patch(int index,bool close,bool pressed)
        {
            var g=new Geometry();
            int n=close?88:38;
            int width=close?Stride:distant.Length;
            for(int i=0;i<=n;i++){
                float s=Lerp(Start,End,(index*n+i)/(float)(n*Patches));
                float main=Track(s),blue=Track(s,true);
                float apart=Abs(blue-main),active=Ease(apart,.8f,3.2f);
                float second=main+(s<2500?-1:1)*Max(3.1f,apart);
                float low=Min(main,second),high=Max(main,second);
                float front=Ease(s,Start,-16);
                float back=Ease(s,Join-27,End);
                float guide=front*(1-back);
                for(int j=0;j<width;j++){
                    float x=close?Cross(j,low,high):distant[j],d=Abs(x);
                    var p=At(s,x);
                    float rough=Ease(d,23,29),detail=Sin(x*.57f+(s-Join)*.063f)+.55f*Cos((s-Join)*.173f-x*.83f);
                    float grey=.983f+.018f*detail+.024f*Sin(.106f*x+.074f*(s-Join));
                    float primary=Abs(x-main),other=Abs(x-second);
                    float lift=0;
                    if(close){
                        grey-=Shade(primary,guide,out float a)+Shade(other,active*guide,out float b);
                        lift=a+b;
                    }else grey-=.095f*(1-Ease(Min(primary,Abs(x-blue)),0,4))*guide;
                    float chill=.052f*rough+.012f*detail;
                    var c=pressed?new Color(.761f*grey-chill,.845f*grey-.42f*chill,.955f*grey)
                                 :new Color(.61f*grey-chill,.677f*grey-.42f*chill,.793f*grey);
                    float apron=Ease(d,37+1.87f*detail,102);
                    float remote=Ease(Max(-1125-p.x,p.z-1940),35,1100);
                    p.y+=lift+.057f*rough*detail-Lerp(19,44,remote)*apron-40*(1-front)-.37f*back;
                    int id=g.V(p,c,(x-.041f*Sin((s-Join)*.184f+x*.23f))/2.8f,(s-Join)/7.2f);
                    if(i!=0&&j!=0)g.Q(id-width-1,id-1,id,id-width);
                }
            }
            return g;
        }
        internal Geometry Pennants(int index,bool close)
        {
            var g=new Geometry();
            var red=C(0xE91D13);var steel=C(0x223447);var white=C(0xFFF1DB);
            var azure=C(0x086FC9);
            for(int n=0;n<NewGates;n++){
                float s=Gate(n);
                if((int)((s-Start)/(End-Start)*Patches)!=index)continue;
                for(int b=0;b<(Split(n)?2:1);b++)for(int k=-1;k<=1;k+=2){
                    var tint=b==0?red:azure;
                    var foot=At(s,Lane(n,b==1)+SnowBowl.Wide*k);
                    var side=Right(s)*k;
                    var down=Down(s);
                    var pole=Vector3.up*2.66f+side*.22f-down*.125f;
                    g.Tube(foot-Vector3.up*.13f,foot+pole,.052f,.034f,tint,close?8:5);
                    if(close){
                        g.Tube(foot-Vector3.up*.04f,foot+pole*.094f,.061f,.046f,steel,6);
                        g.Tube(foot+pole*.904f,foot+pole*.941f,.038f,.038f,white,6);
                    }
                    var tip=foot+pole*.748f-side*1.42f+down*(.14f+.092f*Sin(n));
                    var top=foot+pole*.918f;var bottom=foot+pole*.514f;
                    var p=top;var q=bottom;
                    int folds=close?5:1;
                    for(int j=1;j<=folds;j++){
                        float t=j/(float)folds;
                        var ripple=down*(Sin(8.3f*t+.37f*n)*.081f*Sin(t*PI));
                        var a=Vector3.Lerp(top,tip,t)+ripple;
                        var c=Vector3.Lerp(bottom,tip,t)+ripple*.56f;
                        var cloth=Color.Lerp(tint,white,(.5f+.5f*Sin(t*8))*.13f);
                        Flag(g,p,q,a,cloth);
                        if(j<folds)Flag(g,a,q,c,cloth);
                        p=a;q=c;
                    }
                }
            }
            return g;
        }
        static void Flag(Geometry g,Vector3 a,Vector3 b,Vector3 c,Color tint)
        {
            int v=g.V(a,tint);g.V(b,tint);g.V(c,tint);g.T(v,v+1,v+2);
            v=g.V(c,tint);g.V(b,tint);g.V(a,tint);g.T(v,v+1,v+2);
        }
        public void Build(Studio studio,bool close)
        {
            if(Prefix==0)return;
            var root=Node(studio.Root,"北脊雪槽");
            bool pressed=Resources.Load<Texture2D>("Surfaces/SkiSnow")!=null&&Resources.Load<Texture2D>("Surfaces/SkiSnowN")!=null;
            var snow=studio.Finish("North shoulder snow",.07f,0,10,pressed?"SkiSnow":"Snow",pressed?.39f:.16f);
            if(!pressed)snow.SetTexture("_BaseMap",Texture2D.whiteTexture);
            for(int j=0;j<Patches;j++){
                Patch(j,close,pressed).Spawn(root,"Crown "+j,snow,false);
                Pennants(j,close).Spawn(root,"Two lines "+j,studio.matte,close);
            }
        }
    }
}
