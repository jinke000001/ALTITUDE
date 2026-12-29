using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Altitude
{
    public sealed partial class AltitudeGame
    {
        const int Rally=0, Ski=1, Bike=2, Air=3, Wing=4, PadLab=5, CarLab=6;
        static readonly int[] Routes={Rally,Ski,Bike,Air,Wing,CarLab,PadLab};
        static readonly string[] Names={"回声公路","雪碗回转","金松木道","逆流","穿石门","双轴练习","试车场"};
        static readonly string[] Events={"雨夜拉力","高山滑雪","山地车速降","峡谷轻型机","翼装飞行","校准","驾驶练习"};
        static readonly string[] Places={"东山口    —    白石村","北坡雪碗    —    雪鞍站","雪鞍站    —    西桥头","回青湖    —    冰川谷口","石门崖    —    湖西草甸","转向与俯仰","沿坡连续弯"};
        static readonly string[] Advice={
            "路牌数字是建议弯速。弯前减速，见到出口再加速。",
            "切内槽快速换刃，也可以走宽坡画大弧。",
            "弯前压低重心，坡顶松开，顺着下坡落地。",
            "走桥下的拱洞，或从桥上越过。瀑布前记得拉升。",
            "穿过双石门，向右越桥，开伞落进白圈。",
            "只转动一轴，试着让另一轴留在中线。",
            "看车尾下方的转向条，试试松手后能否回正。"
        };
        static readonly string[] Keys={
            "W  加速      S  刹车      A D  转向      入弯按住 Shift 约半秒拉手刹",
            "A D  换刃      W  收身      S  减速",
            "A D  转向      W  压车      S  刹车      ↑ ↓  调车头",
            "← →  倾转      ↓  拉升      ↑  俯冲      W S  油门      方向 + Shift  横滚",
            "← →  转向      ↑ ↓  俯仰      空格  开伞      S  刹车",
            "← →  转向      ↑ ↓  俯仰",
            "W  加速      S  刹车      A D  转向"
        };
        static readonly string[] Grip={
            "横握转向      左手刹车      右手加速",
            "左右换刃      前倾压刃      右手收身      左手减速",
            "左右转向      右手压车      左手刹车      前后调车头",
            "左右倾转      前后俯仰      右手加速",
            "左右转向      前后俯仰      右手开伞      左手刹车",
            "左右转向      前后俯仰",
            "横握转向      左手刹车      右手加速"
        };
        static readonly string[] Touch={
            "左手摇杆转向      右内刹车      右外油门",
            "左手摇杆换刃      上推压刃      右外收身",
            "左手摇杆转向      右外压车      松开起跳",
            "左手摇杆滚转      下拉抬头      上推俯冲",
            "左手摇杆转向      下拉抬头      过桥按开伞",
            "左手摇杆练习      下拉抬头      上推俯冲",
            "左手摇杆转向      右内刹车      右外油门"
        };
        int routeIndex;
        bool menuDemo,firstRace=true;
        int menuHops;
        bool switching;
        float priorA,priorB,priorExit;
        bool IsTimed=>playingForTime&&sport<PadLab;
        bool NewRecord=>IsTimed&&(oldBest<=0||ScoreTicks<Ticks(oldBest));
        // Course and handling revisions use separate local bests. A chassis
        // experiment must never overwrite an older run or its pursuit splits.
        int ScoreRules=>sport==Rally?8:sport==Air||sport==Bike&&Full?4:3;
        string ScoreID=>$"best.{ScoreRules}.{sport}"+(Full?".long":"")+(AlternateVehicle?"."+VehicleID:"");
        bool CanSave=>IsTimed&&!testProfile&&!log.Auto&&tape==null&&sport<PadLab;
        string SkillTip=>sport switch {
            Rally=>phone.Transport=="native"?"      双键同按约半秒拉手刹":"      按住手刹约半秒",
            Air=>phone.Transport=="native"?"      双键同按 0.2 秒横滚":"      点按横滚",
            _=>""
        };
        string Hint=>!phoneActive?Keys[sport]:(phone.Motion?Grip[sport]:Touch[sport])+SkillTip;
        bool NeedCenter=>phoneActive&&(!phone.Calibrated||phone.Lost||!phone.Connected);
        bool previewed;
        void LoadBest()
        {
            if(testProfile||log.Auto){oldBest=priorA=priorB=priorExit=0;return;}
            oldBest=PlayerPrefs.GetFloat(ScoreID,0);
            priorA=PlayerPrefs.GetFloat(ScoreID+".a",0);
            priorB=PlayerPrefs.GetFloat(ScoreID+".b",0);
            priorExit=PlayerPrefs.GetFloat(ScoreID+".exit",0);
        }
        bool SaveBest()
        {
            if(!CanSave||!NewRecord)return false;
            // Another finish may have updated the in-memory profile since GO.
            // Read all fields as one record before comparing the current run.
            LoadBest();
            if(!NewRecord)return false;
            PlayerPrefs.SetFloat(ScoreID,Score);
            PlayerPrefs.SetFloat(ScoreID+".a",splitA);
            PlayerPrefs.SetFloat(ScoreID+".b",splitB);
            PlayerPrefs.SetFloat(ScoreID+".exit",trap);
            StorePursuit();
            PlayerPrefs.Save();
            return PlayerPrefs.GetFloat(ScoreID,-1)==Score;
        }
        void LoadRoute(int id)
        {
            if(studio!=null&&sport==id&&Full==loadedFull&&AlternateVehicle==loadedVariant)return;
            if(id>=Ski&&id<=Wing)LoadSport(id);
            else if(id==CarLab)LoadRally(true);
            else if(id==PadLab){
                LoadRally(true); sport=PadLab;
            }
            else LoadRally(false);
            lastUpdate=0;
        }
        void Select(int delta=0)
        {
            routeIndex=(routeIndex+delta+Routes.Length)%Routes.Length;
            int id=Routes[routeIndex];
            double startLoad=Time.realtimeSinceStartupAsDouble;
            car.Reset();tick=0;
            showCode=false;
            elapsed=noticeLife=0;
            bool recovered=false;
            try{
                LoadRoute(id);
                course?.Reset(false);
            }catch(System.Exception failure) when(!log.Auto&&id!=CarLab){
                log.Event("selectionFailed",$"sport={id} type={failure.GetType().Name}");
                Debug.LogException(failure);
                routeIndex=System.Array.IndexOf(Routes,CarLab);
                id=CarLab;
                LoadRally(true);
                lastUpdate=0;recovered=true;
            }
            hitCount=resets=0;
            Change(ScreenState.Menu);
            LoadBest();
            if(recovered)Alert("路线加载失败，已切回试车场",4);
            previewed=false;
            snap=true;
            log.Event("select",id+" "+(IsTimed?"timed":"free"));
            log.Event("loaded",$"sport={sport} ms={(Time.realtimeSinceStartupAsDouble-startLoad)*1000:F2}");
        }
        void BeginSelected()
        {
            if(NeedCenter){Alert(phone.Connected?"请先点「松手回正」":"请先重新连接手机");return;}
            if(!log.Auto&&!testProfile&&sport<PadLab){
                PlayerPrefs.SetInt("timing",playingForTime?1:0);
                PlayerPrefs.SetInt("sport",sport);
                if(HasLongRoute(sport))PlayerPrefs.SetInt("long."+sport,Full?1:0);
                PlayerPrefs.Save();
            }
            Restart(sport!=PadLab);
        }
        void ToggleMode()
        {
            if(sport>=PadLab)return;
            playingForTime=!playingForTime;
            log.Event("mode",playingForTime?"timed":"free");
        }
        void AcceptInput(string action)
        {
            if(showCode)return;
            if(action=="menu"){
                atlasOpen=state!=ScreenState.Menu||!atlasOpen;
                Select();log.Event("atlas",atlasOpen?"open":"closed");return;
            }
            if(action=="next"&&state==ScreenState.Result&&sport==Ski){
                atlasOpen=false;Select(1);Alert("雪鞍站    接上金松木道",2.2f);return;
            }
            if(action=="calibrate"){Alert(phone.Calibrated?"已回正":"请松开手指后回正",1.1f);return;}
            if(state==ScreenState.Menu){
                if(action=="next")Select(1);
                else if(action=="prev")Select(-1);
                else if(action=="mode")ToggleMode();
                else if(action=="length")ToggleLength();
                else if(action=="vehicle")ToggleVehicle();
                else if(action=="ok")BeginSelected();
                return;
            }
            if(action=="pause"){
                if(state==ScreenState.Pause)Resume();else Pause();return;
            }
            if(action=="ok"&&(state==ScreenState.Pause||state==ScreenState.Lost)){Resume();return;}
            if(NeedCenter||(state==ScreenState.Lost&&action!="retry")){Alert(phone.Connected?"请先点「松手回正」":"请重连，或按 K 改用键盘");return;}
            if(action=="retry"||(action=="ok"&&state==ScreenState.Result)){Restart(sport!=PadLab,true);return;}
            if(action=="reset"&&state==ScreenState.Play)ResetCar();
        }
        void Preview()
        {
            // Remain in the actual course. Dolly laterally to leave the driver on the right of the menu.
            if(sport!=Rally)return;
            float t=clockInState;
            float turn=2.52f+Mathf.Sin(t*.29f)*.6f;
            Vector3 p=path.Point(0);
            Quaternion q=path.Rotation(0);
            Vector3 eye=p+q*new Vector3(-turn,1.36f+Mathf.Sin(t*.29f)*.085f,-6.65f);
            var aim=p+q*new Vector3(-1.75f,1.35f,1.35f);
            chase.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(aim-eye));
            chase.fieldOfView=41.1f;
            if(!previewed){
                previewed=true;
                log.Event("preview",Names[sport]);
            }
        }
        // Exercises the same route change and cleanup as a menu key press.
        // It only runs in an explicitly selected offline QA profile.
        void CheckSwitch()
        {
            if(log.Command=="relay"){
                if(sport==Ski&&state==ScreenState.Result&&clockInState>1.9f){
                    AcceptInput("next");log.Run++;
                }
                else if(sport==Bike&&state==ScreenState.Menu&&clockInState>2.6f)AcceptInput("ok");
                return;
            }
            if(clockInState<(menuHops==0?2.09f:1.06f))return;
            if(++menuHops>=Routes.Length*log.Loops){
                log.Event("switch-end",$"previews={menuHops}");enabled=false;Application.Quit();return;
            }
            AcceptInput("next");
        }
        void StartRoute()
        {
            silent=RunEvidence.Arg("-altSilent")=="1";
            ReadLength();
            switching=log.Command=="switch"||log.Command=="map";
            atlasOpen=log.Command=="map";
            menuDemo=log.Command=="ui"||switching;
            playingForTime=log.Auto ? RunEvidence.Arg("-altFree")!="1" : testProfile||PlayerPrefs.GetInt("timing",1)!=0;
            if(provingBuild||log.Command=="lab"||RunEvidence.Arg("-altCourse")=="lab"){
                routeIndex=System.Array.IndexOf(Routes,CarLab);
                LoadRally(true);Restart(log.Auto);
            }else if(!log.Auto||menuDemo){
                routeIndex=Mathf.Max(0,System.Array.IndexOf(Routes,menuDemo||testProfile?Rally:PlayerPrefs.GetInt("sport",0)));
                if(menuDemo&&RunEvidence.Arg("-altVehicle")=="falcon")routeIndex=System.Array.IndexOf(Routes,Air);
                Select();
                if(menuDemo)PreviewVehicleTrial();
            }else{
                int id=log.Command switch {
                    "rally"=>Rally,"east"=>Rally,"ski"=>Ski,"north"=>Ski,"relay"=>Ski,"bike"=>Bike,"west"=>Bike,"plane"=>Air,"river"=>Air,"wing"=>Wing,"ridge"=>Wing,"plane-tour"=>Air,"bike-tour"=>Bike,
                    _=>throw new System.ArgumentException("Unknown course '"+log.Command+"'")};
                routeIndex=System.Array.IndexOf(Routes,id);
                if(log.Command=="relay")switching=true;
                LoadRoute(id);
                PreviewVehicleTrial();
                Restart();
            }
            lastUpdate=0;
        }
    }
}
