using UnityEngine;
using static UnityEngine.Mathf;
using static Altitude.Geometry;

namespace Altitude
{
    // The two runs share the saddle but the player has already chosen a
    // distance. This marker lives with the rider's layer, never the shared hill.
    public sealed partial class WestRide
    {
        public void Entrance(Studio stage)
        {
            var other=new WestRide(old,!Extended);
            int dir=Extended?1:-1;
            const float at=37.5f;
            var forward=(old.Line.Direction(17)+other.Direction(at)*.38f);
            forward.y=0;
            var q=Quaternion.LookRotation(forward.normalized,Vector3.up);
            var p=other.Point(at,0,1.03f);
            Vector3 On(float x,float y,float z)=>p+q*new Vector3(x,y,-z);
            var timber=new Geometry();var face=new Geometry();
            var color=C(Extended?0xFF9D1F:0x26D3D4);
            var dark=C(0x151E25);
            foreach(int side in new[]{-1,1}){
                timber.Box(On(side*1.25f,-.49f,-.087f),new Vector3(.134f,1.98f,.122f),C(0xAB8355),q);
                timber.Box(On(side*1.25f,.428f,-.087f),new Vector3(.139f,.105f,.125f),color,q);
            }
            timber.Box(p,new Vector3(3.15f,.721f,.102f),C(0x83664A),q);
            void Panel(float a,float b,float h,float z,Color tint)=>
                face.Quad(On(a,-h,z),On(a,h,z),On(b,h,z),On(b,-h,z),tint);
            Panel(-1.55f,1.55f,.34f,.055f,dark);
            Panel(-1.55f,-1.45f,.34f,.063f,color);
            Panel(1.45f,1.55f,.34f,.063f,color);
            for(int n=-2;n<=2;n++){
                float x=n*.541f;
                float l=x-.115f*dir,r=x+.114f*dir;
                var mid=On(r,0,.063f);var delta=q*Vector3.right*.106f;
                var a=On(l,.26f,.063f);var b=On(l,-.26f,.063f);
                face.Quad(a-delta,a+delta,mid+delta,mid-delta,color);
                face.Quad(mid-delta,mid+delta,b+delta,b-delta,color);
            }
            timber.Spawn(stage.Root,"Saddle gate",stage.matte);
            face.Spawn(stage.Root,"Course direction",stage.Finish("Turn arrow",.02f,.56f),false);
            var line=new Fanions(stage);
            foreach(float s in new[]{44f,55f}){
                foreach(int side in new[]{-1,1}){
                    float x=side*(Half(s)+.39f);
                    line.Flag(Point(s,x),Direction(s),side,!Extended,1.66f);
                }
            }
            line.Build();
        }
    }
}
