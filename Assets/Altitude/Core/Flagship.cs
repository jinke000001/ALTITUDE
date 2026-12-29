using UnityEngine;
namespace Altitude
{
    public sealed partial class AltitudeGame
    {
        readonly DriftRun drift=new DriftRun();
        int chordTicks,skillProbe,skillEnd,banked;
        bool lastPull;

        void BeginSkills()
        {
            drift.Reset();
            skillProbe=skillEnd=banked=chordTicks=0;
            lastPull=false;
            if(!log.Auto||tape!=null)return;
            string trial=RunEvidence.Arg("-altSkill");
            skillProbe=trial=="left"?-1:trial=="right"?1:trial=="drift"?2:0;
            if(skillProbe!=0)log.Event("skill-probe","simulated "+trial);
        }
        // Same axes and validation as live input. Never set a pose or an outcome.
        void ProbeSkills(ref Axes a)
        {
            if(sport==Air&&Mathf.Abs(skillProbe)==1&&tick>=216&&tick<252){
                a.Trick=true;
                if(tick<226)a.Turn=.22f*skillProbe;
            }
            if(sport==Rally&&skillProbe==2){
                float s=EchoMetres;
                if(s>=39&&s<48){a.Turn=1;a.Trick=true;}
            }
        }
        void UpdateDrift()
        {
            if(lastPull!=car.Handbrake){
                lastPull=car.Handbrake;
                log.Event("handbrake",$"tick={tick} pull={lastPull} s={car.S:F2} speed={car.Speed:F2}");
            }
            int pending=drift.Pending,score=drift.Score;
            drift.Step(Dt,car.S,car.Speed,car.Slip*Mathf.Rad2Deg,car.Impact);
            if(drift.Score>score){
                banked=drift.Score-score;
                skillEnd=tick+196;
                log.Event("drift-bank",$"tick={tick} s={car.S:F2} plus={banked} score={drift.Score} longest={drift.Longest:F2}");
            }else if(car.Impact>.04f&&pending>0){
                banked=0;
                skillEnd=tick+144;
                log.Event("drift-lost",$"tick={tick} points={pending}");
            }
        }
        void SkillHud()
        {
            string caption,detail;
            float fill;
            Color tint=Ice;
            if(sport==Rally){
                if(drift.Sliding||drift.Pending>0){
                    float slip=Mathf.Abs(car.Slip)*Mathf.Rad2Deg;
                    caption="漂移"+(drift.Chain>1?"   ×"+drift.Chain:"");
                    detail=$"{slip:0}°     +{drift.Pending}";
                    fill=Mathf.Clamp01(slip/24);
                    if(slip>24)tint=Warm;
                }else if(tick<skillEnd){
                    caption=banked>0?"稳住出弯":"漂移中断";
                    detail=banked>0?$"+{banked}    共 {drift.Score}":"碰撞";
                    if(banked==0)tint=Warm;
                    fill=Mathf.Clamp01((skillEnd-tick)/196f);
                }else if(car.Handbrake){caption="手刹";detail="松开回正";fill=1;tint=Warm;}
                else return;
            }else if(course is Scout plane){
                if(plane.Rolling){
                    caption=plane.RollAngle<0?"左横滚":"右横滚";
                    float angle=Mathf.Abs(plane.RollAngle);
                    detail=$"{angle:0}°";
                    fill=angle/360;
                }else if(plane.LinkReady){
                    caption="横滚完成";detail="对准航门中心";fill=1;
                }else return;
            }else return;
            // Keep the centre of the image and both timing readouts clear.
            float x=47,y=sh-104;
            Backlight(x+110,y+12,714,218,.78f);
            Block(x,y+47,294,3,Fade(Paper,.26f));
            Block(x,y+47,294*fill,3,tint);
            Text(caption,x,y,150,43,25,tint,TextAnchor.MiddleLeft,false,true);
            Text(detail,x+123,y,171,43,22,Paper,TextAnchor.MiddleRight,false,true);
        }
    }
}
