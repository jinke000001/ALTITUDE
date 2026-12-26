using UnityEngine;
namespace Altitude
{
    public sealed partial class AltitudeGame
    {
        void SportStep()
        {
            int sector=course.Sector;
            int missed=course is Skiing race?race.Misses:0;
            course.Step(Dt,axes,tick);
            log.Sample(tick,source,axes,resets,Applied,Metres,course.Offset,Velocity,course.Hit,sport,course.Sector);
            elapsed=(++tick)/120f;
            trap=course.Metric;
            if(compareRun)watch.StepTo(Metres,ScoreTicks);
            if(sector<course.Sector&&((course.Sector==1&&splitA<=0)||(course.Sector==2&&splitA>0&&splitB<=0))){
                int n=course.Sector;
                if(n==1)splitA=Score;else splitB=Score;
                Sector(course.SplitName(n),Score,n==1?priorA:priorB);
            }
            if(course.Hit>.04f){hitCount++;log.Event("hit",Metres.ToString("F1"));}
            if(course is AeroSport flight&&flight.Failure!=null){
                string reason=flight.Failure;
                ResetCar();
                Alert(reason+"    已返回安全点"+(IsTimed?"   +2 秒":""),2.3f);
                return;
            }
            if(!string.IsNullOrEmpty(course.Notice)){
                if(course is Skiing slope&&missed<slope.Misses){
                    if(IsTimed)Alert($"漏门    +{Skiing.Extra:0.0} 秒",1.46f);
                    else if(slope.Misses==1)Alert("沿雪辙换刃，从两面同色旗之间穿过");
                }else Alert(course.Notice);
                course.ClearNotice();
            }
            if(course.Finished)FinishRun();
        }
    }
}
