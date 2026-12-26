// Score references use the same in-memory preferences as RecordBoundary.
// This fixture never reads or changes a player's real record.
using System;
namespace Altitude {
    partial class AltitudeGame {
        static void PursuitCases(){
            int initial=checkedCount;
            PlayerPrefs.F.Clear();PlayerPrefs.I.Clear();PlayerPrefs.S.Clear();
            RunEvidence.Options.Clear();
            static void Mark(AltitudeGame g,int finish){
                g.watch.StepTo(10,finish/4);
                g.watch.StepTo(20,finish/2);
                g.watch.StepTo(30,finish);
                g.tick=finish;
                g.elapsed=finish/120f;
            }
            foreach(int id in new[]{Rally,Ski,Bike,Air,Wing,CarLab,PadLab}){
                var g=WithMenu(id);
                g.testProfile=false;
                g.Restart(false);
                bool expected=id==Rally||id==Ski||id==Bike;
                Check(g.compareRun==expected&&!g.demoPace&&g.watch.Total==0,"wrong initial comparison "+id);
                Mark(g,2400);g.FinishRun();
                string k=g.ScoreID+".pace";
                Check(PlayerPrefs.S.ContainsKey(k)==expected,"ineligible pace storage "+id);
                if(!expected)continue;
                string previous=PlayerPrefs.S[k];
                g.Restart(false,true);
                int checkpoint=g.log.Events.FindLastIndex(e=>e.StartsWith("pace-marks "));
                Check(checkpoint>=0&&g.log.EventRuns[checkpoint]==g.log.Run,"retry reported reference under previous run "+id);
                Check(g.watch.Total==3&&g.watch.Count==0,"retry lost reference "+id);
                g.watch.StepTo(10,599);
                g.watch.StepTo(20,1199);
                Check(g.watch.Delta(20,1199,out int d)&&d== -1,"one tick lead "+id);
                g.watch.StepTo(11,1205);
                Check(!g.watch.Delta(11,1205,out _)&&g.watch.Count==2,"rewind leaked stale reference "+id);
                g.watch.StepTo(30,2412);g.tick=2412;g.elapsed=2412/120f;g.FinishRun();
                Check(PlayerPrefs.S[k]==previous,"slower run overwrote reference "+id);
                foreach(string mode in new[]{"free","guest","replay","auto"}){
                    var x=WithMenu(id);
                    x.testProfile=mode=="guest";x.playingForTime=mode!="free";
                    x.tape=mode=="replay"?new object():null;x.log.Auto=mode=="auto";
                    int before=PlayerPrefs.Saves;
                    x.Restart(false);
                    Check(x.watch.Total==0,"ineligible mode read a reference "+mode);
                    Mark(x,1200);x.FinishRun();
                    Check(PlayerPrefs.Saves==before&&PlayerPrefs.S[k]==previous,"protected reference changed "+mode);
                }
                // A saved reference for another finish must not be reused.
                PlayerPrefs.F[g.ScoreID]=19;
                g.Restart(false,true);
                Check(g.watch.Total==0,"mismatched finish loaded a pace "+id);
                PlayerPrefs.F[g.ScoreID]=20;
            }
            var road=WithMenu();road.testProfile=false;
            string shortId=road.ScoreID+".pace";
            string prior=PlayerPrefs.S[shortId];
            road.ToggleLength();road.Restart(false);
            Check(road.Full&&road.watch.Total==0,"short pace leaked onto longer route");
            Mark(road,3600);road.FinishRun();
            Check(PlayerPrefs.S[shortId]==prior&&PlayerPrefs.S[road.ScoreID+".pace"]!=prior,"full pace overwrite");
            var other=WithMenu();other.testProfile=false;
            var latest=WithMenu();latest.testProfile=false;
            other.Restart(false);latest.Restart(false);
            Mark(latest,1600);latest.FinishRun();
            string faster=PlayerPrefs.S[shortId];
            Mark(other,1800);other.FinishRun();
            Check(PlayerPrefs.S[shortId]==faster&&faster!=prior,"stale writer changed faster pace");
            RunEvidence.Options["-altRival"]="1";
            var demo=WithMenu();demo.log.Auto=true;
            int saves=PlayerPrefs.Saves;
            demo.Restart(false);
            Check(demo.demoPace&&demo.watch.Total==0,"demo used personal best");
            Mark(demo,2880);demo.FinishRun();demo.log.Run++;
            demo.Restart(false);
            Check(demo.watch.Total==3&&demo.watch.Count==0,"local demo reference lost");
            demo.AcceptInput("menu");demo.ToggleLength();demo.Restart(false);
            Check(demo.watch.Total==0,"demo carried across lengths");
            Check(PlayerPrefs.Saves==saves&&PlayerPrefs.S[shortId]==faster,"demo changed preferences");
            RunEvidence.Options.Clear();
            Console.WriteLine($"In-memory pace checks={checkedCount-initial}; profiles, equivalent ticks, longer routes, retry and stale writes.");
        }
    }
}
