using UnityEngine;
using static Altitude.Geometry;

namespace Altitude
{
    // A small enamel pace board at the braking point. Drawn into the same
    // reflector mesh as the chevrons, without a canvas, font or extra renderer.
    static class CornerBoard
    {
        static readonly Color black=C(0x090F13),amber=C(0xFFAC19);
        static readonly Vector2[] zero={
            new(.17f,0),new(.75f,0),new(.91f,.04f),new(1,.16f),new(1,.77f),
            new(.93f,.91f),new(.76f,1),new(.24f,1),new(.07f,.91f),new(0,.77f),
            new(0,.22f),new(.06f,.073f),new(.17f,0)};
        static readonly Vector2[] five={
            new(1,1),new(.06f,1),new(.02f,.55f),new(.65f,.55f),new(.9f,.5f),new(1,.37f),
            new(1,.19f),new(.91f,.07f),new(.72f,0),new(.2f,0),new(0,.082f)};
        static readonly Vector2[] six={
            new(.94f,.966f),new(.69f,1),new(.41f,.964f),new(.14f,.81f),new(0,.58f),
            new(0,.2f),new(.085f,.07f),new(.28f,0),new(.73f,0),new(.93f,.075f),new(1,.21f),
            new(1,.38f),new(.91f,.508f),new(.72f,.55f),new(.28f,.55f),new(0,.48f)};
        static readonly Vector2[] seven={new(0,1),new(1,1),new(1,.91f),new(.28f,0)};
        static readonly Vector2[] eight={
            new(.46f,.509f),new(.14f,.58f),new(.04f,.69f),new(.04f,.85f),new(.13f,.943f),
            new(.32f,1),new(.68f,1),new(.87f,.943f),new(.96f,.85f),new(.96f,.69f),new(.86f,.58f),
            new(.48f,.509f),new(.14f,.429f),new(0,.302f),new(0,.17f),new(.14f,.052f),new(.33f,0),
            new(.67f,0),new(.86f,.052f),new(1,.17f),new(1,.302f),new(.86f,.429f),new(.46f,.509f)};

        public static void Echo(Geometry g,IRoadLine road,float start,float end)
        {
            int at=EastSigns.Count-(EchoRoute.Corners.Length-1);
            for(int n=at+1;n<EastSigns.Count;n++){
                var turn=EastSigns.At(n);
                float before=turn.Kph<65?57:39;
                // Keep the next instruction past the final chevron of the
                // preceding bend. On S bends the short gap is the whole link.
                float s=Mathf.Max(turn.Start-before,EastSigns.At(n-1).End+4)-EastRoute.Offset;
                if(s<start||s>=end)continue;
                // The inside rock cut changes side twice. Use the open shoulder.
                int side=s<720?-1:s>=880&&s<1200?1:-turn.Direction;
                Board(g,road,s,side,turn);
            }
        }

        static void Board(Geometry g,IRoadLine path,float s,int side,EastSigns.Sign turn)
        {
            bool probe=Application.isBatchMode&&RunEvidence.Arg("-altCards")=="1"&&RunEvidence.Arg("-altRun")=="rally";
            // The last pairs have only a few metres between the preceding
            // chevrons and their next instruction. Increase angular size there
            // and before sharp corners, without moving a board into the lane.
            float scale=turn.Kph<=60||turn.Start-EastRoute.Offset-s<28?1.39f:1.2f;
            float lateral=5.05f+scale*.8f;
            float post=1.655f+.43f*scale;
            var q=path.Rotation(s)*Quaternion.Euler(0,side*12,0);
            var mount=path.Point(s,side*lateral,0);
            var p=mount+q*Vector3.up*post;
            var zinc=C(0x6D777C);
            g.Box(mount+q*Vector3.up*(post*.5f+.17f),new Vector3(.111f,post-.26f,.115f),zinc,q);
            g.Beam(mount+q*Vector3.up*.45f,path.Point(s,side*4.96f,.45f),.122f,.113f,zinc);
            g.Beam(mount+q*Vector3.up*.98f,path.Point(s,side*4.96f,.59f),.068f,.067f,zinc);
            g.Box(p,new Vector3(1.58f*scale,.846f*scale,.081f),C(0xA5A29B),q);
            Vector3 Face(float x,float y,float z)=>p+q*new Vector3(x*scale,y*scale,-z);
            if(probe)RiverProof.Card(s,turn,Face(0,0,.061f),q*Vector3.right*scale,q*Vector3.up*scale,lateral);
            void Plate(float x0,float x1,float h,float z,Color ink)
                =>g.Quad(Face(x0,-h,z),Face(x0,h,z),Face(x1,h,z),Face(x1,-h,z),ink);
            Plate(-.773f,.773f,.406f,.047f,black);
            Plate(-.736f,-.208f,.367f,.052f,amber);
            // The stem distinguishes a bend ahead from the repeating chevrons
            // on the bend itself, even at a width of about twenty pixels.
            int dir=turn.Direction;
            Vector3 Arrow(float x,float y)=>Face(-.472f+dir*x,y,.060f);
            void Stem(Vector3 a,Vector3 b,Vector3 c,Vector3 d){
                if(dir>0)g.Quad(a,b,c,d,black);
                else g.Quad(d,c,b,a,black);
            }
            Stem(Arrow(-.195f,-.266f),Arrow(-.195f,.037f),Arrow(-.089f,.037f),Arrow(-.089f,-.266f));
            for(int i=0;i<4;i++){
                Vector3 Bend(int k,float r){
                    float rad=k*Mathf.PI*.125f;
                    return Arrow(-.039f-r*Mathf.Cos(rad),.037f+r*Mathf.Sin(rad));
                }
                Stem(Bend(i,.156f),Bend(i+1,.156f),Bend(i+1,.05f),Bend(i,.05f));
            }
            Stem(Arrow(-.039f,.087f),Arrow(-.039f,.193f),Arrow(.015f,.193f),Arrow(.015f,.087f));
            int top=g.V(Arrow(.006f,.303f),black),end=g.V(Arrow(.223f,.14f),black),bottom=g.V(Arrow(.006f,-.023f),black);
            if(dir>0)g.T(top,end,bottom);else g.T(bottom,end,top);
            void Digit(float left,int value){
                Vector2[] line=value switch {0=>zero,5=>five,6=>six,7=>seven,8=>eight,
                    _=>throw new System.ArgumentException("No pace glyph "+value)};
                Vector2 At(int j)=>new Vector2(left+.292f*line[j].x,-.251f+.502f*line[j].y);
                Vector3 Pos(Vector2 xy)=>Face(xy.x,xy.y,.061f);
                var ink=C(0xFFEDCB);
                for(int j=1;j<line.Length;j++){
                    var a=At(j-1);var b=At(j);
                    var v=(b-a).normalized;var r=new Vector2(-v.y,v.x)*.051f;
                    a-=v*.031f;b+=v*.031f;
                    g.Quad(Pos(a+r),Pos(b+r),Pos(b-r),Pos(a-r),ink);
                }
            }
            Digit(-.073f,turn.Kph/10);
            Digit(.372f,turn.Kph%10);
        }
    }
}
