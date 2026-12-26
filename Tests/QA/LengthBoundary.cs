// Built only for revisions which offer separate short and full courses.
using System;
using UnityEngine.InputSystem;

namespace Altitude {
    partial class AltitudeGame {
#if QA_BROOK
        // Independent keys pinned to the 0.1.54 migration. Observe reads as
        // well as writes so silently discarded legacy data also fails.
        static void BrookScores(){
            const string sprint="best.3.2", old="best.3.2.long", west="best.4.2.long";
            PlayerPrefs.F.Clear();PlayerPrefs.S.Clear();PlayerPrefs.I.Clear();
            var pace=new PassTimes();
            pace.StepTo(10,70);pace.StepTo(20,126);
            void Seed(string id,int time){
                PlayerPrefs.F[id]=time;PlayerPrefs.F[id+".a"]=time/4f;
                PlayerPrefs.F[id+".b"]=time/2f;PlayerPrefs.F[id+".exit"]=time+1;
                PlayerPrefs.S[id+".pace"]=pace.Encode(time*120);
            }
            Seed(sprint,60);Seed(old,370);
            foreach(string id in new[]{"best.3.0","best.6.0","best.3.1","best.3.3","best.3.4"}){
                Seed(id,80);Seed(id+".long",400);
            }
            var g=WithMenu(Bike);g.testProfile=false;
            int count=checkedCount,reads=0,writes=0;
            string allowed=sprint;
            bool writable=false;
            PlayerPrefs.OnScoreAccess=(key,write)=>{
                if(write)writes++;else reads++;
                bool valid=key==allowed||key==allowed+".a"||key==allowed+".b"||key==allowed+".exit"||key==allowed+".pace";
                Check(valid&&(!write||writable),(write?"write ":"read ")+key+" while using "+allowed);
            };
            try {
                g.Select();g.Restart(false);
                Check(!g.Full&&g.ScoreID==sprint&&g.oldBest==60&&g.priorA==15&&g.priorB==30&&
                      g.priorExit==61&&g.watch.Total==2,"cannot read previous short bike score");
                g.AcceptInput("menu");allowed=west;g.AcceptInput("length");g.BeginSelected();
                Check(g.ScoreID==west&&g.oldBest==0&&g.priorA==0&&g.priorB==0&&g.priorExit==0&&
                      g.watch.Total==0,"legacy or short course data appeared on new west trail");
                g.Change(ScreenState.Play);
                g.tick=382*120;g.elapsed=382;g.splitA=135;g.splitB=244;g.trap=24;
                g.watch.StepTo(10,85);g.watch.StepTo(20,155);g.watch.StepTo(30,205);
                writable=true;g.FinishRun();writable=false;
                Check(writes==5&&PlayerPrefs.F.TryGetValue(west,out var saved)&&saved==382,"first score blocked by faster legacy best");
                g=WithMenu(Bike);g.testProfile=false;g.ReadLength();g.Select();g.Restart(false);
                Check(g.Full&&g.ScoreID==west&&g.oldBest==382&&g.priorA==135&&g.priorB==244&&
                      g.priorExit==24&&g.watch.Total==3,"new west replay score or reference unavailable");
                g.tick=383*120;g.elapsed=383;g.FinishRun();
                g.AcceptInput("menu");allowed=sprint;g.ToggleLength();g.Restart(false);
                Check(!g.Full&&g.oldBest==60&&g.priorExit==61&&g.watch.Total==2,"short course damaged after west change");
                Check(PlayerPrefs.F[old]==370&&PlayerPrefs.S[old+".pace"]==pace.Encode(370*120),"old west record changed");
                Check(reads>0&&writes==5,"unexpected score access count");
            } finally {PlayerPrefs.OnScoreAccess=null;}
            Console.WriteLine($"West 0.1.54 checks={checkedCount-count} reads={reads} writes={writes} short={sprint} west={west} legacy={old}");
        }
#endif
        static void PublishedCourse(int id){
            var g=WithMenu(id,true);
            int announced=0;
            void Expect(bool full){
                Check(g.phone.Sport==id&&g.phone.Screen==g.Phase,"wrong phone project or phase "+id+" "+g.Phase);
                Check(g.Full==full&&g.loadedFull==full,"wrong menu or loaded course "+id);
#if QA_CONFIRMED
                announced++;
                Check(g.phone.Announcements==announced&&g.phone.Full==full,"wrong confirmed length "+id+" "+g.Phase);
#else
                Check(g.phone.Announcements==announced,"unexpected length report on legacy link");
#endif
            }
            Expect(false);
            g.AcceptInput("length");
            bool longer=g.HasLongRoute(id);
            if(longer)Expect(true);
            else Check(!g.phone.Full&&!g.Full,"untoggleable course was made long "+id);
            foreach(var state in new[]{ScreenState.Countdown,ScreenState.Play,ScreenState.Lost,ScreenState.Pause,ScreenState.Result}){
                g.Change(state);
                g.AcceptInput("length");
                Expect(longer);
            }
            g.AcceptInput("menu");
            Expect(longer);
            if(longer){g.AcceptInput("length");Expect(false);}
        }
        static void LengthCases(){
            int count=checkedCount;
            foreach(int discipline in Routes)PublishedCourse(discipline);
            PlayerPrefs.I.Clear();
            PlayerPrefs.F.Clear();
            var g=WithMenu();
            g.testProfile=false;
            g.ReadLength();
            Check(!g.Full&&!g.loadedFull&&g.stageLoads==1,"first launch starts on short course");
            string id=g.ScoreID;
            bool replaced=g.ScoreRules>3;
            if(replaced){
                PlayerPrefs.F["best.3.0"]=68;
                PlayerPrefs.F["best.3.0.long"]=580;
                PlayerPrefs.S["best.3.0.pace"]="original";
                g.LoadBest();
                Check(g.oldBest==0,"old handling best entered the new event");
            }
            g.tick=9000;g.splitA=21;g.splitB=42;g.trap=91;
            Check(g.SaveBest(),"seed short PB");
            var input=InputActionMap.current;
            input.Down("l");input.Down("rightArrow");
            Key(g,Keyboard.current.enterKey);
            g.Controls();
            Check(g.state==ScreenState.Menu&&g.Full&&g.loadedFull&&g.stageLoads==2&&g.sport==Rally,"L changes course before start and clears navigation");
            Check(g.ScoreID==id+".long"&&g.oldBest==0&&g.priorA==0&&g.priorExit==0,"no short PB on full course");
            Check(PlayerPrefs.I.Count==0,"selection committed preferences without explicit start");
            g.Select();
            Check(g.stageLoads==2,"unnecessary route reload");
            g.BeginSelected();
            Check(g.Full&&g.current.Driver.Resets==1&&g.state==ScreenState.Countdown,"full route restart");
            Check(PlayerPrefs.GetInt("long.0",-1)==1&&g.log.Events[^1].EndsWith("full=True"),"full start tag and preference");
            g.Change(ScreenState.Play);
            g.ResetCar();
            Check(g.current.Driver.Resets==2,"driver reset with car");
            g.tick=72000;g.splitA=180;g.splitB=390;g.trap=115;
            Check(g.SaveBest()&&PlayerPrefs.F[id]==75&&PlayerPrefs.F[id+".long"]==600,"independent PB values");
            foreach(var state in new[]{ScreenState.Play,ScreenState.Pause,ScreenState.Lost,ScreenState.Result,ScreenState.Countdown}){
                g.Change(state);g.AcceptInput("length");
                Check(g.Full&&g.state==state,"changed length outside the menu "+state);
            }
            g.AcceptInput("menu");g.AcceptInput("length");
            Check(!g.Full&&!g.loadedFull&&g.oldBest==75&&g.priorA==21&&g.priorB==42&&g.priorExit==91,"short PB readback");
            g.AcceptInput("length");
            Check(g.Full&&g.oldBest==600&&g.priorA==180&&g.priorB==390&&g.priorExit==115,"full PB readback");
            if(replaced){
                Check(PlayerPrefs.F["best.3.0"]==68&&PlayerPrefs.F["best.3.0.long"]==580&&
                      PlayerPrefs.S["best.3.0.pace"]=="original","older rally best or pace overwritten");
            }
            foreach(int next in Routes){
                if(next==Rally)continue;
                g.Select(Array.IndexOf(Routes,next)-g.routeIndex);
                string priorID=g.ScoreID;
                g.AcceptInput("length");
                if(g.HasLongRoute(next)){
                    string expected=priorID+".long";
#if QA_BROOK
                    if(next==Bike)expected="best.4.2.long";
#endif
                    Check(g.sport==next&&g.Full&&g.loadedFull&&g.ScoreID==expected,"long course "+next);
                    Check(g.oldBest==0&&g.priorA==0&&g.priorB==0,"mixed rally and long record "+next);
                    Check(PlayerPrefs.GetInt("long."+next,-1)==-1,"saved unconfirmed length "+next);
                    g.BeginSelected();
                    Check(g.state==ScreenState.Countdown&&PlayerPrefs.GetInt("long."+next,-1)==1,
                          "new route preference "+next);
                    g.AcceptInput("menu");
                    g.AcceptInput("length");
                    Check(!g.Full&&!g.loadedFull&&g.ScoreID==priorID,"restore short course "+next);
                }else
                    Check(g.sport==next&&!g.Full&&!g.loadedFull&&!g.ScoreID.EndsWith(".long"),"unsupported length "+next);
            }
            g.Select(-g.routeIndex);
            Check(g.Full&&g.loadedFull&&g.oldBest==600,"length survives station switch");
            var real=WithMenu();real.testProfile=false;real.ReadLength();real.Select();
            Check(real.Full&&real.loadedFull&&real.oldBest==600,"restore saved full course");
            int saves=PlayerPrefs.Saves;
            var test=WithMenu(Rally,true);
            test.ReadLength();
            Check(!test.Full&&test.oldBest==0,"guest took official length");
            test.phone.Actions.Enqueue("length");test.phone.Actions.Enqueue("ok");
            test.Controls();test.Controls();
            Check(test.sport==Rally&&test.Full&&test.loadedFull&&test.state==ScreenState.Menu,"phone combined length and start");
            test.phone.Calibrated=false;
            test.AcceptInput("ok");
            Check(test.state==ScreenState.Menu,"length bypassed calibration");
            test.phone.Calibrated=true;
            test.AcceptInput("ok");
            Check(test.state==ScreenState.Countdown&&!test.CanSave&&test.oldBest==0,"guest selected full");
            Check(PlayerPrefs.Saves==saves,"guest modified profile");
            foreach(var command in new[]{"east","rally"}){
                var auto=WithMenu();auto.log.Command=command;auto.log.Auto=true;
                auto.ReadLength();auto.Select();auto.Restart(false);
                var raw=auto.ReadAxes();
                Check(auto.Full==(command=="east")&&auto.loadedFull==auto.Full,"wrong automatic course "+command);
                Check((raw.Gas>.1f)==auto.Full&&!auto.CanSave&&auto.oldBest==0,"wrong auto driver or PB "+command);
            }
            foreach(var (discipline,longName,shortName) in new[]{(Ski,"north","ski"),(Air,"river","plane"),(Bike,"west","bike"),(Wing,"ridge","wing")}){
                if(!real.HasLongRoute(discipline))continue;
                foreach(var command in new[]{longName,shortName,"map","switch"}){
                    var automatic=WithMenu(discipline);automatic.log.Auto=true;automatic.log.Command=command;
                    RunEvidence.Options["-altLong"]="1";
                    automatic.ReadLength();automatic.Select();
                    RunEvidence.Options.Remove("-altLong");
                    bool overview=command=="map"||command=="switch";
                    Check(automatic.Full==(command==longName||overview)&&automatic.loadedFull==automatic.Full,
                          "wrong "+longName+" selection "+command);
                    Check(automatic.LongRoute(Rally)==overview&&!automatic.CanSave,"wrong overview or save "+command);
                }
            }
            real.ToggleLength();real.BeginSelected();
            Check(!real.Full&&PlayerPrefs.GetInt("long.0",-1)==0&&real.log.Events[^1].EndsWith("full=False"),"restore short course");
#if QA_BROOK
            BrookScores();
#endif
            Console.WriteLine($"Short and full courses: {checkedCount-count} menu, PB and preference checks.");
        }
    }
}
