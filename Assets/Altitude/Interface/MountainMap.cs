using UnityEngine;
using static Altitude.Geometry;

namespace Altitude
{
    // A north-up projection of the playable world, including the snow saddle,
    // the three elevations at Redbow, and both sides of the river.
    public sealed partial class AltitudeGame
    {
        bool showingMap;
        float gameFarClip;
        static readonly Color[] inks={C(0xFF773C),C(0x69E6FF),C(0xB6F34E),C(0xFFD955),C(0xE9A0FF)};
        readonly Vector2[][] mapLines=new Vector2[5][];
        float drawnWidth,drawnHeight;
        int drawnCourse=-2;
        void MapView()
        {
            if(!showingMap){
                var hillside=Daylight();
                if(current!=hillside)current.Hide();
                hillside.Forest.SetActive(false);
                hillside.LowForest.SetActive(true);
                foreach(var actor in hillside.Actors)if(actor)actor.SetActive(false);
                hillside.Scene.Enter();
                Shader.SetGlobalVector("_Mist",new Vector4(.30f,.455f,.62f,.000028f));
                gameFarClip=chase.farClipPlane;
                chase.farClipPlane=24200;
                chase.orthographic=true;
                showingMap=true;
            }
            var q=Quaternion.Euler(31,0,0);
            float half=1120;
            var center=new Vector3(0,235,500);
            if(Full){
                switch(sport){
                    case Rally: half=2990;center=new Vector3(2430,512,2170);break;
                    case Wing: half=839;center=new Vector3(130,367,500);break;
                    case Bike: half=538;center=new Vector3(-593,162,424);break;
                    case Air: half=5140;center=new Vector3(-1420,845,5670);break;
                    case Ski: half=2330;center=new Vector3(-2820,1160,1970);break;
                }
            }
            chase.orthographicSize=half*Mathf.Max(1,(16f/9)/chase.aspect);
            // At this scale the snow-side stones project as isolated dark
            // specks. Leave the fences visible and restore all rocks on exit.
            day.Cirques.SetActive(chase.orthographicSize<2200);
            center.x-=.32f*chase.aspect*chase.orthographicSize;
            float distance=Mathf.Max(Full?8600:5400,2.03f*chase.orthographicSize);
            chase.transform.SetPositionAndRotation(center-q*Vector3.forward*distance,q);
        }
        void EndMapView()
        {
            if(!showingMap)return;
            showingMap=false;
            chase.orthographic=false;
            chase.farClipPlane=gameFarClip;
            day.Cirques.SetActive(true);
            if(current!=day)day.Hide();
            else{
                day.Forest.SetActive(sport==Bike);day.LowForest.SetActive(sport!=Bike);
                if(day.Actors[ActorSlot])day.Actors[ActorSlot].SetActive(true);
            }
            current.Scene.Enter();
            snap=true;
        }
        Vector2 MapPoint(Vector3 ground)
        {
            var screen=chase.WorldToScreenPoint(ground);
            return new Vector2(screen.x/scale,sh-screen.y/scale);
        }
        void SurveyLines()
        {
            int which=Full?sport:-1;
            if(drawnWidth==sw&&drawnHeight==sh&&drawnCourse==which)return;
            drawnCourse=which;
            drawnWidth=sw;drawnHeight=sh;
            var west=day.World.land.West;
            var slope=day.World.land.Snow;
            void Trace(int id,int steps,System.Func<float,Vector3> coord)
            {
                var line=new Vector2[steps+1];
                for(int k=0;k<=steps;k++)line[k]=MapPoint(coord(k/(float)steps));
                mapLines[id]=line;
            }
            if(Full&&sport==Rally){
                Trace(Rally,469,t=>day.World.East.Path.Point(t*EastRoute.Length));return;
            }
            if(Full&&sport==Ski){
                var north=new NorthPiste(slope);
                Trace(Ski,242,t=>north.At(t*north.Length,north.Track(t*north.Length)));return;
            }
            if(Full&&course is RidgeWingsuit ridge){
                var marks=ridge.Route.Marks;
                int count=marks.Length+1;
                Trace(Wing,count,t=>{
                    int i=Mathf.RoundToInt(t*count);
                    return i==0?StoneLine.Leap:i==count?StoneLine.Meadow:marks[i-1].Centre;
                });
                return;
            }
            if(Full&&sport==Bike){
                var ride=new WestRide(west);
                Trace(Bike,415,t=>ride.Way(t*ride.Length,true));return;
            }
            if(Full&&sport==Air){
                Trace(Air,440,t=>{
                    float s=t*HeadwaterLine.End;
                    return s<HeadwaterLine.Join?AirTrack.Corridor(s+AirTrack.StartZ):HeadwaterLine.Centre(s);
                });
                return;
            }
            Trace(Rally,143,t=>day.Path.Point(t*EchoRoute.Length));
            Trace(Ski,73,t=>slope.At(t*slope.Length,slope.Track(t*slope.Length)));
            Trace(Bike,88,t=>west.Way(t*west.Length,true));
            Trace(Air,64,t=>AirTrack.Corridor(Mathf.Lerp(AirTrack.StartZ,AirTrack.FinishZ,t)));
            var gates=StoneLine.Gates;
            Trace(Wing,4,t=>Mathf.RoundToInt(t*4) switch{
                0=>StoneLine.Leap,4=>StoneLine.Meadow,
                int i=>gates[i-1].Centre
            });
        }
        static void Dot(float x,float y,float radius,Color color)
        {
            GUI.DrawTexture(new Rect(x-radius,y-radius,2*radius,2*radius),
                Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,color.linear,0,radius);
        }
        void MapRoute(int id,bool active)
        {
            var pts=mapLines[id];
            Color ink=inks[id];
            float width=active?8:4.5f;
            for(int n=0;n<2;n++){
                Color c=n==0?Fade(Night,active?.96f:.74f):Fade(ink,active?1:.85f);
                float r=width+(n==0?4.5f:0);
                for(int i=1;i<pts.Length;i++){
                    var a=pts[i-1];var b=pts[i];
                    var d=b-a;var extra=d.normalized*.75f;
                    Stroke(a.x-extra.x,a.y-extra.y,d.x+extra.x*2,d.y+extra.y*2,r,c);
                }
            }
            // An open chevron shows the direction of travel on each line.
            int mid=id==Wing?2:pts.Length/2;
            var at=pts[mid];var dir=(at-pts[mid-1]).normalized;
            var side=new Vector2(dir.y,-dir.x);
            for(int i=-1;i<=1;i+=2){
                var delta=(side*i*.62f-dir)*(active?15:11);
                Stroke(at.x,at.y,delta.x,delta.y,active?8:6,Night);
                Stroke(at.x,at.y,delta.x,delta.y,active?4:3,Paper);
            }
        }
        void MapPins(int id)
        {
            var line=mapLines[id];var p=line[0];var end=line[line.Length-1];
            float r=id==sport?30:22;
            var c=inks[id];
            if(id==Bike){
                var delta=new Vector2(51,23);
                Stroke(p.x,p.y,delta.x,delta.y,4,Night);
                Dot(p.x,p.y,8,Night);Dot(p.x,p.y,5,c);
                p+=delta;
                var tab=new Vector2(-31,-16);
                Stroke(end.x,end.y,tab.x,tab.y,3,Night);end+=tab;
            }
            Block(end.x-10,end.y-10,20,20,Night);
            Block(end.x-6,end.y-6,12,12,c);
            if(id==sport)Dot(p.x,p.y,r+6,Bright);
            Dot(p.x,p.y,r+3,Night);Dot(p.x,p.y,r,c);
            Text((id+1).ToString("D2"),p.x-41,p.y-28,82,56,id==sport?29:24,Night,TextAnchor.MiddleCenter,true);
        }
        void MapLabel(Vector2 p,string title,int x,int y)
        {
            float w=title.Length*22+33;
            // Keep even the longest endpoint in the safe area on 16:10 displays.
            if(x>0&&p.x+x+w>sw-36)x=-x;
            float bx=Mathf.Clamp(p.x+x-(x<0?w:0),24,sw-24-w),by=Mathf.Clamp(p.y+y,50,sh-64);
            Stroke(p.x,p.y,(x<0?bx+w:bx)-p.x,by-p.y,2,Fade(Paper,.86f));
            Dot(p.x,p.y,5,Night);Dot(p.x,p.y,3,Paper);
            Block(bx,by-22,w,44,Fade(Ink,.91f));
            Text(title,bx,by-22,w,44,21,Paper,TextAnchor.MiddleCenter);
        }
        void AtlasCard()
        {
            SurveyLines();
            Shade(true);
            Block(0,0,sw,sh,Fade(C(0x061F27),.13f));
            if(Full&&sport==Rally){
                var line=day.World.East.Path;
                MapRoute(sport,true);
                MapLabel(MapPoint(line.Point(1493)),"双回头弯",-79,-60);
                MapLabel(MapPoint(line.Point(4556)),"花岗岩坡",82,-35);
                MapLabel(MapPoint(line.Point(6765)),"下坡急右",104,53);
                MapLabel(MapPoint(line.Point(8140)),"回声壁",-83,-48);
                MapLabel(MapPoint(line.Point(12770)),"望桥台",35,-97);
                MapLabel(MapPoint(line.Point(14390)),"赤弓桥",-44,85);
                MapPins(sport);
            }else if(Full&&sport==Ski){
                var north=new NorthPiste(day.World.land.Snow);
                MapRoute(sport,true);
                MapLabel(MapPoint(north.At(0)),"北脊风口",89,-42);
                MapLabel(MapPoint(north.At(1360)),"双槽",-56,94);
                MapLabel(MapPoint(north.At(3460)),"冰脊",69,-58);
                MapLabel(MapPoint(north.At(NorthPiste.Join)),"北坡雪碗",-84,20);
                MapLabel(MapPoint(north.At(north.Length)),"雪鞍站",-82,35);
                MapPins(sport);
            }else if(Full&&course is RidgeWingsuit ridge){
                MapRoute(sport,true);
                var p=MapPoint(ridge.Route.WestGate.Centre);
                foreach(int i in new[]{2,4}){
                    var to=mapLines[Wing][i]-p;
                    Stroke(p.x,p.y,to.x,to.y,9,Night);
                    Stroke(p.x,p.y,to.x,to.y,5,Ice);
                }
                MapLabel(mapLines[Wing][0],"石门崖",78,28);
                MapLabel(mapLines[Wing][1],"石门外肩",-114,-39);
                MapLabel(mapLines[Wing][2],"开伞区",107,-45);
                MapLabel(p,"西岸近线",-85,-66);
                MapLabel(mapLines[Wing][3],"东岸大弧",92,12);
                MapLabel(mapLines[Wing][4],"赤弓桥",123,69);
                MapLabel(mapLines[Wing][6],"湖西草甸",-76,23);
                MapPins(sport);
            }else if(Full&&sport==Bike){
                var ride=new WestRide(day.World.land.West);
                MapRoute(sport,true);
                MapLabel(MapPoint(ride.At(0)),"雪鞍站",105,-64);
                MapLabel(MapPoint(ride.At(WestRide.Slab)),"石板坡",-48,-97);
                MapLabel(MapPoint(ride.At(WestRide.Creek)),"雪溪弯",-46,39);
                MapLabel(MapPoint(ride.At(2484)),"西坡谷底",-12,88);
                MapLabel(MapPoint(ride.At(ride.Length)),"西桥头",70,47);
                MapPins(sport);
            }else if(Full&&sport==Air){
                MapRoute(sport,true);
                var last=MapPoint(HeadwaterLine.Centre(HeadwaterLine.Fork));
                for(int j=1;j<=42;j++){
                    float d=Mathf.Lerp(HeadwaterLine.Fork,HeadwaterLine.Merge,j/42f);
                    var p=MapPoint(HeadwaterLine.Centre(d,true));
                    Stroke(last.x,last.y,p.x-last.x,p.y-last.y,5,Ice);
                    last=p;
                }
                MapLabel(MapPoint(AirTrack.Gates[1].Centre),"赤弓桥",81,-50);
                MapLabel(MapPoint(HeadwaterLine.Centre(HeadwaterLine.Join)),"冰川谷口",-105,15);
                MapLabel(MapPoint(HeadwaterLine.Centre((HeadwaterLine.Fork+HeadwaterLine.Merge)*.5f,true)),"侧脊高线",86,-65);
                MapLabel(MapPoint(HeadwaterLine.Centre(HeadwaterLine.Merge)),"双谷汇流",-79,-33);
                MapLabel(MapPoint(HeadwaterLine.Centre(HeadwaterLine.End)),"冰川源头",94,20);
                MapPins(sport);
            }else Overview();
            void Overview(){
            for(int i=0;i<5;i++)if(sport!=i)MapRoute(i,false);
            if(sport<5)MapRoute(sport,true);
            MapLabel(MapPoint(new Vector3(77,66,0)),"赤弓桥",58,69);
            MapLabel(MapPoint(new Vector3(24,55,287)),"三叠瀑",139,-138);
            MapLabel(MapPoint(new Vector3(-311,67,-67)),"白石村",-61,67);
            MapLabel(MapPoint(StoneLine.Gates[0].Centre),"双石门",65,-18);
            MapLabel(MapPoint(new Vector3(-558,248,652)),"雪鞍站",-78,-39);
            MapLabel(MapPoint(new Vector3(-54,0,-654)),"回青湖",-73,16);
            for(int i=0;i<5;i++)if(i!=sport)MapPins(i);
            if(sport<5)MapPins(sport);
            }
            float x=98,y=sh*.5f-355;
            Mark(x,76);
            Text("全 山 路 线",x,y-10,197,52,25,Faint);
            if(HasLongRoute(sport))Text(RouteHint,x+187,y-10,448,52,22,Ice);
            Dot(sw-123,104,47,Fade(Ink,.68f));
            Text("北",sw-160,63,74,48,22,Paper,TextAnchor.MiddleCenter,false,true);
            Stroke(sw-133,135,10,-20,3,Paper);Stroke(sw-113,135,-10,-20,3,Paper);
            Text("圆点出发    /    方块终点",sw-548,sh-119,425,56,21,Paper,TextAnchor.MiddleRight,false,true);
            for(int index=0;index<Routes.Length;index++){
                int id=Routes[index];
                float by=y+62+index*69+(index>=5?18:0);
                bool selected=sport==id;
                var ink=id<5?inks[id]:Faint;
                if(index==5)Block(x,by-12,513,1,Fade(Faint,.31f));
                if(selected){
                    Block(x-18,by,551,64,Fade(ink,.16f));
                    Block(x-18,by,6,64,ink);
                }
                Text((index+1).ToString("D2"),x+4,by,79,64,27,ink,TextAnchor.MiddleLeft,true);
                Text(Names[id],x+81,by,260,64,selected?34:29,selected?Bright:Faint);
                Text(Events[id],x+300,by,205,64,22,selected?ink:Faint,TextAnchor.MiddleRight);
            }
            float bottom=y+582;
            Text(RangeName,x,bottom,653,57,26,Bright);
            Text(sport>=PadLab?"练习  ·  不计时":IsTimed?"计时挑战"+(oldBest>0?"    "+Clock(oldBest):""):"自由体验",x,bottom+61,520,55,24,Ice);
            Button(x+289,bottom+54,244,NeedCenter?PadWait:phoneActive?"手机上点出发":"回车   出发");
            Text(NeedCenter?PadGuide:noticeLife>0?notice:phoneActive?"点上一项或下一项     点山图返回近景":"←  →   选择      1 – 5   直达      Tab   看近景",x,sh-148,722,47,22,Paper);
            Text(phoneActive?phone.Status+"     K   改用键盘":"空格   切模式      T   触控      M   体感",x,sh-97,719,47,21,Faint);
        }
    }
}
