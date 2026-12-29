using UnityEngine;
using static UnityEngine.Mathf;
namespace Altitude
{
    public sealed class Scout : AeroSport
    {
        readonly HeadwaterTrack route;
        public int GateCount=>route.GateCount;
        readonly HeadwaterPilot pilot=new HeadwaterPilot();
        readonly AirTrack.HeightBelow surface;
        readonly bool over,digital,idle,full,outer;
        readonly SportRig.Hinge prop;
        readonly SurfaceServo aileronL,aileronR,elevator,rudder;
        readonly FieldAudio motor,air,falls,bump;
        ValleyFlight Plane=>route.Craft;
        float rotor,pan,tilt,roll,boost,minClear,clearance;
        int accurate,revives;
        int rollSign;
        bool held,linkReady;
        public int Rolls {get;private set;}
        public int Linked {get;private set;}
        public bool LinkReady=>linkReady;
        public bool Rolling=>Plane.Rolling;
        public float RollAngle=>Plane.RollDegrees;
        bool recoverTest;
        readonly float surveySlope,surveyOffset,surveyHeight;
        public override Vector3 Beacon=>route.Target.Centre;
        public override Vector3 Alternate=>route.Alternate;
        // When the timing gate disappears behind a shoulder, sight the bend,
        // not the cliff on the far side. This is display-only, no steering.
        public Vector3 Lead(bool upper)
        {
            if(!route.Upstream||route.Done)return default;
            float span=Clamp(Plane.Speed*2.55f,101,182);
            if(route.Station-route.Progress<span+26)return default;
            return HeadwaterLine.Centre(route.Progress+span,route.Outer||route.Choice&&upper);
        }
        public override float Altitude=>Plane.Position.y-surface(Plane.Position.x,Plane.Position.z,Plane.Position.y);
        public override string MetricTitle=>"最高速度";
        public override string MetricUnit=>" kt";
        public override string FinalSection=>route.Extended?"冰川源头":"冰川谷口";
        public override string SplitName(int n)=>route.Extended?(n==1?"冰川谷口":"双谷汇流"):(n==1?"赤弓桥":"三叠瀑");
        public override string Counts=>$" gates={route.Next} core={accurate} misses={Misses} bridge={(route.Next<2?"none":route.Under?"under":"over")} rolls={Rolls} linked={Linked}";
        public override string Status=>Plane.Speed<30?"空速低    加油门":route.Next>0?$"穿越   {route.Next} / {GateCount}":null;
        public override string Hint{
            get{
                float z=Plane.Position.z;
                if(Plane.Speed<29)return "抬头过多会失速，松杆加油";
                if(clearance<10)return "净空不足    拉升";
                if(route.Choice)return "贴河左转    或抬头走右侧高线";
                if(route.Upstream){
                    if(route.Drift>91)return "向左修正";
                    if(route.Drift< -91)return "向右修正";
                    if(route.Outer&&route.Station==7310)return "沿侧脊飞    从雷达站左侧通过";
                    if(route.Next==GateCount-1)return "保持高度    飞抵冰川前缘";
                    return null;
                }
                if(z< -525)return "沿河平飞    过桥后抬头爬升";
                if(z> -346&&z< -53)return "赤弓桥    穿拱或越桥";
                if(z>49&&z<207&&Plane.Position.y<79)return "三叠瀑    抬头爬升";
                if(route.Next==3&&z<413){
                    if(Plane.Position.x> -3)return Plane.Position.y<96?"向左进入河谷    继续爬升":"沿河向左转弯";
                    if(Plane.Position.y<96)return "抬头爬升    飞过瀑布";
                }
                if(Abs(route.Drift)>63)return route.Drift>0?"向左回到河谷":"向右回到河谷";
                return null;
            }
        }

