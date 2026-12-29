using System;
using UnityEngine;
using static Altitude.Geometry;

namespace Altitude
{
    public sealed partial class AltitudeGame
    {
        Texture2D shade,halo;
        static readonly Color Bright=C(0xF9F8F4),Faint=C(0xC8D4E2),Night=C(0x07111D),Warm=C(0xFF6036);
        static string Delta(float now,float then)
        {
            int gap=Ticks(now)-Ticks(then);
            if(gap==0)return "持平";
            float delta=gap/120f;
            return (gap>0?"+":"")+delta.ToString(Math.Abs(gap)==1?"0.000":"0.00")+" 秒";
        }
        void Sector(string title,float secs,float other)
        {
            log.Event("split",$"n={(splitB>0?2:1)} tick={tick} time={elapsed:F4} score={Score:F4}{RunCounts}");
            if(IsTimed)Alert(title+"     "+Clock(secs)+(other>0?"      "+Delta(secs,other):""),2.05f);
            else Alert(title);
        }
        void Shade(bool atlas=false)
        {
            if(shade==null){
                shade=new Texture2D(256,1,TextureFormat.RGBA32,false,true){wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.DontSave};
                for(int i=0;i<256;i++){
                    float x=i/255f;
                    float value=.963f-.963f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.287f,.596f,x));
                    value-=.064f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.364f,x));
                    shade.SetPixel(i,0,new Color(.0014f,.004f,.0091f,Mathf.Clamp01(value)));
                }
                shade.Apply(false,true);
            }
            var saved=GUI.color; GUI.color=Color.white;
            GUI.DrawTexture(new Rect(0,0,atlas?sw*.94f:sw,sh),shade);
            GUI.color=saved;
        }
        // Local edge falloff behind small HUD lettering on snow and bright sky.
        void Backlight(float x,float y,float w,float h,float alpha)
        {
            if(!halo){
                const int size=96;
                halo=new Texture2D(size,size,TextureFormat.RGBA32,false,true){
                    wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.DontSave};
                for(int i=0;i<size;i++)for(int j=0;j<size;j++){
                    float tx=i*2f/(size-1)-1,ty=j*2f/(size-1)-1;
                    float d=Mathf.Sqrt(tx*tx+ty*ty);
                    float a=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.16f,.98f,d));
                    halo.SetPixel(i,j,new Color(.001f,.006f,.018f,a));
                }
                halo.Apply(false,true);
            }
            var previous=GUI.color;
            GUI.color=Fade(Color.white,alpha);
            GUI.DrawTexture(new Rect(x-w*.5f,y-h*.5f,w,h),halo);
            GUI.color=previous;
        }
        void Stroke(float x,float y,float dx,float dy,float width,Color color)
        {
            var m=GUI.matrix;
            // Build the stroke in design coordinates, then apply the HUD scale.
            // Rotating around an unscaled screen pivot splits the menu mark on Retina.
            GUI.matrix=m*Matrix4x4.TRS(new Vector3(x,y,0),
                Quaternion.Euler(0,0,Mathf.Atan2(dy,dx)*Mathf.Rad2Deg),Vector3.one);
            Block(0,-width*.5f,Mathf.Sqrt(dx*dx+dy*dy),width,color);
            GUI.matrix=m;
        }
        void Mark(float x,float y)
        {
            Stroke(x,y+31,19,-34,6,Paper);
            Stroke(x+19,y-3,19,34,6,Paper);
            Stroke(x+23,y+31,21,-33,6,Flame);
            Stroke(x+42,y-3,19,34,6,Flame);
            Text("A L T I T U D E",x+83,y-15,285,58,33,Bright,TextAnchor.MiddleLeft,true);
            Block(x+350,y+2,1,26,Fade(Faint,.56f));
            Text("折 云 山",x+379,y-13,213,55,25,Bright);
        }
        void Button(float x,float y,float w,string t)
        {
            Block(x,y,w,70,Flame);
            Text(t,x+26,y,w-66,70,25,Color.white);
            float xx=x+w-32;
            Stroke(xx-12,y+25,11,10,2.7f,Color.white);
            Stroke(xx-12,y+45,11,-10,2.7f,Color.white);
        }
        // Lost stays latched until a fresh center. It can be true after
        // transport recovery, so use Connected to decide which step is next.
        string PadWait=>phone.Connected?"请先回正":"等待重连";
        string PadGuide=>!phone.Connected
            ? "回到原手柄等待重连。若已失效，按 "+(phone.Transport=="web"?"T":"M")+" 重新配对。"
            : phone.Motion?"横握手机，松开踏板，点「松手回正」。":"松开手指，点「松手回正」。";
        void EnterMenu()
        {
            Shade();
            float x=98,y=sh*.5f-256;
            Mark(x,76);
            string connect=phoneActive?phone.Status+"    ·    K  键盘":"T  扫码触控     /     M  iPhone 体感";
            Block(sw-97,78,6,24,phoneActive?Ice:Flame);
            Text(connect,sw-780,63,656,54,23,Bright,TextAnchor.MiddleRight,false,true);
            string no=(routeIndex+1).ToString("D2");
            Text(no,x,y,74,51,40,Bright,TextAnchor.MiddleLeft,true);
            Block(x+67,y+24,49,2,Flame);
            Text(Events[sport],x+137,y+1,247,50,26,Paper);
            if(HasLongRoute(sport)){
                Block(x+303,y+12,1,27,Fade(Faint,.53f));
                Text(RouteHint,x+333,y+1,533,50,22,Ice,TextAnchor.MiddleLeft,false,true);
            }
            Text(Names[sport],x-7,y+55,902,143,97,Bright);
            Text(RangeName,x+1,y+190,790,57,30,Faint);
            string instruction=sport==Ski&&IsTimed?$"穿过两面红旗，内槽更快。每漏一门加 {Skiing.Extra:0.0} 秒。":Advice[sport]+(sport==Rally&&IsTimed?"    碰撞加 1 秒":"");
            if(sport==Ski&&Full)instruction="分岔处选一组同色旗门穿过。"+(IsTimed?$"漏门加 {Skiing.Extra:0.0} 秒。":"蓝线弯缓，红线有跳台。");
            if(sport==Wing&&Full)instruction="走石门外侧，过第二标开伞。左绕东岸，右走西岸。";
            if(sport==Bike&&Full)instruction="三处分岔，转动车把选线。坡顶松开，顺坡落地。";
            if(sport==Air&&IsTimed)instruction="过桥后抬头爬升。偏出航标中心，每次加 1.5 秒。";
            Text(instruction,x+1,y+265,850,50,24,Bright);
            if(sport<PadLab){
                float ey=y+353;
                Block(x,ey,539,1,Fade(Faint,.29f));
                Text(IsTimed?"计时挑战":"自由体验",x,ey+12,178,48,24,Ice);
                Text(phoneActive?"点计时 / 自由":"空格切换",x+165,ey+12,218,48,20,Faint);
                if(IsTimed&&oldBest>0)Text("最佳    "+Clock(oldBest),x+300,ey+12,238,48,22,Paper,TextAnchor.MiddleRight);
                Block(x,ey+71,539,1,Fade(Faint,.29f));
            }
            if(sport==Rally||sport==Air){
                Text(VehicleLabel,x,y+425,340,53,22,Paper);
                string key=phoneActive&&phone.Transport=="web"?"手机点":"V   ";
                Text(key+(sport==Rally?"换车":"换机"),x+308,y+425,230,53,21,Ice,TextAnchor.MiddleRight,false,true);
            }
            string ok=NeedCenter?PadWait:phoneActive?"手机上点出发":"回车    出发";
            Button(x,y+486,303,ok);
            if(NeedCenter||noticeLife>0)Text(NeedCenter?PadGuide:notice,x+326,y+488,705,68,22,Ice,TextAnchor.MiddleLeft,false,true);
            float by=sh-136;
            Text(phoneActive?"点上一项或下一项":"←   →    选择路线",x,by-8,294,55,23,Bright);
            for(int i=0;i<Routes.Length;i++){
                bool sel=i==routeIndex;
                Block(x+239+i*53,by+18,42,sel?5:2,sel?Flame:Fade(Faint,.47f));
            }
            Text(Hint,x,by+47,983,47,21,Faint);
            if(!phoneActive)Text("Tab   山图      1 – 5   直达",x+620,by-8,490,55,22,Paper,TextAnchor.MiddleLeft,false,true);
        }
        void PauseCard()
        {
            float x=98;
            Shade();Mark(x,76);
            bool lost=state==ScreenState.Lost;
            string title=NeedCenter?(phone.Connected?"等待回正":"连接中断"):lost?"可以继续":"已暂停";
            float y=sh*.5f-202;
            Text(ResultName+(sport!=PadLab?"     /     "+Clock(Score):""),x,y,761,56,27,Faint);
            Text(title,x-4,y+51,850,120,79,Bright);
            string desc=windowBlocked?"点一下游戏窗口，回到前台后再继续。":NeedCenter?PadGuide:lost?"已回正，点「继续」返回游戏。":Hint;
            Text(desc,x,y+174,896,60,25,Faint);
            Button(x,y+276,326,NeedCenter?PadWait:phoneActive?"手机上点继续":"回车    继续");
            if(phoneActive||noticeLife>0)Text(phoneActive?phone.Status:notice,x+356,y+277,681,65,23,Ice,TextAnchor.MiddleLeft,false,true);
            Text(phoneActive?(NeedCenter?"K  改用键盘":"手机点重试或山图      K  改用键盘"):"R  重试       Tab  选路线       T  触控       M  体感",x,y+375,810,64,24,Bright);
        }
        void ResultCard()
        {
            float x=98,y=sh*.5f-318;
            Shade();Mark(x,76);
            Text(ResultName+"    /    "+(IsTimed?"计时挑战":"自由体验"),x,y,691,64,26,Bright);
            if(IsTimed){
                Text(Clock(Score),x-4,y+54,656,135,92,Bright,TextAnchor.MiddleLeft,true);
                string tag=oldBest==0?"首次完赛":ScoreTicks==Ticks(oldBest)?"追平最佳":NewRecord?"刷新最佳     "+Delta(Score,oldBest):"距最佳     "+Delta(Score,oldBest);
                Text(tag,x+2,y+185,623,49,24,NewRecord?Ice:Faint);
                if(Penalty>0)Text("用时 "+Clock(elapsed)+"    罚时 +"+Penalty.ToString("0.#")+" 秒",x+255,y+185,384,49,22,Warm,TextAnchor.MiddleRight);
            }else{
                Text("抵达终点",x-4,y+63,676,119,76,Bright);
                Text(sport==CarLab?"试车场不计成绩":"自由体验不计成绩",x+2,y+185,623,49,24,Ice);
            }
            float ry=y+263;
            void Row(string title,string value,string diff="",bool good=true){
                Block(x,ry,638,1,Fade(Faint,.22f));
                Text(title,x,ry+2,212,61,24,Faint);
                Text(value,x+170,ry+2,222,61,27,Bright,TextAnchor.MiddleRight);
                Text(diff,x+396,ry+2,240,61,22,good?Ice:Warm,TextAnchor.MiddleRight);
                ry+=63;
            }
            if((sport==Rally||course!=null)&&IsTimed&&splitA>0&&splitB>=splitA){
                float a=splitA,b=splitB-splitA,c=Score-splitB;
                Row(course?.SplitName(1)??(Full?"东山口":"望桥台"),Clock(a),priorA>0?Delta(a,priorA):"",a<priorA);
                Row(course?.SplitName(2)??"回声壁",Stamp(Cs(splitB)-Cs(splitA)),priorB>0?Delta(b,priorB-priorA):"",b<priorB-priorA);
                Row(course?.FinalSection??"赤弓桥",Stamp(Cs(Score)-Cs(splitB)),priorB>0?Delta(c,oldBest-priorB):"",c<oldBest-priorB);
            }
            if(sport==Rally)Row("上桥速度",trap.ToString("0.0")+" km/h",IsTimed&&priorExit>0?(trap-priorExit).ToString("+0.0;-0.0;0.0")+" km/h":"",trap>=priorExit);
            if(course is Wingsuit suit)Row("精准穿越",(3-suit.Misses)+" / 3",suit.Misses==0?"全中":"外侧 "+suit.Misses+" 次",suit.Misses==0);
            if(course is RidgeWingsuit ridge)Row("精准穿越",ridge.Route.Core+" / "+ridge.Route.Marks.Length,ridge.Route.West?"西岸近线":"东岸大弧",ridge.Misses==0);
            if(course is Scout scout)Row("精准穿越",(scout.GateCount-scout.Misses)+" / "+scout.GateCount,scout.Misses==0?"全中":"偏出 "+scout.Misses+" 次",scout.Misses==0);
            if(course!=null){
                bool rising=course.LowerMetricBetter?trap<priorExit:trap>=priorExit;
                Row(course is Skiing skier?$"通过 {skier.Passed} 门":course.MetricTitle,sport==Ski?$"内槽 {trap:0}{course.MetricUnit}":course.MetricText,IsTimed&&priorExit>0?(trap-priorExit).ToString(sport==Ski?"+0;-0;0":"+0.0;-0.0;0.0")+(sport==Ski?" 门":course.MetricUnit):"",rising);
            }
            if(sport==Rally&&drift.Score>0)
                Row("漂移得分",drift.Score+" 分",$"最远 {drift.Longest:0} m"+(drift.BestChain>1?"    ×"+drift.BestChain:""));
            if(course is Scout flyer&&flyer.Rolls>0)
                Row("横滚",flyer.Rolls+" 次","穿心 "+flyer.Linked+" 次",flyer.Linked>0);
            Row("碰撞与复位",hitCount+" 次碰撞",resets+" 次复位",resets==0);
            if(NeedCenter){
                Text(PadGuide,x,ry+43,934,60,23,Bright);
                Text(phone.Status+"      K  改用键盘",x,ry+105,859,52,21,Faint);return;
            }
            Button(x,ry+45,305,phoneActive?"手机再来一次":"回车    再来一次");
            Text(phoneActive?"手机返回山图":"Tab   山图",x+332,ry+46,220,67,24,Bright,TextAnchor.MiddleLeft,false,true);
            if(sport==Ski)Text(phoneActive?"手机接力骑行":"→   接力骑行",x+510,ry+46,338,67,24,Ice,TextAnchor.MiddleLeft,false,true);
        }
        void AxesCard()
        {
            Block(0,0,sw,sh,Fade(Night,.84f));
            Center("双轴练习",sh*.5f-370,43,Paper);
            float x=sw*.5f,y=sh*.5f-42;
            Block(x-237,y-237,474,474,Fade(Ink,.73f));
            for(int i=-2;i<=2;i++){
                float v=i*111;
                Block(x+v-1,y-222,2,444,Fade(Faint,i==0?.73f:.18f));
                Block(x-222,y+v-1,444,2,Fade(Faint,i==0?.73f:.18f));
            }
            Block(x-11,y-11,22,22,Fade(Ice,.35f));
            Block(x+axes.Turn*221-8,y+axes.Pitch*221-8,16,16,Flame);
            Center("转向   "+axes.Turn.ToString("+0.00;-0.00;0.00")+"          俯仰   "+axes.Pitch.ToString("+0.00;-0.00;0.00"),y+288,27,Paper);
            Center(NeedCenter?"请回正":phoneActive?"点暂停，再点山图换项":"方向键测试      Tab  选路线      M  手机体感",y+368,22,Faint);
        }
    }
}
