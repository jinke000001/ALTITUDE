using UnityEngine;
using static Altitude.Geometry;

namespace Altitude
{
    // The fabric is clipped to a tensioned stay. Only its free edge and tip
    // can flex. Both surfaces share the same UVs for the moving hem.
    public sealed class SummitBanner
    {
        readonly Geometry cloth=new Geometry(),metal=new Geometry();
        readonly Studio studio;
        public SummitBanner(Studio s){studio=s;}
        public void Place(Vector3 foot,Vector3 forward,int side,Color dye,float height=3.94f)
        {
            var up=Vector3.up;
            Vector3 ahead=Vector3.ProjectOnPlane(forward,up).normalized;
            Vector3 outer=Vector3.Cross(up,ahead)*side;
            Vector3 wing=(outer*.67f+ahead*.44f)*(height*.226f);
            float radius=height*.0091f;
            metal.Tube(foot+up*.23f,foot+up*(height-.16f),radius,radius*.55f,C(0x2D3542),8);
            metal.Tube(foot+up*.48f,foot+up*.81f,radius*1.9f,radius*1.4f,C(0x5C606B),8);
            const int W=9,H=22;
            for(int face=0;face<2;face++)
                for(int y=0;y<=H;y++)for(int x=0;x<=W;x++){
                    float u=x/(float)W,v=y/(float)H;
                    float turn=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.62f,.998f,v));
                    float curve=(1-Mathf.Pow(1-u,3))*.037f*turn;
                    var p=foot+up*height*(.295f+v*.662f+.069f*u*(1-v)-curve)
                        +wing*(u*(.92f-.46f*turn)+turn*.49f)+outer*(.064f*u*Mathf.Sin(v*5.61f+u));
                    p+=ahead*((u*u)*.096f*Mathf.Sin(13*v+u*3.49f+foot.x));
                    var color=Color.Lerp(dye,C(0x213036),.58f*Mathf.SmoothStep(0,1,(.057f-v)*19));
                    int i=cloth.V(p,color,u,v);
                    if(x==0||y==0)continue;
                    if(face==0)cloth.Q(i-W-2,i-1,i,i-W-1);
                    else cloth.Q(i-W-2,i-W-1,i,i-1);
                }
        }
        public void Raise(Transform root)
        {
            metal.Spawn(root,"Flag stays",studio.metal,false);
            cloth.Spawn(root,"Crest pennants",studio.Finish("Windblown silk",.11f,.21f,6),false);
        }
    }
}