        public Scout(Studio s,Highlands w,RunEvidence log,bool extended=false,bool falcon=false):base(s,w,log)
        {
            route=new HeadwaterTrack(extended);
            Plane.Sport=falcon;
            string branch=RunEvidence.Arg("-altBranch","under");
            over=branch=="high"||branch=="both";outer=branch=="outer"||branch=="both";idle=branch=="coast";full=branch=="throttle";
            digital=RunEvidence.Arg("-altKeys")=="1";recoverTest=branch=="strike";
            surface=w.Flight.HeightBelow;
            if(log.StudioRun&&!extended&&RunEvidence.Arg("-altLimit")=="2")
            {
                bool crown=branch is "pass-maple" or "pass-over";
                bool trunk=branch is "pass-trunk" or "pass-stem" or "pass-brush";
                surveySlope=branch=="pass-hit"?.161f:crown||trunk||branch is "pass-low" or "pass-verge" or "pass-rock" or "pass-skim" or "pass-corner"?.0896f:0;
                surveyOffset=branch switch{
                    "pass-verge"=>-1.52f, "pass-skim" or "pass-trunk"=>.72f,
                    "pass-stem"=>1.94f, "pass-brush"=>1.42f, "pass-rock"=>2.68f, "pass-corner"=>2.03f,
                    _=>crown?1.8f:0
                };
                surveyHeight=branch=="pass-over"?22.7f:crown?11.7f:trunk?4.25f:surveySlope>.1f?3.34f:2.25f;
            }
            var rig=new SportRig(s,actor,falcon?"Actors/Falcon":"Actors/Scout","Propeller",null,2.246f);
            prop=rig.Joint("Propeller",Vector3.forward);
            aileronL=new SurfaceServo(rig.Joint("AileronL",Vector3.right),-16,87);
            aileronR=new SurfaceServo(rig.Joint("AileronR",Vector3.right),16,87);
            elevator=new SurfaceServo(rig.Joint("Elevator",Vector3.right),17,94);
            rudder=new SurfaceServo(rig.Joint("Rudder",Vector3.up),9,82);
            motor=new FieldAudio(actor,"Scout");air=new FieldAudio(actor,"Air");
            falls=new FieldAudio(actor,"Creek");bump=new FieldAudio(actor,"Land",false);
            proof.Event("airframe",falcon?"falcon":"scout-wing-2");
            proof.Event("ledge-crown","trunk");
            proof.Event("survey",$"plane {(extended?HeadwaterTrack.Length:HeadwaterLine.Join):F0} m {branch} tour=False");
        }
        public override void Reset(bool rescue)
        {
            if(!rescue){revives=Sector=Misses=accurate=Rolls=Linked=0;minClear=999;Metric=0;rotor=0;}
            else revives++;
            linkReady=held=false;rollSign=0;
            route.Reset(rescue);
            if(!rescue&&surveySlope>0){
                var road=world.East.Path;
                const float start=12658;
                var p=road.Point(start,surveyOffset,surveyHeight);
                var along=Vector3.ProjectOnPlane(road.Point(start+3,surveyOffset)-p,Vector3.up).normalized;
                Plane.Reset(p,(along-Vector3.up*surveySlope).normalized*36);
                proof.Event("inspection","east pass descent "+surveySlope+" offset "+surveyOffset);
            }
            pilot.Reset();Failure=null;Finished=false;warp=rescue;
            Distance=route.Progress;Speed=Plane.Speed;Offset=route.Drift;
            Hit=Applied=0;Notice=null;clearance=route.Margin(surface);
            pan=Plane.Heading;tilt=Plane.Climb;roll=boost=0;
        }
        public override void Clear(){route.Clear();Applied=0;pilot.Reset();held=false;}
        string RollBlock()
        {
            var v=Plane;
            if(v.Speed<34)return "加速到 67 kt 再横滚";
            if(Abs(v.Climb)>.44f||Abs(v.Bank)>.69f)return "先改平机身";
            if(clearance<13)return "净空不足    先拉升";
            // A rising valley or the arch can be closer than the ground below.
            // Sample the current trajectory only on a button edge. An accepted
            // roll still collides at every physics tick, including both wingtips.
            for(int i=1;i<=6;i++){
                float t=i*.26f;
                Vector3 p=v.Position+v.Velocity*t;
                p.y-=2.15f*t*t;
                if(p.y-surface(p.x,p.z,p.y+6)<7||AirTrack.BridgeMargin(p,6)<0)
                    return "前方净空不足";
            }
            if(route.Next==GateCount-1&&route.Target.Lead(v.Position)<v.Speed*1.7f)
                return "接近终点    保持平飞";
            return null;
        }
        void RequestRoll(Axes a,int tick)
        {
            bool edge=a.Trick&&!held;
            held=a.Trick;
            if(!edge||Plane.Rolling)return;
            int side=a.Turn<-.12f?-1:1;
            string reason=RollBlock();
            if(reason==null&&!Plane.TryRoll(side))reason="稍候再横滚";
            if(reason!=null){
                Notice=reason;
                proof.Event("roll-blocked",$"tick={tick} reason={reason}");
                return;
            }
            linkReady=false;
            rollSign=side;
            proof.Event("roll-start",$"tick={tick} side={side} kt={Speed*1.94384f:F1} clearance={clearance:F2}");
        }
        public override Axes Assist()
        {
            if(surveySlope>0&&revives==0)return new Axes{Pitch=-Atan(surveySlope)/.693f};
            if(idle)return default;
            if(full)return new Axes{Gas=1,Keys=true};
            if(recoverTest&&revives==0&&Plane.Position.z> -190)return new Axes{Pitch=-1,Gas=1,Keys=true};
            pilot.Read(route,over,outer,digital,out float turn,out float pitch,out float gas);
            return new Axes{Turn=turn,Pitch=pitch,Gas=gas,Keys=digital};
        }

