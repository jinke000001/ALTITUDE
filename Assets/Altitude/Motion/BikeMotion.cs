using UnityEngine;
using static UnityEngine.Mathf;
using static Altitude.WestSlope;

namespace Altitude
{
    /// Horizontal arc length along the shared descent; x right of either trail.
    /// A dynamic lateral velocity and lean, drag, lift and a mid-air trim.
    /// Positive pitch input lifts the bars. All distances are metres.
    public sealed class BikeMotion
    {
        public const float Choice=199;
        static readonly int[] Lips={96,345,385,606,699,802};
        public static float ToLip(float s)
        {
            foreach(int peak in Lips)if(s<peak+2.3f)return peak-s;
            return 1000;
        }
        readonly WestRide trail;
        internal WestRide Route=>trail;
        public float S {get;private set;}
        public float Offset=>Side(S)+x;
        public float Speed {get;private set;}
        public float Turn {get;private set;}
        public float Lean {get;private set;}
        public float Pump {get;private set;}
        public float Height {get;private set;}
        public float Angle {get;private set;}
        public float Slip=>Atan(sideSpeed/Max(3.6f,Speed));
        public float SideSpeed=>sideSpeed;
        public float Impact {get;private set;}
        public float Land {get;private set;}
        public float Air {get;private set;}
        public float Travel {get;private set;}
        public float Longest {get;private set;}
        public float LastJump {get;private set;}
        public float Vertical {get;private set;}
        public bool Wood {get;private set;}
        public bool Grounded=>Air<=0;
        public bool Released {get;private set;}
        public bool Clean {get;private set;}
        public bool DeckNow=>Wood&&trail.Board(S);
        public bool Yielding {get;private set;}
        public bool RightAtFork=>FrontToRight(Offset,trail.Decision(S));
        bool FrontToRight(float physical,float station)
        {
            // The front axle leads by 62 cm. Avoid extrapolating a quarter
            // second through a reversal, which can swap an intended branch.
            float wheel=physical+.62f*sideSpeed/Max(4,Speed)+.15f*Turn;
            float split=.5f*(trail.DirtLine(station)+trail.WoodLine(station));
            return Speed<3.9f&&front!=0?front>0:wheel>split;
        }
        float ready,front;
        float x,sideSpeed,airAngle,cool,launch,brake,compress,cadence;
        float loadTime,preload,extension,flightScale,rebound,bar,previousLip;
        public BikeMotion(WestSlope trail):this(new WestRide(trail,false)){}
        public BikeMotion(WestRide trail){this.trail=trail;Reset(false);}
        public float Side(float s)=>Wood?trail.WoodLine(s):trail.DirtLine(s);
        public float Spread(float s)=>(Side(s+.77f)-Side(s-.77f))/1.54f;
        float Grade(float s)=>trail.GradeAt(s);
        public float Surface(float s,float offset)=>Axles(s,offset,out _);
        float Axles(float s,float offset,out float support)
        {
            // Match Downhill.Aim: both tyres see the current side slip and the surveyed bank.
            float skew=Tan(Slip);
            Vector3 Wheel(float d)=>trail.Point(s+d,Side(s+d)+offset+d*skew);
            var front=Wheel(.62f);
            var rear=Wheel(-.62f);
            var axis=front-rear;
            support=-Atan2(axis.y,Sqrt(axis.x*axis.x+axis.z*axis.z))*Rad2Deg;
            return .5f*(front.y+rear.y);
        }
        public void Reset(bool rescue)
        {
            if(!rescue){S=0;Wood=false;Longest=0;}
            else{
                S=Max(0,S-5.8f);
                if(S<trail.Decision(S))Wood=false;
            }
            Speed=rescue?5.4f:7.42f;
            x=sideSpeed=Lean=Height=Angle=Impact=Land=Air=Travel=Vertical=LastJump=0;
            airAngle=cool=launch=cadence=extension=flightScale=rebound=previousLip=0;
            Clean=false;
            Clear();
        }
        public void Clear()
        {
            Yielding=false;ready=front=0;Turn=Pump=brake=compress=preload=loadTime=bar=0;Released=false;
        }
        public void Step(float dt,float steer,float push,float stop,float pitch,bool digital)
        {
            Impact=Land=LastJump=0;
            Released=false;
            if(S>=trail.Length||dt<=0)return;
            cool=Max(0,cool-dt);
            cadence=Max(0,cadence-dt);
            float lip=trail.ToLip(S);
            bool onBoard=DeckNow;
            float grade=Grade(S);
            float bend=trail.Line.Curvature(S,3.4f);
            float fore=trail.Line.Curvature(S+Speed*.22f,4);
            float lane=Spread(S);
            float line=Max(.69f,1-bend*Offset);

            float v=Speed;
            float grip=Clamp01(v/3.8f);
            float turn=Clamp(steer,-1,1);
            if(digital)turn*=Lerp(.59f,1,Window(trail.Ramp(S),-18,-9,5,15));
            Turn=MoveTowards(Turn,turn,dt*(turn*Turn<0?12:turn==0?8.6f:6.5f));
            brake=MoveTowards(brake,Clamp01(stop),dt*6.7f);
            float held=Clamp01(push);
            bool takeoff=Grounded&&Takeoff(dt,held,stop,lip,grade,line);
            bool supported=Grounded&&!takeoff;
            float ground=0;
            if(!supported){
                ground=Axles(S,x,out float basis);
                if(takeoff)airAngle=basis+Angle;
            }
            Yielding=false;
            float previous=compress;
            compress=MoveTowards(compress,supported?held:0,dt*(held>.5f?2.83f:6.5f));
            Pump=Lerp(Pump,compress,1-Exp(-dt*14));
            float locked=Pump*Mix(loadTime,1.44f,2.9f);
            float springLoad=Pump-locked;

            float cut=Abs(x);
            if(supported){
                float width=onBoard?1.22f:trail.Half(S)-.25f;
                float limit=Max(0,cut-width*.66f);
                float rail=onBoard?1.64f:1;
                float assist=onBoard?1.0f:trail.OnLoop(S)?.47f:.72f;
                float corner=bend*v*v;
                float spring=-(1.13f+rail*.96f)*x-Sign(x)*limit*limit*13;
                float cross=(trail.Ground(S,Offset+.2f)-trail.Ground(S,Offset-.2f))*2.5f;
                float camber=onBoard?0:-Clamp(cross,-.54f,.54f)*4.4f;
                float balance=Clamp(Turn*(8.6f+1.7f*springLoad)-corner*(1-assist),-12,12);
                sideSpeed+=(balance+spring+camber-sideSpeed*(2.04f+.82f*brake))*grip*dt;
                float forward=-9.81f*grade/Sqrt(1+grade*grade);
                float drag=(.00575f-.00010f*springLoad)*v*v;
                float rolling=onBoard?.069f:.193f+.28f*Mix(cut,.88f,width)+.47f*trail.Rough(S);
                // Push into the face while compressing. A static tuck leaves less travel for bumps.
                float drive=1.24f*springLoad*Window(lip,1,3,10,14)*(1-brake);
                if(!onBoard)rolling+=.028f*locked;
                if(trail.OnLoop(S)&&!onBoard){
                    float demand=Mix(Abs(corner),1.22f,4.5f);
                    float outside=Max(0,-Sign(corner)*x);
                    rolling+=demand*Mix(outside,.14f,1.02f)*.52f;
                    if(Wood)rolling-=trail.Rough(S)*.4f;
                }
                // A new push moves the rider through 12 cm of leg travel. Loading has a
                // small cost; stationary pressure is not charged a second time.
                float loadLoss=.12f*9.81f*Max(0,compress-previous)*grip/Max(v,7);
                float shift=Abs(sideSpeed)*.027f+.17f*Turn*Turn;
                float carve=Mix(corner*Turn,.16f,1.16f)*Mix(Abs(corner),.8f,2.62f)*.328f;
                float drift=Max(0,Abs(corner)-6.4f-springLoad*1.65f);
                float pedal=1.24f*(1-Mix(v,1.3f,6.5f))*(1-brake);
                if(trail.OnLoop(S)){
                    // Stand on sustained climbs. Filter out the short ramps, so
                    // compressing and releasing still sets the speed over a lip.
                    float climb=Mix(trail.Grade(S,11f),.009f,.095f);
                    float power=Lerp(5.6f,9.1f,climb);
                    pedal=Max(pedal,Min(3.45f,power/Max(1.60f,v))*(1-Mix(v,9,12))*(1-brake)*(1-(.29f-.17f*climb)*locked*Mix(v,2,5)));
                }
                // Spread conversion of the landing impulse over tyre and suspension recovery.
                float kick=rebound*(1-Exp(-dt*8));
                rebound-=kick;
                Speed=Clamp(Speed-loadLoss+kick*(kick<0?1:1-brake)+dt*(forward+pedal+drive+carve-drag-rolling-shift-drift*.31f-brake*8.4f),0,26);
                // The trail divides at a stream. If the front wheel still points
                // down the middle, feather the brakes before the unrideable gap.
                // Steering, an established line or lateral motion releases them.
                float approach=trail.Decision(S)-S;
                if(approach>0&&approach<46){
                    // The front wheel keeps its pointing direction when
                    // stationary. Trail self-centring returns once rolling.
                    if(v<3&&Abs(turn)>.105f&&Abs(Turn)>.095f&&turn*Turn>0)front=Sign(Turn);
                    if(v>3.6f||brake>.76f&&Abs(turn)<.12f)front=0;
                    ready=v<3?Abs(front):Max(Abs(front),Max(Mix(Abs(Turn),.045f,.105f),ready-dt*.8f));
                    float projected=Abs(x+.43f*sideSpeed+.64f*Turn);
                    float caution=(1-Mix(projected,.31f,.55f))*(1-Mix(ready,.10f,.32f));
                    float allowance=Sqrt(2*7.1f*Max(0,approach-.91f));
                    if(caution>0&&Speed>allowance){
                        Yielding=true;
                        Speed=Max(allowance,Speed-dt*9.4f*caution);
                    }
                }else ready=front=0;
                if(Speed<.2f){sideSpeed=0;if(brake>.28f)Speed=0;}
            }else{
                Speed=Max(1,Speed-(.00091f*v*v)*dt);
                sideSpeed+=dt*(Turn*1.08f-.11f*sideSpeed-bend*v*v*.45f);
            }
            float dx=(sideSpeed+v*lane)/Max(v,2);
            // Once free of the ramp, the terrain below cannot rotate the velocity vector.
            float ds=Speed*dt*(supported?1/Sqrt(line*line+dx*dx+grade*grade):flightScale/Sqrt(line*line+dx*dx));
            float prev=S;
            S=Min(trail.Length,S+ds);
            x+=sideSpeed*dt*grip;
            float decision=trail.Decision(prev);
            if(trail.OnLoop(prev)&&decision!=trail.Decision(S))Wood=false;
            if(prev<decision&&S>=decision){
                float physical=x+trail.DirtLine(S);
                float shift=Spread(S);
                Wood=FrontToRight(physical,decision);
                x=physical-Side(S);
                sideSpeed=sideSpeed*.68f+.43f*(shift-Spread(S))*Speed;
            }
            float boundary=DeckNow?1.34f:trail.Half(S)+.07f;
            if(Abs(x)>boundary){
                int sign=x>0?1:-1;
                float lost=Max(0,sign*sideSpeed);
                x=sign*boundary;
                if(cool<=0&&lost>.35f){
                    Impact=Clamp(.16f+.18f*lost,.16f,1);
                    Speed=Max(0,Speed*(DeckNow?.61f:.71f)-.52f*lost);
                    cool=.72f;
                }
                sideSpeed=-sign*(.56f+lost*.16f);
            }
            float nextGrade=Grade(S);
            if(supported){
                Vertical=Speed*nextGrade/Sqrt(1+nextGrade*nextGrade);
                Angle=MoveTowards(Angle,0,dt*135);
            }else{
                Fly(dt,pitch,digital,ground,nextGrade);
            }
            float torque=Atan((fore*Speed*Speed*.71f+Turn*5.4f+sideSpeed)/9.81f)*Rad2Deg;
            Lean=Lerp(Lean,Clamp(torque,-36,36),1-Exp(-dt*(Grounded?7.86f:4.81f)));
        }
        bool Takeoff(float dt,float held,float stop,float lip,float grade,float line)
        {
            // One takeoff per crest, including a short hop landing on the same face.
            float crest=S+lip;
            if(Abs(crest-previousLip)<.1f)return false;

            // Store peak leg compression separately from the pose so a rolling thumb
            // lift works. Load decays during a long static tuck. Slower riders have
            // more real time to respond to the same distance cue.
            float power=0;
            if(stop>.1f||brake>.19f||held<.24f){
                if(preload>.37f&&cadence<=0&&stop<=.1f&&brake<.1f&&Speed>5){
                    float timing=Window(lip,-.83f,-.08f,3.25f,5.55f);
                    float charge=Mix(preload,.33f,.94f)*(1-Mix(loadTime,1.44f,2.9f));
                    power=timing*charge*(1-Mix(Abs(x),1.25f,1.8f));
                    cadence=.56f;
                }
                loadTime=preload=0;
            }else{
                loadTime+=dt*Min(1,Speed/13f);
                preload=Max(preload,MoveTowards(preload,held,dt*2.83f));
            }
            // Riding over the edge still unweights the front wheel without a jump.
            bool rollingOff=lip>-.54f&&lip+.54f<=Speed*dt/line&&Speed>10&&Abs(x)<1.84f;
            Released=power>.06f;
            if(!Released&&!rollingOff)return false;

            previousLip=crest;
            launch=S;
            extension=Released?power:0;
            flightScale=1/Sqrt(1+grade*grade);
            float tangent=Speed*grade*flightScale;
            float lift=Max(tangent+.37f,-1.31f-.22f*Pump);
            Vertical=Lerp(lift,Max(tangent+2.8f,lift+.90f),extension);
            bar=preload=Travel=0;
            return true;
        }
        void Fly(float dt,float pitch,bool digital,float ground,float nextGrade)
        {
            float road=Axles(S,x,out float support);
            Height+=(ground-road)+(Vertical-4.905f*dt)*dt;
            Vertical-=9.81f*dt;Air+=dt;
            float level=-Atan(Vertical/Max(Speed*flightScale,3))*Rad2Deg;
            // Binary key taps move the bars gradually. Analogue axes retain full resolution.
            float request=Clamp(pitch,-1,1);
            bar=digital?MoveTowards(bar,request,dt*(request==0?7.8f:4.6f)):request;
            float target=Lerp(level,support,.5f)-bar*23;
            float previousAngle=airAngle;
            airAngle=Lerp(airAngle,target,1-Exp(-dt*7.4f));
            float rotationRate=Abs(airAngle-previousAngle)/dt;
            float error=airAngle-support;
            float drop=Max(0,Speed*flightScale*nextGrade-Vertical);
            // Reconcile the visual frame with first tyre contact without erasing the
            // rider's tilt error. A nose-heavy landing still scrubs speed.
            float settle=Mix(drop,1,3.3f)*(1-Mix(Height,0,.7f));
            Angle=error*(1-settle);
            Travel=S-launch;
            if(Height<=0)Landing(Abs(error),drop,nextGrade,rotationRate);
        }
        void Landing(float error,float drop,float grade,float rotationRate)
        {
            // A fast pitch rotation at touchdown dissipates energy even when
            // the chassis happens to pass through level in this frame.
            float rocking=Mix(rotationRate,32,103);
            Clean=error<=10.5f&&drop<9.2f&&rocking<.82f;
            Land=Clamp((drop+.13f*error)/10,.08f,1);
            LastJump=Travel;
            Longest=Max(Longest,Travel);
            float scrub=Max(0,error-9)*.12f+Max(0,drop-7.3f)*.19f+.91f*rocking;
            float contact=Mix(Travel,2.5f,7.5f)*(1-Mix(error,6,13))*(1-Mix(drop,8,10));
            // Recover a share of the downhill velocity and the timed leg extension.
            float roll=Clamp(-grade*drop,0,1.6f);
            float alignment=(1-.29f*Mix(error,2.5f,8.8f))*(1-.52f*rocking);
            rebound=contact*(.45f*roll+extension*1.92f*alignment)-Min(scrub,4);
            Vertical=Speed*grade/Sqrt(1+grade*grade);
            Air=Height=Travel=0;
        }
    }
}
