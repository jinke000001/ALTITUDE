using System;
using UnityEngine;
using static Altitude.Geometry;

namespace Altitude
{
    public sealed partial class AltitudeGame
    {
        Font face,display;
        GUIStyle label;
        float sw,sh,scale;
        static readonly Color Ink=C(0x0B2025),Paper=C(0xFFF7E3),Flame=C(0xFF602D),Ice=C(0x98DCD3);
        void InitFonts()
        {
            face=Font.CreateDynamicFontFromOSFont(new[]{"PingFang SC","Hiragino Sans GB","Arial Unicode MS","Helvetica Neue"},40);
            display=Font.CreateDynamicFontFromOSFont(new[]{"DIN Condensed","DIN Alternate","Helvetica Neue"},54);
        }
        static int Cs(float t)=>(Ticks(t)*5+3)/6;
        static string Clock(float t)=>Stamp(Cs(t));
        static string Stamp(int n)=>$"{n/6000:00}:{(n/100)%60:00}.{n%100:00}";
        static Color Fade(Color c,float a){c.a=a;return c;}
        static void Block(float x,float y,float w,float h,Color c)
        {
            var prior=GUI.color; GUI.color=c.linear; GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture); GUI.color=prior;
        }
        void Text(string t,float x,float y,float w,float h,int size,Color color,TextAnchor align=TextAnchor.MiddleLeft,bool nums=false,bool shadow=false)
        {
            if(label==null)label=new GUIStyle(GUI.skin.label){padding=new RectOffset(),wordWrap=false,richText=false};
            label.font=nums?display:face;
            label.fontSize=size;label.alignment=align;label.fontStyle=size>=40&&!nums?FontStyle.Bold:FontStyle.Normal;
            if(shadow){
                label.normal.textColor=new Color(0,0,0,.76f);
                GUI.Label(new Rect(x+1,y+2,w,h),t,label);
            }
            label.normal.textColor=color;
            GUI.Label(new Rect(x,y,w,h),t,label);
        }
        void Center(string txt,float y,int size,Color color,bool num=false)
        {
            Text(txt,0,y-45,sw,90,size,color,TextAnchor.MiddleCenter,num,true);
        }
        void Pair()
        {
            Block(0,0,sw,sh,Fade(Ink,.91f));
            Center(phone.Motion?"折云山手柄   /   体感":"iPhone 相机   /   触控",sh*.5f-379,36,Paper);
            Center(phone.Motion?"用折云山手柄 App 扫码。没安装，请按 T，再用系统相机扫新码。":"用 iPhone 系统相机扫码，网页只支持触控。想用体感请按 M。",sh*.5f-309,22,Ice);
            var qr=phone.QR;
            if(qr){
                float side=Mathf.Floor(390*scale/qr.width)*qr.width/scale;
                float x=Mathf.Round((sw-side)*scale*.5f)/scale,y=Mathf.Round(((sh-side)*.5f-38)*scale)/scale;
                Block(x-13,y-13,side+26,side+26,Color.white);
                GUI.DrawTexture(new Rect(x,y,side,side),qr);
            }
            Center(phone.Status,sh*.5f+211,27,Paper);
            string expiry=qr?"    ·    "+Math.Ceiling(phone.SecondsToExpiry).ToString("0")+" 秒内有效":"";
            Center("两台设备连接同一可信 Wi-Fi"+expiry,sh*.5f+257,21,Paper);
            Center("K  返回键盘     ·     T  生成触控码     ·     M  生成体感码",sh*.5f+308,21,Ice);
            Center(phone.Motion?"若相机只显示文字，请返回，勿搜索或分享。":"网页连接未加密。遇到安全警告，请返回并改用 M 或 K。",sh*.5f+353,20,Paper);
        }
        void Hud()
        {
            if(sport==PadLab){AxesCard();return;}
            if(course!=null){
                if(IsTimed||course.Hint!=null)Backlight(57,28,776,393,.62f);
                if(course.Hint!=null&&sport==Ski)Backlight(163,108,888,234,.68f);
                Backlight(sw-66,sh-22,575,280,.64f);
                if(noticeLife>0)Backlight(sw*.5f,104,1090,219,sport==Ski?.73f:.52f);
            }
            if(sport==Rally&&Full)Backlight(67,52,1290,588,.68f);
            if(course is Wingsuit suit){
                suit.PullHint=!phoneActive?"按住空格开伞":phone.Motion?"按住右手开伞":"按住右外开伞";
                suit.FlareHint=!phoneActive?"按 S 拉平":phone.Motion?"左手轻刹拉平":"右内减速拉平";
            }
            if(course is RidgeWingsuit ridge){
                ridge.PullHint=!phoneActive?"按住空格开伞":phone.Motion?"按住右手开伞":"按住右外开伞";
                ridge.FlareHint=!phoneActive?"按 S 拉平":phone.Motion?"左手轻刹拉平":"右内减速拉平";
            }
            if(course is AeroSport air)FlyHud(air);
            SkillHud();
            if(IsTimed){
                Block(38,32,5,31,Flame);Text(Clock(Score),56,19,255,60,34,Color.white,TextAnchor.MiddleLeft,true,true);
                PaceLine();
            }
            string sp=sport==Air?$"{Mathf.RoundToInt(Velocity*1.94384f):000} kt":$"{Mathf.RoundToInt(Velocity*3.6f):000} km/h";
            Block(sw-211,sh-66,5,32,Flame);Text(sp,sw-193,sh-80,172,60,34,Color.white,TextAnchor.MiddleLeft,true,true);
            if(sport==6||diagnostics){
                Block(sw*.5f-142,sh-73,284,8,Fade(Ink,.78f));
                Block(sw*.5f-1,sh-79,2,20,Color.white);
                Block(sw*.5f+Applied*134-5,sh-79,10,20,Flame);
                Block(sw*.5f-141,sh-53,122*axes.Brake,5,Flame);Block(sw*.5f+18,sh-53,122*axes.Gas,5,Ice);
                if(sport==CarLab&&car.Speed<.2f&&elapsed<20&&!phoneActive&&!requireNeutral)
                    Center("W 加速    S 刹车    A / D 转向    R 重试    T 手机触控    M 手机体感",sh-128,24,Paper);
            }
            if(sport==Rally&&elapsed<4.2f&&car.Speed<.45f&&!log.Auto&&!requireNeutral&&!phone.WaitingForCenter)
                Center(Hint,sh-(diagnostics?127:97),24,Paper);
            if(sport==Rally&&Full)RallyNotes();
            if(sport==Rally&&!Full&&EchoMetres>=1190&&EchoMetres<1432){
                bool prepare=EchoMetres<1323;
                Block(37,94,5,42,prepare?Flame:Ice);
                Text(prepare?"左弯收紧    50 km/h":"接右回头弯    55 km/h",55,82,427,63,27,Bright,TextAnchor.MiddleLeft,false,true);
            }
            if(sport==Rally&&EchoMetres>=1432&&EchoMetres<1466)
                Text("出弯加速",53,82,287,65,28,Ice,TextAnchor.MiddleLeft,false,true);
            if(course!=null&&!course.Tour&&course.Hint is string cue){
                Block(38,94,5,30,Ice);
                Text(cue,56,78,640,62,25,Bright,TextAnchor.MiddleLeft,false,true);
            }
            if(phone.WaitingForCenter||requireNeutral)Center("松开按键并回正",sh-117,24,Ice);
            if(noticeLife>0)Center(notice,110,26,Paper);
        }
        void RallyNotes()
        {
            float left=CourseEnd-car.S;
            Backlight(sw-90,45,688,256,.52f);
            Text(left>990?$"余下    {left*.001f:F1} km":$"余下    {Mathf.Max(0,left):F0} m",
                sw-385,18,341,60,23,Paper,TextAnchor.MiddleRight,false,true);
            Block(sw-295,75,250,3,Fade(Ink,.82f));
            Block(sw-295,75,250*car.S/CourseEnd,3,Ice);
            if(EchoMetres>=1432)return;
            if(!EastSigns.Read(car.S,out var turn))return;
            bool slow=turn.Brake(car.S,car.Speed);
            Color accent=slow?C(0xFF9862):Ice;
            string Note(EastSigns.Sign n)=>(n.Direction>0?"右":"左")+(n.Hairpin?"回头弯":n.Tightens?"弯收紧":"弯");
            string lead=turn.Metres(car.S)>0?turn.Metres(car.S)+" m":"弯中";
            Block(38,95,5,65,accent);
            Text(Note(turn)+"    "+turn.Kph+" km/h",55,80,400,57,29,Bright,TextAnchor.MiddleLeft,false,true);
            Text(slow?lead+"     减速":lead,55,123,396,51,24,accent,TextAnchor.MiddleLeft,false,true);
            if(EastSigns.Read(car.S,out var next,1))
                Text("接    "+Note(next)+"    "+next.Kph+" km/h",55,169,449,50,22,Paper,TextAnchor.MiddleLeft,false,true);
        }
        void OnGUI()
        {
            if(Event.current.type!=EventType.Repaint||studio==null)return;
            var previous=GUI.matrix;
            scale=Mathf.Min(Screen.width/1920f,Screen.height/1080f);
            if(scale<.01f)return;
            sw=Screen.width/scale;sh=Screen.height/scale;
            GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
            if(showCode){Pair();GUI.matrix=previous;return;}
            if(state==ScreenState.Play) Hud();
            else if(state==ScreenState.Menu){if(showingMap)AtlasCard();else EnterMenu();}
            else if(state==ScreenState.Countdown){
                Backlight(sw*.5f,sh*.34f+42,551,485,course!=null||Full?.59f:.29f);
                Backlight(sw*.5f,sh-52,1440,308,course!=null?.61f:.34f);
                Center(Mathf.CeilToInt(3-clockInState).ToString(),sh*.34f,122,Paper,true);
                Center(ResultName,sh*.34f+105,27,Paper);
                Center(requireNeutral||phone.WaitingForCenter?"松开按键并回正":Hint,sh-82,23,Paper);
            }
            else if(state==ScreenState.Result)ResultCard();
            else PauseCard();
            GUI.matrix=previous;
        }
    }
}
