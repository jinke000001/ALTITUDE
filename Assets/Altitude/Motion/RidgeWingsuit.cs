using UnityEngine;
using static UnityEngine.Mathf;
using static Altitude.StoneLine;

namespace Altitude
{
    /// Advanced course sharing the main Wingsuit's clock, fog, rig, controls,
    /// sounds, terrain and scoring conventions. Only Assist() calls the pilot.
    public sealed class RidgeWingsuit : AeroSport
    {
        public readonly RidgeCourse Route=new RidgeCourse();
        WingMotion Suit=>Route.Suit;
        readonly RidgePilot pilot=new RidgePilot();
        readonly WingView view;
        readonly FieldAudio air,fabric,deploy,landing;
        readonly bool keys;
        readonly string branch;
        int revives;
        float net,delta;
        public override float Altitude=>net;
        public override string MetricTitle=>"落点偏差";
        public override string MetricUnit=>" m";
        public override string FinalSection=>"湖西草甸";
        public override string SplitName(int n)=>n==1?"石门外肩":"赤弓桥";
        public override bool LowerMetricBetter=>true;
        public override Vector3 Beacon=>Route.Aim;
        public override Vector3 Alternate=>Route.Alternate;
        public override float Width=>Route.Final?LandingRadius:Route.Target.Width;
        public override float HalfHeight=>Route.Final?6:(Route.Target.Ceiling-Route.Target.Floor)*.5f;
        public override string Counts=>$" gates={Route.Next} core={Route.Core} misses={Misses} landed={Suit.Landed} sink={Suit.TouchSink:F2} bank={(Route.Next<3?"none":Route.West?"west":"east")}";
        public override string Status=>Route.Next switch{
            0=>"石门外线   1 / 2",1=>"石门外线   2 / 2",
            2=>!Route.Open?"开伞区":Suit.Opening?"充气   "+RoundToInt(Suit.Deploy*100)+"%":"两岸择一",
            3=>"飞越赤弓桥",4=>"西岸转弯",_=>"距靶心   "+RoundToInt(Metric)+" m"
        };
        public string PullHint="按住空格开伞";
        public string FlareHint="按 S 拉平";
        public override string Hint{
            get{
                if(!Route.Unlocked){
                    if(Suit.Elapsed>.85f&&net<28)return "拉起避开山岩";
                    if(Route.Next==0&&Suit.Elapsed<5.4f)return "顺上升气流向右，瞄准外侧航标";
                    if(Route.Next==1&&Route.Target.Lead(Suit.Position)<79)return "过门后松开再拉伞";
                    if(delta< -24)return "抬头保住高度";
                    if(delta>36)return "轻推俯冲";
                    return null;
                }
                if(!Route.Open)return !Suit.Armed&&Suit.Hold==0?"先松开，再拉伞":PullHint;
                if(Route.Final&&net<9)return FlareHint;
                if(Route.Junction&&(Suit.Opening||Suit.Position.z>320))return "左绕东岸    右走西岸近线";
                if(Route.Final&&Metric<LandingRadius)return "对准靶心，保持伞面水平";
                var target=Beacon-Suit.Position;
                var flat=new Vector3(target.x,0,target.z);
                float yaw=Vector3.Dot(flat.normalized,Vector3.Cross(Vector3.up,Suit.Direction));
                if(Abs(yaw)>.34f)return yaw>0?"向右转，提前回正":"向左转，提前回正";
                if(flat.magnitude>42){
                    if(flat.magnitude< -target.y*2.24f)return "轻拉刹车，缩短滑翔距离";
                    if(flat.magnitude> -target.y*3.31f)return "抬头，延长滑翔距离";
                }
                return null;
            }
        }
        public RidgeWingsuit(Studio s,Highlands w,RunEvidence log):base(s,w,log)
        {
            keys=RunEvidence.Arg("-altKeys")=="1";
            branch=RunEvidence.Arg("-altBranch","east");
            pilot.West=branch=="west"||branch=="sprint";
            pilot.WaitBeforePull=branch=="sprint"?240:0;
            view=new WingView(s,actor);
            air=new FieldAudio(actor,"Air");fabric=new FieldAudio(actor,"Buffet");
            deploy=new FieldAudio(actor,"Deploy",false);landing=new FieldAudio(actor,"Land",false);
            proof.Event("survey","wing ridge-01 pilotPreset="+branch);
        }
        public override void Reset(bool rescue)
        {
            revives=rescue?revives+1:0;
            warp=rescue;Route.Reset(rescue);
            Failure=null;Notice=null;Finished=false;Hit=Applied=0;
            view.Reset();pilot.Reset(Route);Measure();
        }
        void Measure()
        {
            var p=Suit.Position;
            Speed=Suit.Speed;
            Distance=Leap.z-p.z;
            Offset=Route.Final?Route.RangeToPad:Route.Junction&&Route.FacingWest?Route.WestGate.Across(p):Route.Target.Across(p);
            Metric=Route.RangeToPad;
            net=p.y-world.Flight.Height(p.x,p.z);
            Sector=Route.Next>=4?2:Route.Next>=2?1:0;
            Misses=Route.Misses;
            Failure=Route.Failure;
            Finished=Suit.Landed;
            if(!Route.Unlocked){
                var prev=Route.Next>0?Route.Marks[0].Centre:Leap;
                var aim=Route.Aim;
                delta=p.y-Lerp(prev.y,aim.y,InverseLerp(prev.z,aim.z,p.z));
            }
        }
        public override void Clear(){Suit.Clear();pilot.Reset(Route);Applied=0;}
        public override Axes Assist()
        {
            pilot.Read(Route,keys,out float turn,out float pitch,out float gas,out float brake);
            if(branch=="held"&&revives==0)gas=1;
            if(branch=="dive"&&revives==0&&Route.Next==1)pitch=-1;
            if(branch=="wait"&&revives==0&&Route.Next==0)return default;
            return new Axes{Turn=turn,Pitch=pitch,Gas=gas,Brake=brake,Keys=keys};
        }
        public override void Step(float dt,Axes a,int tick)
        {
            if(Finished||Failure!=null)return;
            if(a.Clear)Clear();
            int prev=Route.Next,miss=Misses;
            bool released=Route.Open,full=Suit.Canopy;
            Route.Step(dt,a.Turn,a.Pitch,a.Gas,a.Brake,a.Keys,world.Flight);
            Measure();Applied=Suit.Turn;Hit=Suit.Impact;
            int flags=warp?1:0;warp=false;
            if(Route.Open)flags|=2;
            if(!released&&Route.Open){deploy.Play(.67f);proof.Event("wing-pull",$"tick={tick+1} range={Metric:R}");}
            if(!full&&Suit.Canopy)proof.Event("wing-open",$"tick={tick+1} range={Metric:R}");
            if(Route.Next!=prev){
                var q=Route.LastPoint;
                proof.Event("wing-gate",$"n={Route.Next} tick={tick+1} x={q.x:R} y={q.y:R} z={q.z:R} inside={Misses==miss}");
                if(Route.Next==3)proof.Event("wing-bank",$"tick={tick+1} bank={(Route.West?"west":"east")}");
                if(Misses>miss&&Timed)Notice="偏出航标    +1.5 秒";
                else Notice=Route.Next switch{
                    1=>"第二道外肩",2=>"开伞    两岸择一",3=>Route.West?"西岸近线":"东岸大弧",4=>"向右折回西岸",_=>"瞄准草甸"
                };
            }
            if(Suit.Finished){
                proof.Event("wing-touch",$"tick={tick+1} r={Metric:R} speed={Suit.TouchSpeed:R} sink={Suit.TouchSink:R} bank={Suit.Bank:R} success={Suit.Landed}");
                flags|=Finished?4:8;
                if(Finished)landing.Play(.49f,.92f);else landing.Play(.76f,.57f);
            }
            if(Failure!=null)proof.Event("wing-fault",$"tick={tick+1} clearance={Route.Room:R} reason={Failure}");
            proof.Flight(tick,4,Suit.Position,Suit.Velocity,Suit.Bank,Route.Room,Route.Next,flags);
        }
        public override void Place(float dt,bool snap,float menu,float after,bool active)
        {
            view.Render(Suit,dt,snap,menu,after,active,out var eye,out var target,out var fov,out var roll);
            SetCamera(Protect(eye,Suit.Position),target,fov,roll);
            float load=InverseLerp(8,58,Speed);
            air.Level(active?.09f+load*.61f:0,.57f+load*.69f,dt);
            fabric.Level(active?.035f+.1f*Abs(Suit.Bank)/67+Suit.Deploy*.16f+.19f*Ease(Suit.Brake,.15f,1):0,.72f+load*.45f,dt);
        }
    }
}
