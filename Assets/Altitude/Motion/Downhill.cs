using UnityEngine;
using static Altitude.WestSlope;
namespace Altitude
{
    public sealed class Downhill : Discipline
    {
        readonly WestRide path;
        public float Length=>path.Length;
        public bool Extended=>path.Extended;
        readonly SportRig.Hinge front,back;
        readonly RiderRig rider;
        readonly FieldAudio chain,trail,wood,woodland,stream,wind,thump;
        readonly bool timber,digital;
        readonly string sequence;
        readonly BikeMotion cycle;
        Vector3 position;
        Axes pilot;
        float yaw,pitch,bank,spin,pump,viewYaw,grade,viewPitch,trim,land,steer,viewY;
        int counter;
        public override string MetricTitle=>"最远腾跃";
        public override string MetricUnit=>" m";
        public override string SplitName(int n)=>Extended?(n==1?"雪溪弯":"西坡谷底"):(n==1?"溪谷分道":"松针弯");
        public override string FinalSection=>"西桥头";
        public override string Hint
        {
            get{
                if(cycle.Yielding)return cycle.Speed<.5f?"轻转车把起步    ← 左线    右线 →":"分岔减速    向左或向右选路";
                if(path.Ramp(Distance)>=-59&&path.Ramp(Distance)<0){
                    if(Extended&&path.Decision(Distance)==WestRide.Slab)return "左侧松土    右侧石板";
                    if(path.Ramp(Distance)<-35)return "转动车把选路    左土坡    右木道";
                    bool right=cycle.RightAtFork;
                    return right?"右侧木道    保持路线  →":"←  左侧土坡    向右可上木道";
                }
                if(cycle.Air>.24f)return "前后调整车头，顺坡落地";
                float r=path.ToLip(Distance);
                if(r<22&&r>4)return "压低重心";
                if(r<=4&&r>-.5f)return "松开起跳";
                return null;
            }
        }
        public Downhill(Studio s,Highlands w,RunEvidence log,bool tour,bool extended=false):base(s,w,log,tour)
        {
            path=new WestRide(w.land.West,extended&&!tour);
            if(!tour)path.Entrance(s);
            cycle=new BikeMotion(path);
            sequence=RunEvidence.Arg("-altBranch","wood");
            timber=sequence=="wood";
            digital=RunEvidence.Arg("-altKeys")=="1";
            var rig=new SportRig(s,actor,"Actors/Enduro","WheelFront","WheelRear",1.24f);
            front=rig.Joint("WheelFront",Vector3.right);
            back=rig.Joint("WheelRear",Vector3.right);
            rider=new RiderRig(rig,actor);
            trail=new FieldAudio(actor,"Scree");
            wood=new FieldAudio(actor,"Boards");
            woodland=new FieldAudio(actor,"Woods");
            stream=new FieldAudio(actor,"Creek");
            chain=new FieldAudio(actor,"Hub");
            wind=new FieldAudio(actor,"Air");
            thump=new FieldAudio(actor,"Land",false);
            proof.Event("survey",$"bike {path.Length:F1} m {(Extended&&sequence.Length==3?sequence:timber?"deck":"earth")} tour={Tour}");
        }
        public override Axes Assist()
        {
            if(Tour)return default;
            if(counter++%(digital?12:1)==0){
                bool high=timber;
                if(Extended&&sequence.Length==3){
                    float marker=path.Decision(cycle.S);
                    int leg=marker==WestRide.Slab?0:marker==WestRide.Creek?1:2;
                    high=sequence[leg]=='R'||sequence[leg]=='r';
                }
                BikePilot.Read(cycle,path,high,out pilot.Turn,out pilot.Gas,out pilot.Brake,out pilot.Pitch,digital);
                pilot.Keys=digital;
            }
            return pilot;
        }
        void Aim(float s,float coast=0)
        {
            bool deck=Tour?timber:cycle.Wood;
            float Lane(float d)=>deck?path.WoodLine(d):path.DirtLine(d);
            float diff=Tour?0:cycle.Offset-Lane(Distance);
            float lateral=Tour?0:Mathf.Tan(cycle.Slip)*(1-coast);
            Vector3 Point(float d){
                float x=Lane(d)+diff*(1-coast)+(d-s)*lateral;
                return path.Point(d,x);
            }
            var fore=Point(s+.62f);var aft=Point(s-.62f);
            var v=fore-aft;
            yaw=Mathf.Atan2(v.x,v.z)*Mathf.Rad2Deg;
            pitch=-Mathf.Atan2(v.y,new Vector2(v.x,v.z).magnitude)*Mathf.Rad2Deg;
            grade=path.Line.Grade(s,4)*(1-coast);
            trim=0;
            if(Tour){
                var a=path.Way(s,timber)-path.Way(s-7,timber);
                var b=path.Way(s+7,timber)-path.Way(s,timber);
                a.y=b.y=0;
                float rate=Vector3.SignedAngle(a,b,Vector3.up)/7;
                bank=Mathf.Clamp(Mathf.Atan(Speed*Speed*rate*Mathf.Deg2Rad/9.81f)*Mathf.Rad2Deg*.63f,-28,28);
                Applied=bank/30;
                pump=Window(path.ToLip(s),-.8f,1.2f,6,13);
                steer=Applied;
            }else{
                bank=cycle.Lean;
                trim=cycle.Angle;
                pitch+=trim;
                Applied=cycle.Turn;
                pump=cycle.Pump;
                steer=Applied*.81f+bank*.011f;
            }
            bank*=1-coast;
            position=Point(s);
            position.y=.5f*(fore.y+aft.y)+.003f+(Tour?0:cycle.Height);
        }
        public override void Reset(bool rescue)
        {
            cycle.Reset(rescue);
            Finished=false;Hit=0;Notice=null;
            if(!rescue){Sector=counter=0;Metric=0;}
            Distance=cycle.S;Offset=cycle.Offset;
            Speed=Tour?path.Length/60:cycle.Speed;
            spin=pump=land=0;Aim(Distance);
        }
        public override void Clear(){cycle.Clear();pilot=default;}
        public override void Step(float dt,Axes a,int tick)
        {
            float last=Distance;
            float seconds=(tick+1)*dt;
            if(Tour){
                Distance=Speed*seconds;
                Offset=timber?path.WoodLine(Distance):path.DirtLine(Distance);
                Finished=seconds>=60;
            }else{
                cycle.Step(dt,a.Turn,a.Gas,a.Brake,a.Pitch,a.Keys);
                Hit=cycle.Impact;
                Distance=cycle.S;
                Speed=cycle.Speed;
                Offset=cycle.Offset;
                Metric=cycle.Longest;
                float decision=path.Decision(last);
                if(last<decision&&Distance>=decision){
                    Notice=cycle.Wood?(decision==WestRide.Slab?"石板    放松转向":"木道    守住中线"):"土坡    顺弯加速";
                    proof.Event("fork",cycle.Wood?"deck":"earth");
                    if(Extended)proof.Event("trail-choice",$"s={decision:F1} lane={(cycle.Wood?"R":"L")} surface={(!cycle.Wood?"earth":decision==WestRide.Slab?"stone":"timber")}");
                }
                Sector=Extended?(Distance>=2410?2:Distance>=1284?1:0):(Distance>=592?2:Distance>=307?1:0);
                if(Hit>.04f){
                    thump.Play(.4f+.39f*Hit,.8f);
                    Notice=cycle.DeckNow?"擦到木边    放松转向":"压到路肩";
                }
                if(cycle.Released)proof.Event("takeoff",$"s={Distance:F2} v={Speed:F2}");
                if(cycle.Land>0){
                    land=cycle.Land;
                    thump.Play(.12f+land*.48f,cycle.Clean?1.11f:.84f);
                    if(cycle.LastJump>6){
                        Notice=(cycle.Clean?"顺坡落地    ":"落地失衡    ")+cycle.LastJump.ToString("F1")+" m";
                        proof.Event("land",$"s={Distance:F2} travel={cycle.LastJump:F2} speed={Speed:F2} clean={cycle.Clean}");
                    }
                }
                Finished=Distance>=path.Length;
            }
            Aim(Distance);
            if(tick%240==0||(path.Board(Distance)!=path.Board(last)))
                proof.Event("bike",$"t={seconds:F2} s={Distance:F2} p={position:F2} side={Offset:F2} lean={bank:F1} pitch={pitch:F1} deck={path.OnPlank(Distance,Offset)}");
        }
        public override void Place(float dt,bool snap,float menu,float after,bool active)
        {
            float coast=0;
            if(after>0){
                coast=Ease(after,0,1.56f);
                float extension=Mathf.Min(12f,Speed*.72f)*(1-Mathf.Exp(-1.37f*after));
                Aim(Distance+extension,coast);
            }
            if(snap){viewYaw=yaw;viewPitch=grade;viewY=position.y;}
            float g=1-Mathf.Exp(-9*dt);
            float guideYaw=yaw;
            if(!Tour){
                var f=path.Line.Direction(Distance,3);
                float bearing=Mathf.Atan2(f.x,f.z)*Mathf.Rad2Deg;
                guideYaw=Mathf.LerpAngle(bearing,yaw,.65f);
            }
            viewYaw=Mathf.LerpAngle(viewYaw,guideYaw,g);
            viewPitch=Follow(viewPitch,grade,dt,5.7f);
            viewY=Follow(viewY,position.y,dt,14);
            var align=Quaternion.Euler(pitch,yaw,-bank);
            actor.SetPositionAndRotation(position,align);
            float v=Speed*(1-coast);
            if(active||after>0)spin=Mathf.Repeat(spin+v*dt/.37f*Mathf.Rad2Deg,360);
            front.Set(spin);back.Set(spin);
            float lift=Tour?0:cycle.Height;
            float weight=(active||after>0)?1:0;
            float pedal=active&&cycle.Grounded?Window(v,1.4f,4,7,11):0;
            rider.Pose(steer,Mathf.Clamp01(pump+land*.73f),bank,trim,pedal,dt*weight,snap);
            land*=Mathf.Exp(-10*dt*weight);
            var axis=align*Vector3.forward;axis.y=0;axis.Normalize();
            Shader.SetGlobalVector("_TyreTrack",new Vector4(position.x,position.y,position.z,Mathf.Exp(-lift*2.14f)));
            Shader.SetGlobalVector("_TyreAxis",new Vector4(axis.x,axis.z,axis.z,-axis.x));
            float ride=weight*Ease(v,0,3);
            float touching=ride*(1-Ease(lift,.02f,.14f));
            float tone=Mathf.Clamp(v/14,.65f,1.6f);
            bool plank=path.OnPlank(Distance,Offset);
            float wake=path.Decision(Distance)==WestRide.Slab?0:Window(path.Ramp(Distance),-5,25,79,99);
            trail.Level((plank?0:.54f)*touching,tone,dt);
            wood.Level((plank?.84f:0)*touching,1.37f*tone,dt,28);
            stream.Level(.62f*wake,.88f,dt);
            woodland.Level(.37f,1,dt);
            chain.Level(.14f*ride,.79f*tone,dt);
            wind.Level((.11f+.076f*lift)*tone*ride,.86f*tone,dt);
            var forward=Quaternion.Euler(0,viewYaw,0)*Vector3.forward;
            var right=Vector3.Cross(Vector3.up,forward);
            float look=Window(path.Ramp(Distance),-45,-20,5,21);
            float distance=3.50f+.013f*v+.63f*look+1.74f*coast;
            var refPoint=position+Vector3.up*((viewY-position.y)*.63f);
            var eye=refPoint-forward*distance+Vector3.up*(1.56f-viewPitch*distance+.41f*look+.33f*coast);
            var target=refPoint+forward*3.33f+Vector3.up*(.85f+viewPitch*3.33f+.24f*look)+right*Applied*.17f;
            if(menu>=0){
                eye-=right*(1.51f+.22f*Mathf.Sin(.4f*menu));
                target-=right*1.36f;
            }
            // Allow room for the rear tyre as the trail climbs to a crest.
            // Back up on the viewing axis to keep the horizon steady on landing.
            if(menu<0)eye+=(eye-target).normalized*.43f;
            SetCamera(eye,target,46+v*.114f+look*2,-bank*.061f);
        }
    }
}