        public override void Step(float dt,Axes a,int tick)
        {
            if(Finished)return;
            if(a.Clear)Clear();
            var v=Plane;
            Vector3 before=v.Position,alternate=Alternate;
            var gate=route.Target;
            bool fork=route.Choice,river=route.Upstream;
            RequestRoll(a,tick);
            int priorRolls=v.Rolls;
            route.Fly(dt,a.Turn,a.Pitch,a.Gas,a.Brake,a.Keys);
            var p=v.Position;
            Applied=route.Turn;Hit=0;
            Speed=v.Speed;Metric=Max(Metric,Speed*1.94384f);
            Distance=route.Progress;Offset=route.Drift;clearance=route.Margin(surface);
            minClear=Min(minClear,clearance);
            int flags=warp?1:0;
            warp=false;
            if(clearance<=0||route.OutOfPlay()){
                bool crash=clearance<=0;
                Failure=crash?Abs(p.z)<10?"撞上桥身":p.y<=3?"擦水":"碰到山体":"离开飞行区";
                if(crash){Hit=.92f;flags|=8;bump.Play(.65f,.52f);}
            }else{
                int n=route.Next+1;
                var pass=route.Advance(before);
                if(pass!=AirTrack.Transit.None){
                    var q=route.LastCrossing;
                    if(fork&&route.Outer)gate=HeadwaterTrack.Gate(n-AirTrack.Gates.Length-1,true);
                    float err=Abs(q.y-gate.Centre.y);
                    if(!fork&&alternate!=Vector3.zero)err=Min(err,Abs(q.y-alternate.y));
                    bool core=Abs(gate.Across(q))<=Width&&err<=HalfHeight;
                    bool inside=pass==AirTrack.Transit.Through;
                    proof.Event(inside?"air-gate":"air-miss",$"n={n} tick={tick+1} x={q.x:R} y={q.y:R} z={q.z:R} inside={inside} core={core}");
                    if(!inside){Failure="偏离航门";}
                    else{
                        if(core)accurate++;else Misses++;
                        if(n==(route.Extended?8:2))Sector=1;
                        if(n==(route.Extended?23:4))Sector=2;
                        if(fork)proof.Event("tributary",route.Outer?"ridge":"river");
                        if(n==2)proof.Event("bridge",$"line={(route.Under?"under":"over")} altitude={q.y:F2} clearance={clearance:F2}");
                        if(!core&&Timed)Notice="偏出中心    +1.5 秒";
                        else if(n==2)Notice=route.Under?"穿过拱洞    抬头爬升":"越过桥面    沿河爬升";
                        else if(n==5)Notice="进入冰川谷";
                        else if(fork)Notice=route.Outer?"进入高线    沿侧脊飞":"进入低线    贴河飞";
                        else if(route.Extended&&n==23)Notice="双谷汇流    继续爬升";
                        // A completed roll must be followed by a distinct clean gate.
                        // Repeating it between the same two gates earns just one link.
                        if(linkReady&&core&&Abs(v.Bank)<.42f&&!v.Rolling){
                            Linked++;
                            proof.Event("roll-link",$"tick={tick+1} gate={n} linked={Linked}");
                            if(n!=2&&Notice==null)Notice="横滚穿心    "+Linked+" 次";
                        }
                        linkReady=false;
                        Finished=route.Done;
                    }
                }
                if(!river&&p.z<gate.Centre.z-650)Failure="航向相反";
            }
            if(Failure==null&&v.Rolls!=priorRolls){
                Rolls++;
                linkReady=!Finished;
                proof.Event("roll-finish",$"tick={tick+1} side={rollSign} kt={Speed*1.94384f:F1} clearance={clearance:F2}");
            }
            if(Failure!=null)proof.Event("air-fault",$"tick={tick+1} clearance={clearance:R} reason={Failure}");
            proof.Flight(tick,3,p,v.Velocity,v.Bank*Rad2Deg+v.RollDegrees,clearance,route.Next,flags);
            if(Finished)proof.Event("min-clearance",minClear.ToString("F2"));
        }
        public override void Place(float dt,bool snap,float menu,float after,bool active)
        {
            var v=Plane;
            var pos=v.Position;
            if(after>0)pos+=v.Velocity*(1-Exp(-after*.77f))*1.24f+Vector3.up*(1-Exp(-after*.7f))*25;
            var q=Quaternion.LookRotation(v.Velocity,Vector3.up);
            float bank=v.Bank*Rad2Deg;
            actor.SetPositionAndRotation(pos,q*Quaternion.Euler(0,0,-bank-v.RollDegrees));
            if(active||after>0||menu>=0)rotor=Repeat(rotor+dt*(4300+v.Power*6870),360);
            prop.Set(rotor);
            float deflection=v.Rolling?Lerp(route.Turn,rollSign,Sin(PI*v.RollProgress)):route.Turn;
            aileronL.Apply(deflection,dt,snap);aileronR.Apply(deflection,dt,snap);
            rudder.Apply(route.Turn,dt,snap);elevator.Apply(route.Pitch,dt,snap);
            float echo=(1-Ease(Abs(pos.z),4,44))*(1-Ease(pos.y,44,71));
            float rpm=.78f+.38f*v.Power+.054f*echo+(v.Sport?.055f:0);
            motor.Level(active?.32f+.12f*echo:.036f,rpm,dt);
            air.Level(active?.14f+.095f*echo+Speed*.0015f:0,.69f+.006f*Speed,dt);
            falls.Level(active?.59f*Ease(pos.z,98,205)*(1-Ease(pos.z,409,579))*(1-Ease(Altitude,55,159)):0,.78f,dt);
            if(snap){pan=v.Heading;tilt=v.Climb;roll=bank;boost=0;}
            pan=Follow(pan,v.Heading,dt,8.7f);tilt=Follow(tilt,v.Climb,dt,8.1f);
            roll=Follow(roll,bank,dt,9);
            boost=Follow(boost,InverseLerp(38,69,Speed),dt,3.8f);
            float offset=menu<0?0:1;
            var back=Quaternion.Euler(-tilt*Rad2Deg,pan*Rad2Deg,0);
            // Reframe once before the first knife edge and hold through both
            // vertical passes. The horizon follows the turn, never the stunt.
            float room=Ease(Min(v.RollProgress,1-v.RollProgress),0,.33f);
            var eye=pos+back*new Vector3(-offset*(6.1f+.48f*Sin(menu*.47f)),3.19f+offset*.8f,-16.71f-.795f*boost-2.65f*room);
            var aim=pos+q*new Vector3(-offset*4.54f,Lerp(2.04f-.021f*Abs(roll),-.91f,room),8.66f);
            SetCamera(Protect(eye,pos),aim,38.2f+boost*3.91f+offset*2.2f+room*1.8f,-roll*.116f);
        }
    }
}
