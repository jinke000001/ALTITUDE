using UnityEngine;
using static UnityEngine.Mathf;
using static Altitude.StoneLine;
namespace Altitude
{
    public sealed class Wingsuit : AeroSport
    {
        readonly WingMotion suit=new WingMotion();
        readonly WingPilot pilot=new WingPilot();
        readonly WingView view;
        readonly FieldAudio air,fabric,deploy,landing;
        readonly bool keys;
        readonly string branch;
        int next,revives,centre;
        bool Unlocked=>next>=Gates.Length;
        bool Open=>suit.Opening||suit.Canopy;
        float net,delta,range;
        public override float Altitude=>net;
        public override string MetricTitle=>"落点偏差";
        public override string MetricUnit=>" m";
        public override string FinalSection=>"湖西草甸";
        public override string SplitName(int n)=>n==1?"双石门":"飞越赤弓桥";
        public override bool LowerMetricBetter=>true;
        public override Vector3 Beacon=>Unlocked?Meadow:Gates[next].Centre;
        public override float Width=>Unlocked?LandingRadius:Gates[next].Width;
        public override float HalfHeight=>Unlocked?6:next==2?62:49;
        public override string Counts=>$" gates={next} core={centre} misses={Misses} landed={suit.Landed} sink={suit.TouchSink:F2}";
        public override string Status=>!Unlocked?(next==2?"赤弓桥":"石门   "+next+" / 2"):
            suit.Canopy?"距靶心   "+RoundToInt(range)+" m":suit.Opening?"充气   "+RoundToInt(suit.Deploy*100)+"%":"开伞区";
        public string PullHint="按住空格开伞";
        public string FlareHint="按 S 拉平";
        public override string Hint{
            get{
                if(Unlocked){
                    if(!Open)return !suit.Armed&&suit.Hold==0?"先松开，再拉伞":PullHint;
                    if(suit.Opening)return "转向右岸的白色落区";
                    if(net<9)return FlareHint;
                    if(range<LandingRadius)return "对准靶心，保持伞面水平";
                    if(range<net*2.28f)return "轻拉刹车    缩短滑翔距离";
                    if(range>net*3.38f)return "轻拉抬头    增加滑翔距离";
                    return null;
                }
                if(suit.Elapsed>.85f&&net<28)return "拉起    避开山岩";
                if(next==2&&suit.Position.z<165)return "向右转，越桥后开伞";
                if(next==0&&suit.Elapsed<3.6f)return "上升气流    松杆直入第一门";
                if(delta>42)return "目标偏低    俯冲加速";
                if(delta< -35)return "抬头    保住高度";
                return null;
            }
        }
        public Wingsuit(Studio s,Highlands w,RunEvidence log):base(s,w,log)
        {
            keys=RunEvidence.Arg("-altKeys")=="1";
            branch=RunEvidence.Arg("-altBranch","gates");
            view=new WingView(s,actor);
            if(branch=="outside")
                pilot.Course(Gates[0].Centre+194*Gates[0].Right+54*Vector3.up,
                             Gates[1].Centre+112*Gates[1].Right+18*Vector3.up,Gates[2].Centre,Meadow);
            else pilot.Course(Gates[0].Centre,Gates[1].Centre,Gates[2].Centre,Meadow);
            air=new FieldAudio(actor,"Air");fabric=new FieldAudio(actor,"Buffet");
            deploy=new FieldAudio(actor,"Deploy",false);landing=new FieldAudio(actor,"Land",false);
            proof.Event("survey","wing stone-01 via="+branch);
        }
        public override void Reset(bool rescue)
        {
            if(!rescue)revives=Sector=next=centre=Misses=0;else revives++;
            warp=rescue;Restore(suit,next);
            Failure=null;Notice=null;Finished=false;Hit=Applied=0;
            view.Reset();pilot.Reset();Measure();
        }
        void Measure()
        {
            var p=suit.Position;
            Speed=suit.Speed;
            Distance=Leap.z-p.z;
            range=Range(p.x,p.z);
            Offset=Unlocked?range:Gates[next].Across(p);
            Metric=range;
            net=p.y-world.Flight.Height(p.x,p.z);
            if(!Unlocked){
                var prev=next>0?Gates[next-1].Centre:Leap;
                var goal=Gates[next].Centre;
                delta=p.y-Lerp(prev.y,goal.y,InverseLerp(prev.z,goal.z,p.z));
            }
        }
        public override void Clear(){suit.Clear();pilot.Reset();Applied=0;}
        public override Axes Assist()
        {
            pilot.Read(suit,Unlocked,keys,out float turn,out float pull,out float gas,out float brake);
            if(branch=="dive"&&revives==0&&next==1)pull=-1;
            if(branch=="held"&&revives==0)gas=1;
            if(branch=="wait"&&revives==0&&next==0)return default;
            return new Axes{Turn=turn,Pitch=pull,Gas=gas,Brake=brake,Keys=keys};
        }
        public override void Step(float dt,Axes a,int tick)
        {
            if(Finished)return;
            if(a.Clear)Clear();
            var before=suit.Position;
            bool released=Open,full=suit.Canopy;
            suit.SetWind(Vector3.up*(9f*Ease(before.z,1170,1140)*Ease(before.z,870,1030)));
            suit.Step(dt,a.Turn,a.Pitch,a.Gas,a.Brake,Unlocked,a.Keys);
            var p=suit.Position;
            var velocity=suit.Velocity;
            Applied=suit.Turn;Hit=0;
            Measure();
            int flags=warp?1:0;warp=false;
            if(Open)flags|=2;
            if(!released&&Open){deploy.Play(.67f);proof.Event("wing-pull",$"tick={tick+1} range={range:R}");}
            if(!full&&suit.Canopy)proof.Event("wing-open",$"tick={tick+1} range={range:R}");
            // At the fixed clock even max travel per step is below 72 cm. Sample
            // two halves and both shoulders on the narrow passes. Check the bridge
            // analytically since the ground survey leaves the arch hollow.
            float radius=Lerp(.39f,.96f,suit.Deploy);
            var flank=Vector3.Cross(Vector3.up,suit.Direction).normalized*Lerp(.78f,.31f,suit.Deploy);
            float room=net-radius;
            for(int k=1;k<=2;k++){
                var centrePoint=Vector3.LerpUnclamped(before,p,k*.5f);
                room=Min(room,AirTrack.BridgeMargin(centrePoint,radius));
                for(int j=-1;j<=1;j++){
                    var q=centrePoint+j*flank;
                    room=Min(room,q.y-world.Flight.Height(q.x,q.z)-(j==0?radius:.26f));
                }
            }
            if(room<=0){
                bool target=Unlocked&&range<=LandingRadius;
                float ground=world.Flight.Height(p.x,p.z);
                bool ok=suit.Touch(new Vector3(p.x,ground+radius,p.z),Vector3.up,target);
                proof.Event("wing-touch",$"tick={tick+1} r={range:R} speed={suit.TouchSpeed:R} sink={suit.TouchSink:R} bank={suit.Bank:R} success={ok}");
                if(ok){flags|=4;Finished=true;landing.Play(.49f,.92f);}
                else{
                    flags|=8;Hit=suit.Impact;landing.Play(.76f,.57f);
                    Failure=!Unlocked?"碰到山岩":!full?"开伞过晚":!target?"落在圈外":"接地过快";
                }
            }else if(!Unlocked){
                var g=Gates[next];
                if(g.Cross(before,p,out var q)){
                    bool inside=g.Inside(q);
                    bool valid=Abs(g.Across(q))<=(next==2?121:242)&&q.y>=(next==2?75:114);
                    proof.Event(valid?"wing-gate":"wing-miss",$"n={next+1} tick={tick+1} x={q.x:R} y={q.y:R} z={q.z:R} inside={inside}");
                    if(!valid)Failure=next==2?"偏离桥面":"偏离石门";
                    else{
                        if(inside)centre++;else Misses++;
                        next++;
                        if(next>1)Sector=next-1;
                        if(!inside&&Timed)Notice="走外侧    +1.5 秒";
                        else if(next==1)Notice="第一道石门";
                        else if(next==2)Notice="瞄准赤弓桥";
                    }
                }
                if(g.Lead(p)>921||p.z<g.Centre.z-163)Failure="偏离航线";
            }
            if(p.z< -635||p.z>1400||Abs(p.x)>876||p.y>852||Unlocked&&p.z>312)Failure="离开飞行区";
            if(Failure!=null)proof.Event("wing-fault",$"tick={tick+1} clearance={room:R} reason={Failure}");
            proof.Flight(tick,4,p,velocity,suit.Bank,room,next,flags);
        }
        public override void Place(float dt,bool snap,float menu,float after,bool active)
        {
            view.Render(suit,dt,snap,menu,after,active,out var eye,out var target,out var fov,out var roll);
            SetCamera(Protect(eye,suit.Position),target,fov,roll);
            float load=InverseLerp(8,58,Speed);
            air.Level(active?.09f+load*.61f:0,.57f+load*.69f,dt);
            fabric.Level(active?.035f+.1f*Abs(suit.Bank)/67+suit.Deploy*.16f+.19f*Ease(suit.Brake,.15f,1):0,.72f+load*.45f,dt);
        }
    }
}
