using System;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static Altitude.Geometry;

namespace Altitude
{
    [DefaultExecutionOrder(-20)]
    public sealed partial class AltitudeGame : MonoBehaviour
    {
        public Camera chase;
        public Transform testSign;
        public bool provingBuild=true;
        public const float Dt=1f/120;
        public enum ScreenState { Menu, Countdown, Play, Pause, Result, Lost }
        static readonly string[] Phases={"menu","countdown","play","pause","result","lost"};
        ScreenState state;
        RunEvidence log;
        WindowStats window;
        bool gotPipeline,clearAxes,transition,windowBlocked;
        InputTape tape;
        MenuEdges navigation;
        bool atlasOpen;
        int latestPadStatus;
        bool testProfile;
        PhoneLink phone;
        Studio studio;
        Highlands valley;
        CarModel shell;
        HillAudio sound;
        PadEvidence pad;
        double lastUpdate,lastPose,weatherClock,weatherStamp;
        bool freezeEngine,legacyPose;
        ChaseEvidence views;
        bool silent,trapTaken;
        float Penalty=>!IsTimed?0:sport==Rally?hitCount:course is Skiing race?race.Misses*Skiing.Extra:course is AeroSport air?air.Penalty+resets*2:0;
        string RunCounts=>course is Skiing race?race.Counts:course is AeroSport air?air.Counts:"";
        // Rank integer 120 Hz steps. Equal results with different numbers of
        // penalties must tie even when floats round differently.
        int ScoreTicks=>tick+Ticks(Penalty);
        static int Ticks(float seconds)=>Mathf.RoundToInt(seconds*120);
        float Score=>ScoreTicks/120f;
        IRoadLine path;
        Transform vehicle,body;
        RearCamera rear;
        RallyCar car=new RallyCar();
        DriveProbe exercise;
        Discipline course;
        float Metres=>course?.Distance??car.S;
        float Velocity=>course?.Speed??car.Speed;
        float Applied=>course?.Applied??car.AppliedSteer;
        int sport=6,tick,resets,hitCount,inspectSeconds;
        float elapsed,clockInState,accumulator,noticeLife,trap,splitA,splitB,oldBest;
        bool snap=true,phoneActive,requireNeutral,pausedStart,playingForTime=true,diagnostics,showCode,wasConnected;
        Axes axes;
        string notice="", source="keys";
        float lastImpact;
        string Phase=>Phases[(int)state];
        float CourseEnd=>sport==6?660:Full?EastRoute.Length:EchoRoute.Length;
        void Awake()
        {
            Application.runInBackground=true;
            var hz=Screen.currentResolution.refreshRateRatio.value;
            string pace=RunEvidence.Arg("-altPace",Math.Abs(hz-120)<2?"swap2":Math.Abs(hz-60)<2?"swap1":"software");
            int interval=pace=="swap2"?2:pace=="swap1"?1:0;
            QualitySettings.vSyncCount=interval;
            Application.targetFrameRate=interval>0?-1:60;
            QualitySettings.maxQueuedFrames=1;
            testProfile=RunEvidence.Arg("-altGuest")=="1";
            log=new RunEvidence();window=new WindowStats(log);
            diagnostics=testProfile&&!log.Auto&&RunEvidence.Arg("-altRecord")=="1";
            if(diagnostics)log.Event("steering-bar","active");
            log.Event("pace",pace+" / sync="+QualitySettings.vSyncCount+" / target="+Application.targetFrameRate);
            if(log.Quality=="scaled"){
                var scaled=Resources.Load<UniversalRenderPipelineAsset>("Display/SummitScaled");
                if(!scaled)throw new InvalidOperationException("Missing scaled URP");
                QualitySettings.renderPipeline=scaled;
            }
            InitCaptures();
            phone=new PhoneLink();pad=new PadEvidence(log);
            InitFonts();
            if(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset asset){
                log.Event("pipeline",asset.name+" / "+asset.renderScale+" / "+asset.msaaSampleCount);
            }
            Debug.Log($"ALTITUDE {Application.version} screen={Screen.width}x{Screen.height} marker={testSign.position} lab={provingBuild}");
            try{
                views=ChaseEvidence.Begin(log);
                freezeEngine=views!=null&&RunEvidence.Arg("-altStall")=="1";
                legacyPose=views!=null&&RunEvidence.Arg("-altOldClock")=="1";
                if(views!=null)log.Event("pose-clock",$"legacy={legacyPose} simulated_stall={freezeEngine}");
                tape=InputTape.Read(log);log.Replay=tape;
                PrepareStages();StartRoute();PrepareFilm();
                if(!log.Auto)navigation=new MenuEdges(()=>state==ScreenState.Menu&&!showCode);
            }catch(Exception e){
                enabled=false;
                log.Event("launchFailed",e.GetType().Name);
                Debug.LogException(e);
                if(log.Auto)Application.Quit(2);
            }
        }
        void Change(ScreenState next)
        {
            state=next;clockInState=0;transition=true;
            if(next!=ScreenState.Menu){atlasOpen=false;navigation?.Clear();}
            if(next==ScreenState.Countdown||next==ScreenState.Play)
                source=tape!=null?"replay":log.Auto?(course?.Tour==true?"tour":"pilot"):phoneActive?(phone.Motion?"motion":"touch"):"keys";
            window.Active(next==ScreenState.Play||next==ScreenState.Countdown);
            phone.SetState(Phase,sport,Full);
            if(next!=ScreenState.Play)log.Checkpoint();
            log.Event("phase",Phase+" "+sport);
            if(next!=ScreenState.Play){
                accumulator=0;chordTicks=0;car.ClearInput();course?.Clear();axes=default;clearAxes=true;
                Shader.SetGlobalFloat("_StopAmount",0);
            }
        }
        void Restart(bool countdown=true,bool retry=false)
        {
            if(course is AeroSport air)air.Timed=IsTimed;
            current?.Driver?.Reset();
            car.Reset();course?.Reset(false);elapsed=accumulator=noticeLife=trap=splitA=splitB=lastImpact=0;
            if(log.Auto&&tape==null){
                if(Full&&sport==Rally&&int.TryParse(RunEvidence.Arg("-altSeek"),out int at)&&at>0&&at<EastRoute.Length){
                    car.Reset(at);log.Event("seek-metres",at.ToString());
                }
                int.TryParse(RunEvidence.Arg("-altLimit"),out inspectSeconds);
            }
            exercise=sport==Rally&&log.Auto&&tape==null?DriveProbe.Begin(log,path):null;
            BeginSkills();
            tick=hitCount=resets=0;pausedStart=trapTaken=false;snap=true; axes=default;
            LoadBest();
            if(!log.Auto&&!firstRace)log.Run++;
            StartPursuit();
            firstRace=false;
            requireNeutral=!log.Auto && (countdown||phoneActive);
            Change(countdown?ScreenState.Countdown:ScreenState.Play);
            log.Event("begin",$"sport={sport} mode={(IsTimed?"timed":"free")} source={source} kind={(log.Auto?"auto":retry?"retry":"start")} profile={(testProfile||log.Auto?"test":"real")} rules={ScoreRules} full={Full} vehicle={VehicleID}");
        }
        void ResetCar()
        {
            if(state!=ScreenState.Play||sport==PadLab)return;
            current?.Driver?.Reset();
            drift.Break();chordTicks=0;skillEnd=0;
            if(course!=null)course.Reset(true);else car.Reset(Mathf.Max(0,car.S-8));
            snap=true;resets++;requireNeutral=!log.Auto;Alert(course==null?"已回到路中":IsTimed&&course is AeroSport?"返回安全点    +2 秒":"已回到安全位置");clearAxes=true;axes=default;log.Event("reset",Metres.ToString("F1"));
        }
        void Alert(string text,float life=1.9f){notice=text;noticeLife=life;}
        void Pause(bool lost=false)
        {
            // A hidden window can arrive through both WindowStats and OnApplicationFocus.
            if(state==ScreenState.Play||state==ScreenState.Countdown||(lost&&state==ScreenState.Pause)){
                if(state==ScreenState.Play||state==ScreenState.Countdown)pausedStart=state==ScreenState.Countdown;
                requireNeutral=true;Change(lost?ScreenState.Lost:ScreenState.Pause);
            }
        }
        void Resume()
        {
            if(state!=ScreenState.Pause&&state!=ScreenState.Lost)return;
            if(phoneActive&&(!phone.Connected||!phone.Calibrated||phone.Lost)){Alert(phone.Connected?"请先点「松手回正」":"请先重新连接手机");return;}
            requireNeutral=true;Change(pausedStart?ScreenState.Countdown:ScreenState.Play);
        }
        void FinishRun()
        {
            if(sport==Rally)drift.Finish();
            Change(ScreenState.Result);
            bool written=SaveBest();CheckPursuit();
            string stats=$"sport={sport} time={elapsed:F3} offset={course?.Offset??car.Offset:F2} speed={Velocity:F2} hits={hitCount} reset={resets} splits={splitA:F2}/{splitB:F2} exit={trap:F1} penalty={Penalty:F2} score={Score:F3}{RunCounts} eligible={CanSave} previous={oldBest:F3} written={written}";
            Debug.Log("ALTITUDE FINISH "+stats); log.Event("finish",stats);
            if(sport==Rally)log.Event("drift-result",$"points={drift.Score} bestChain={drift.BestChain} longest={drift.Longest:F2}");
        }
        void HandleAction(string action)=>AcceptInput(action);
        void Controls()
        {
            phone.Poll();pad.Drain(phone);
            int padState=(phone.Connected?1:0)+(phone.Calibrated?2:0)+(phone.Lost?4:0)+(phone.QR?8:0)+(phone.Motion?16:0)+(phone.Transport=="native"?32:phone.Transport=="web"?64:0);
            if(padState!=latestPadStatus){
                latestPadStatus=padState;
                log.Event("controller",$"connected={phone.Connected} center={phone.Calibrated} lost={phone.Lost} qr={phone.QR!=null} motion={phone.Motion} transport={phone.Transport}");
            }
            if(phone.Connected&&!wasConnected){
                showCode=false;phoneActive=true;Pause(!phone.Calibrated);
                Alert(phone.Motion?"体感已连接":"触控已连接");
            }
            wasConnected=phone.Connected;
            if(phoneActive && (phone.Lost||!phone.Connected||!phone.Calibrated) && state!=ScreenState.Lost)Pause(true);
            if(!window.CanPlay){
                if(!windowBlocked)log.Event("play-window","blocked");
                windowBlocked=true;
                if(state==ScreenState.Play||state==ScreenState.Countdown)Pause();
                navigation?.Clear();
                for(int i=0;i<12;i++){
                    string ignored=phone.TakeAction();
                    if(ignored==null)break;
                    log.Event("suppressed",ignored);
                }
                return;
            }
            if(windowBlocked){
                windowBlocked=false;
                log.Event("play-window","available");
                // If rendering stopped entirely while the Mac was hidden, the
                // queue may still contain a resume from before this activation.
                for(int i=0;i<12&&phone.TakeAction()!=null;i++){}
                navigation?.Clear();
                // A key queued by the OS while hidden must not restart an active run.
                if(state==ScreenState.Pause||state==ScreenState.Lost)return;
            }
            // A device switch closes the old queue BEFORE dispatching events.
            // In particular an old retry must never restart the visible race.
            var kb=Keyboard.current;
            if(kb!=null&&kb.kKey.wasPressedThisFrame){
                navigation?.Clear();phone.Close();phoneActive=showCode=wasConnected=false;car.ClearInput();course?.Clear();clearAxes=true;requireNeutral=true;
                if(state==ScreenState.Lost) Change(ScreenState.Pause);
                Alert("键盘控制");return;
            }
            if(kb!=null&&(kb.tKey.wasPressedThisFrame||kb.mKey.wasPressedThisFrame)){
                bool motion=kb.mKey.wasPressedThisFrame;
                navigation?.Clear();
                Pause();phoneActive=wasConnected=false;showCode=true;phone.RouteMask=RouteMask;phone.Open(motion);pad.Begin(phone);return;
            }
            bool tab=kb!=null&&kb.tabKey.wasPressedThisFrame;
            bool relay=kb!=null&&state==ScreenState.Result&&sport==Ski&&kb.rightArrowKey.wasPressedThisFrame;
            bool menu=state==ScreenState.Menu;
            string selected=null;
            int direct=-1;
            if(menu&&kb!=null&&!showCode){
                int edge=navigation?.Take()??0;
                if(edge>=11&&edge<=15)direct=edge-11;
                if(edge==2)selected="length";
                if(edge==3)selected="vehicle";
                if(edge==-1||(navigation==null&&(kb.aKey.wasPressedThisFrame||kb.leftArrowKey.wasPressedThisFrame)))selected="prev";
                else if(edge==1||(navigation==null&&(kb.dKey.wasPressedThisFrame||kb.rightArrowKey.wasPressedThisFrame)))selected="next";
                else if(kb.spaceKey.wasPressedThisFrame)selected="mode";
            }
            string command=null;
            for(int i=0;i<12;i++){
                var a=phone.TakeAction();
                if(a==null)break;
                if(showCode)continue;
                if(menu&&(a=="mode"||a=="length"||a=="next"||a=="prev"||a=="vehicle"))selected??=a;
                else if(a=="calibrate")HandleAction(a);
                else if(command==null||a=="pause"||a=="menu")command=a;
            }
            if(showCode)return;
            // One transition per rendered frame. A selection or change of mode
            // is presented for at least one frame before any start can occur.
            if(tab){navigation?.Clear();AcceptInput("menu");return;}
            if(relay){AcceptInput("next");return;}
            if(direct>=0){Select(direct-routeIndex);return;}
            if(selected!=null){HandleAction(selected);return;}
            if(kb!=null&&(kb.escapeKey.wasPressedThisFrame||kb.pKey.wasPressedThisFrame)){HandleAction("pause");return;}
            if(command!=null){HandleAction(command);return;}
            if(kb==null)return;
            if(kb.f2Key.wasPressedThisFrame){diagnostics=!diagnostics;log.Event("steering-bar",diagnostics?"active":"hidden");}
            if(kb.enterKey.wasPressedThisFrame)HandleAction("ok");
            else if(kb.rKey.wasPressedThisFrame)HandleAction("retry");
            else if(kb.backspaceKey.wasPressedThisFrame)HandleAction("reset");
        }
        Axes ReadAxes()
        {
            Axes a=default;
            if(log.Auto) {
                source="pilot";
                if(course!=null){source=course.Tour?"tour":"pilot";a=course.Assist();}
                else if(sport==6){
                    a.Keys=true;
                    a.Gas=elapsed<3f?1:0;
                    a.Turn=elapsed>.56f&&elapsed<1.04f?1:elapsed>=1.04f&&elapsed<1.69f?-1:0;
                    a.Brake=elapsed>=3?1:0;
                }
                else if(exercise!=null)a=exercise.Demand(tick,car);
                else if(Full)current.Driver.Read(car,out a.Turn,out a.Gas,out a.Brake);
                else EchoPilot.Read(car,out a.Turn,out a.Gas,out a.Brake);
                if(demoPace&&log.Run==1&&sport==Rally&&tick<60){a=default;a.Brake=1;}
                if(skillProbe!=0)ProbeSkills(ref a);
            } else if(phoneActive){
                source=phone.Motion?"motion":"touch";
                a.Turn=phone.Steer;a.Pitch=phone.Pitch;a.Gas=phone.Throttle;a.Brake=phone.Brake;
                if(sport==Rally||sport==Air){
                    // The installed native controller has two pedals. Ignore the brief
                    // overlap of a normal swap and require a fresh chord after pause.
                    bool both=phone.Transport=="native"&&a.Gas>.9f&&a.Brake>.9f;
                    chordTicks=both&&!requireNeutral?Math.Min(15,chordTicks+1):0;
                    a.Trick=phone.Trick||chordTicks==15;
                    if(chordTicks==15)a.Brake=0;
                }
            } else {
                source="keys";a.Keys=true;
                var k=Keyboard.current;
                if(k!=null){
                    a.Turn=((k.dKey.isPressed||k.rightArrowKey.isPressed)?1:0)-((k.aKey.isPressed||k.leftArrowKey.isPressed)?1:0);
                    bool dual=sport==Air||sport==Wing||sport==Ski||sport==Bike||sport==PadLab;
                    a.Gas=(sport!=Wing&&k.wKey.isPressed)||(!dual&&k.upArrowKey.isPressed)||(sport==Wing&&k.spaceKey.isPressed)?1:0;
                    a.Brake=k.sKey.isPressed||(!dual&&k.downArrowKey.isPressed)||(sport!=Wing&&k.spaceKey.isPressed)?1:0;
                    a.Pitch=(k.downArrowKey.isPressed?1:0)-(k.upArrowKey.isPressed?1:0);
                    a.Trick=(sport==Air||sport==Rally)&&(k.leftShiftKey.isPressed||k.rightShiftKey.isPressed);
                }
            }
            if(requireNeutral){
                requireNeutral=a.Trick||a.Gas>.03f||a.Brake>.03f||Mathf.Abs(a.Turn)>.05f||Mathf.Abs(a.Pitch)>.05f;
                return default;
            }
            return a;
        }
        void Step()
        {
            if(tape!=null){
                source="replay";
                var next=tape.Next(tick,out int returns);
                while(resets<returns)ResetCar();
                // ResetCar clears live input. Restore this tick's recorded
                // controls only after applying any manual rescues.
                axes=next;
                requireNeutral=false;
                if(axes.Clear){
                    if(course!=null)course.Clear();else car.ClearInput();
                }
            }else{
                axes=ReadAxes();
                axes.Clear=clearAxes;
            }
            clearAxes=false;
            if(course!=null){
                SportStep();
                if(tape!=null&&(state==ScreenState.Result||tick>=tape.Count)){
                    tape.End(tick);
                    if(state!=ScreenState.Result){log.Event("replay-end","partial");Change(ScreenState.Result);}
                }
                return;
            }
            float before=car.S;
            car.Bank=path.Bank(before);
            car.Handbrake=sport==Rally&&axes.Trick;
            car.Step(Dt,axes.Turn,axes.Gas,axes.Brake,axes.Keys,path.Curvature(before),path.Grade(before),MountainPath.Half);
            if(sport==Rally)UpdateDrift();
            int segment=sport!=Rally?0:car.S>=SecondLine?2:car.S>=FirstLine?1:0;
            log.Sample(tick,source,axes,car,resets,sport,segment);
            elapsed=(++tick)/120f;
            lastImpact=Mathf.Max(lastImpact,car.Impact);
            if(car.Impact>.04f){
                rear.Shock(car.Impact);hitCount++;log.Event("hit",car.S.ToString("F1"));
                if(IsTimed&&sport==Rally)Alert("碰撞     +1 秒",1.24f);
            }
            if(compareRun)watch.StepTo(car.S,ScoreTicks);
            if(sport==Rally&&splitA<=0&&before<FirstLine&&car.S>=FirstLine){splitA=Score;Sector(Full?"东山口":"望桥台",splitA,priorA);}
            if(sport==Rally&&splitB<=0&&before<SecondLine&&car.S>=SecondLine){splitB=Score;Sector("回声壁",splitB,priorB);}
            if(!trapTaken&&before<SpeedGate&&car.S>=SpeedGate){trapTaken=true;trap=car.Speed*3.6f;Alert("上桥    "+trap.ToString("F0")+" km/h");}
            if(tape!=null&&tick>=tape.Count&&car.S<CourseEnd){
                tape.End(tick);log.Event("replay-end","partial");
                Change(ScreenState.Result);
            }else if(car.S>=CourseEnd||(tape==null&&log.Auto&&sport==6&&elapsed>=6)){
                tape?.End(tick);FinishRun();
            }
        }
        void Update()
        {
            double stamp=log.StudioRun?Time.frameCount/60.0:Time.realtimeSinceStartupAsDouble;
            float dt=lastUpdate>0?(float)(stamp-lastUpdate):0;
            lastUpdate=stamp;
            noticeLife-=dt;
            if(!log.Auto)Controls();
            else if(switching)CheckSwitch();
            else if(menuDemo&&state==ScreenState.Menu&&clockInState>2.8f)BeginSelected();
            if(showCode)return;
            // Intervals belong to the screen which was visible when they started.
            if(transition){dt=0;transition=false;}
            clockInState+=dt;
            if(state==ScreenState.Countdown){
                // A fresh pedal press during the countdown must still be there at GO.
                if(requireNeutral&&(!phoneActive||phone.Calibrated)) ReadAxes();
                if(clockInState>=3){
                    dt=Mathf.Min(.5f,clockInState-3);
                    Change(ScreenState.Play);transition=false;clockInState=dt;
                }
            }
            if(sport==PadLab&&state==ScreenState.Play){axes=ReadAxes();return;}
            if(state==ScreenState.Play){
                if(log.Auto&&inspectSeconds>0&&elapsed>=inspectSeconds){
                    log.Event("partial",$"requested={inspectSeconds} elapsed={elapsed:F3} s={Metres:F1}");
                    enabled=false;Application.Quit();return;
                }
                if(log.Auto&&course is AeroSport&&(resets>=5||elapsed>(Full&&sport==Air?465:160))){
                    log.Event("incomplete",$"sport={sport} resets={resets} time={elapsed:F2}");enabled=false;Application.Quit(5);return;
                }
                if(dt>.5f&&!log.Auto&&tick>0){Pause();return;}
                accumulator+=Mathf.Min(.5f,dt);
                lastImpact=0;
                while(accumulator>=Dt&&state==ScreenState.Play){accumulator-=Dt;Step();}
            }
            if(log.Auto&&state==ScreenState.Result&&clockInState>2.4f){
                if(log.Run>=log.Loops)Application.Quit();else{log.Run++;Restart();}
            }
        }
        void LateUpdate()
        {
            if(studio==null)return;
            // The clocks Unity supplies to shaders can slow down with an
            // occluded Metal surface. Water and rain follow game time instead.
            if(weatherStamp>0&&!showCode&&state!=ScreenState.Pause&&state!=ScreenState.Lost)
                weatherClock+=Math.Max(0,Math.Min(.5,lastUpdate-weatherStamp));
            weatherStamp=lastUpdate;
            Shader.SetGlobalFloat("_HillTime",(float)weatherClock);
            if(atlasOpen&&state==ScreenState.Menu)MapView();
            else PlaceActor();
            window.Sample();
            ReportFrame();
        }
        void PlaceActor()
        {
            EndMapView();
            // Use the same monotonic Update sample as the 120 Hz integrator.
            // The engine's own delta can stop while the process is occluded.
            float frame=lastPose>0?Mathf.Max(0,(float)(lastUpdate-lastPose)):0;
            lastPose=lastUpdate;
            float engine=freezeEngine?0:Time.unscaledDeltaTime;
            float dt=Mathf.Min(.1f,legacyPose?engine:frame);
            float arrival=state==ScreenState.Result?clockInState:0;
            if(course!=null)course.Place(dt,snap,state==ScreenState.Menu?clockInState:-1,arrival,state==ScreenState.Play);
            else{
                if(sport==Rally)valley.Pass.Visit(Full?car.S:EastRoute.Offset);
                rear.Place(car,dt,snap,arrival);
            }
            snap=false;
            if(state==ScreenState.Menu)Preview();
            if(sport==Wing&&course!=null){
                var foot=course.Anchor.position;
                Shader.SetGlobalVector("_PilotFoot",new Vector4(foot.x,foot.y,foot.z,1));
            }
            if(course is Skiing skier){
                var feet=course.Anchor;
                var foot=feet.position;
                var across=feet.right;
                Shader.SetGlobalVector("_SkiBoots",new Vector4(foot.x,foot.y,foot.z,.166f+.082f*skier.Wedge));
                Shader.SetGlobalVector("_SkiAxis",feet.forward);
                Shader.SetGlobalVector("_SkiAcross",new Vector4(across.x,across.y,across.z,.134f*skier.Wedge));
            }
            current.Mirror?.Track(vehicle.position,vehicle.up);
            views?.Record(chase,course?.Anchor??vehicle,sport,tick,Phase,engine,frame,dt,car.Heading);
            shell?.Pose(car,state==ScreenState.Play?dt:arrival>0?dt*Mathf.Exp(-1.15f*arrival):0);
            sound?.Drive(car,axes,lastImpact,dt,state==ScreenState.Play,studio.Night,silent);
            Shader.SetGlobalFloat("_StopAmount",arrival>0||car.Handbrake?1:axes.Brake);
            Shader.SetGlobalVector("_WheelLoad",new Vector4(Mathf.Clamp(car.Roll*11,-.71f,.71f),
                Mathf.Clamp(car.Slip*5,-.73f,.73f),car.S,car.Offset));
            Shader.SetGlobalFloat("_RoadSpeed",state==ScreenState.Play?car.Speed:arrival>0?car.Speed*Mathf.Exp(-1.15f*arrival):0);
        }
        void ReportFrame()
        {
            if(!gotPipeline&&Time.frameCount>12&&RenderPipelineManager.currentPipeline is UniversalRenderPipeline rp){
                gotPipeline=true;
                log.Event("render","active="+rp.activeUpscalerName+" available="+string.Join(",",rp.availableUpscalerIds));
            }
            log.Size(TargetSize.Width,TargetSize.Height);
            log.Frame(sport,Metres,Velocity,source,Phase);
            Capture();
        }
        void OnApplicationFocus(bool focused)
        {
            log?.Event("focus",focused?"foreground":"background");
            if(!focused)navigation?.Clear();
            if(!focused&&log!=null&&!log.Auto&&!Application.isEditor){
                // A focus cycle can occur entirely between two Update calls.
                // Latch here so a queued command cannot cross that boundary.
                windowBlocked=true;
                Pause();
            }
        }
        void OnDestroy(){navigation?.Dispose();views?.Dispose();film?.Dispose();film=null;if(shade)Destroy(shade);if(halo)Destroy(halo);window?.Active(false);pad?.Drain(phone);pad?.Dispose();phone?.Dispose();log?.Dispose();DisposeStages();}
    }
}
