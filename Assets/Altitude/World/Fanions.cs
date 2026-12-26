using UnityEngine;
using static Altitude.Geometry;
namespace Altitude
{
    /// Folded orange pennants mark the entry and the outside of a turn.
    public sealed class Fanions
    {
        readonly Geometry frame=new Geometry(),cloth=new Geometry();
        readonly Studio s;
        public Fanions(Studio stage){s=stage;}
        public void Flag(Vector3 foot,Vector3 direction,int side,bool blue=false,float height=1.54f)
        {
            direction.y=0;
            var f=direction.normalized;
            var r=Vector3.Cross(Vector3.up,f);
            var u=Vector3.up;
            var o=foot+u*height;
            frame.Tube(foot-u*.45f,o,.025f,.02f,C(0xEFE1CB),6);
            frame.Tube(foot+u*.43f,foot+u*.62f,.029f,.029f,C(0x323038),6);
            var tint=C(blue?0x1BC8C7:0xFF850E);
            var span=(r*side-f*.22f)*height*.36f;
            var a=o-u*.05f;
            var b=o-u*height*.28f;
            var c=(a+b)*.5f+span;
            for(int k=0;k<2;k++){
                var p=k==0?a:b;var q=k==0?b:a;
                int j=cloth.V(p,tint);cloth.V(q,tint);cloth.V(c,tint);cloth.T(j,j+1,j+2);
                var h=Vector3.Lerp(a,b,.5f)+f*(k==0?.007f:-.007f)+span*.21f;
                var d=u*height*.069f;
                j=cloth.V(h+d,C(0xFFF5DB));cloth.V(h-d,C(0xFFF5DB));cloth.V(h+span*.25f,C(0xFFF5DB));
                cloth.T(j,j+1,j+2);cloth.T(j,j+2,j+1);
            }
        }
        public void Build()
        {
            frame.Spawn(s.Root,"Pennant posts",s.matte);
            cloth.Spawn(s.Root,"Folded cloud pennants",s.Finish("Saffron linen",0,.71f),false);
        }
    }
}
