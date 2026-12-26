using UnityEngine;

namespace Altitude
{
    public sealed partial class AltitudeGame
    {
        readonly PassTimes watch=new PassTimes();
        bool compareRun,demoPace;
        int demoFinish;
        string demoData,demoRoute;

        // Distance in a wing or a plane is a coordinate projected onto the
        // valley. A gate split is a fairer comparison in those disciplines.
        void StartPursuit()
        {
            compareRun=IsTimed&&sport<=Bike&&course?.Tour!=true;
            demoPace=compareRun&&log.Auto&&RunEvidence.Arg("-altRival")=="1"&&tape==null;
            if(!compareRun)return;
            string id=ScoreID;
            if(demoPace&&demoRoute==id){
                watch.Start(demoFinish,demoData);
            }else{
                string saved=CanSave&&oldBest>0?PlayerPrefs.GetString(id+".pace",""):"";
                watch.Start(Ticks(oldBest),saved);
            }
            log.Event("pace-marks",$"loaded={watch.Total} demo={demoPace}");
        }
        void StorePursuit()
        {
            if(!compareRun||!CanSave)return;
            PlayerPrefs.SetString(ScoreID+".pace",watch.Encode(ScoreTicks));
        }
        void CheckPursuit()
        {
            if(!demoPace)return;
            demoRoute=ScoreID;
            demoFinish=ScoreTicks;
            demoData=watch.Encode(ScoreTicks);
            log.Event("local-rival",$"markers={watch.Count} finish={demoFinish} profile=volatile");
        }
        void PaceLine()
        {
            if(!compareRun||!watch.Delta(Metres,ScoreTicks,out int ticks))return;
            Color c=ticks<0?Ice:ticks>0?Warm:Paper;
            string hint=ticks==0?"追平最佳":(ticks<0?"领先  ":"落后  ")+(Mathf.Abs(ticks)/120f).ToString("0.00")+" 秒";
            Backlight(304,48,484,160,.43f);
            Block(212,37,1.5f,24,Fade(Paper,.61f));
            Text(hint,234,19,258,60,23,c,TextAnchor.MiddleLeft,false,true);
        }
    }
}
