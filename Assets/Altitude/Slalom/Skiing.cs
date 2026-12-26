using UnityEngine;

namespace Altitude
{
    // Same sport identity and existing penalty interface for SummitRun.
    public sealed class Skiing : Discipline
    {
        readonly NorthPiste piste;
        readonly NorthRace race;
        readonly SkiRun skis;
        readonly SkiView view;
        readonly bool wide,straight,digital,shelf;
        public float Wedge=>skis.Plough;
        public int Posts=>race.Posts;
        public int Misses=>race.Misses;
        public int Passed=>race.Passed;
        public int GateCount=>piste.GateCount;
        public float Length=>piste.Length;
        public bool Extended=>piste.Prefix>0;
        public const float Extra=1.5f;
        public string Counts=>$" misses={Misses} posts={Posts}";
        public override string MetricTitle=>"命中内槽";
        public override string MetricUnit=>Extended?" / 83":" / 15";
        public override string MetricText=>Metric.ToString("0")+MetricUnit;
        public override string FinalSection=>"雪鞍站";
        public override string Hint
        {
            get{
                if(Distance<67)return "沿雪辙换刃，穿过红旗门";
                if(!Extended)return null;
                if(Distance>1080&&Distance<1265)return "左蓝弯缓    右红有跳台";
                if(Distance>3070&&Distance<3258)return "右蓝弯缓    左红有跳台";
                return null;
            }
        }
        public override string SplitName(int n)=>Extended?(n==1?"风口":"冰脊"):(n==1?"雪碗":"索道弯");
        public Skiing(Studio s,Highlands w,RunEvidence log,bool tour,bool extended=false):base(s,w,log,tour)
        {
            piste=new NorthPiste(w.land.Snow,extended);
            race=new NorthRace(piste);skis=race.Skis;
            var mode=RunEvidence.Arg("-altBranch","groove");
            wide=mode=="wide";straight=mode=="straight";shelf=mode=="blue";
            digital=RunEvidence.Arg("-altKeys","0")=="1";
            view=new SkiView(s,actor,piste);
            proof.Event("survey",$"ski {Length:F0} m {GateCount} gates, {(straight?"straight":wide?"wide":shelf?"blue":"groove")}");
        }
        public override void Reset(bool rescue)
        {
            if(rescue&&Finished)return;
            if(!rescue)Sector=0;
            race.Reset(rescue);
            Metric=race.Tight;Finished=false;Notice=null;
            Distance=skis.S;Offset=skis.Offset;Speed=Applied=Hit=0;
            view.Reset();
        }
        public override void Clear(){skis.ClearInput();Applied=Hit=0;}
        public override Axes Assist()
        {
            if(straight)return new Axes{Gas=1,Keys=true};
            NorthPilot.Read(race,digital,shelf,wide,out float turn,out float push,out float brake);
            return new Axes{Turn=turn,Keys=digital,Gas=push,Brake=brake};
        }
        public override void Step(float dt,Axes a,int tick)
        {
            if(Finished)return;
            if(a.Clear)Clear();
            bool air=!skis.Grounded;
            int old=race.Next;
            race.Step(a.Turn,a.Pitch,a.Gas,a.Brake,a.Keys);
            Distance=race.Distance;Offset=skis.Offset;Speed=skis.Speed;Applied=skis.Edge;
            Hit=race.Graze;
            if(air&&skis.Grounded)view.Land(skis.Landing);
            if(Hit>0){
                view.Strike(Hit,Offset);Notice="坡边深雪    松刃回中";
            }
            if(old!=race.Next){
                int n=race.Next;
                Metric=race.Tight;
                bool tight=race.LastTight,post=race.LastPost,inside=race.LastInside;
                int first=Extended?22:5,second=Extended?48:10;
                if(n==first)Sector=1;
                if(n==second)Sector=2;
                if(post){
                    Hit=Mathf.Clamp(Speed*.017f,.08f,.55f);
                    view.Strike(Hit,race.Deviation);Notice="擦旗    失速";
                }else if(tight&&n!=first&&n!=second&&n!=GateCount)Notice=$"切入内槽    {Metric:F0}{MetricUnit}";
                if(!inside)Notice="漏门";
                string option=Extended?$" shelf={race.LastShelf}":"";
                proof.Event("ski-gate",$"n={n} s={piste.Gate(old)} offset={race.Deviation:F3} tight={tight} post={post} v={Speed:F2} t={(tick+1)*dt:F3} inside={inside}"+option);
            }
            if(race.Finished){
                Finished=true;
                proof.Event("ski-finish",$"broad={Passed}/{GateCount} tight={Metric:F0}/{GateCount} peakGate={race.Next} t={(tick+1)*dt:F3}{Counts}");
            }
        }
        public override void Place(float dt,bool snap,float menu,float after,bool active)
        {
            view.Render(skis,dt,snap,menu,after,active,out var eye,out var target,out float fov,out float roll);
            SetCamera(eye,target,fov,roll);
        }
    }
}
