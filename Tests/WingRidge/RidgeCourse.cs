using UnityEngine;
using static UnityEngine.Mathf;
using static Altitude.StoneLine;

namespace Altitude
{
    /// Optional precision landing challenge. Same cliff, gates, wind and physics.
    /// At the outer shoulder the player can trade freefall speed for a longer
    /// canopy approach across the two river banks.
    public sealed class RidgeCourse
    {
        public readonly WingMotion Suit=new WingMotion();
        public readonly SkyGate[] Marks;
        public readonly SkyGate WestGate;
        public bool West {get;private set;}
        public bool Junction=>Next==Unlock;
        public Vector3 BankPoint(bool west)=>west?WestGate.Centre:Marks[2].Centre;
        public bool FacingWest
        {
            get{
                if(!Junction)return West;
                var p=Suit.Position;
                float midpoint=(WestGate.Centre.x+Marks[2].Centre.x)*.5f;
                return p.x+Suit.Velocity.x*Clamp((p.z-WestGate.Centre.z)/Max(3,-Suit.Velocity.z),0,3)<midpoint;
            }
        }
        public Vector3 Alternate=>Junction?BankPoint(!FacingWest):default;
        public const int Unlock=2;
        public int Next{get;private set;}
        public int Core{get;private set;}
        public int Misses=>Next-Core;
        public bool Unlocked=>Next>=Unlock;
        public bool Final=>Next==Marks.Length;
        public bool Open=>Suit.Canopy||Suit.Opening;
        public SkyGate Target=>Marks[System.Math.Min(Next,Marks.Length-1)];
        public Vector3 Aim=>Final?Meadow:Junction?BankPoint(FacingWest):Target.Centre;
        public float RangeToPad=>Range(Suit.Position.x,Suit.Position.z);
        public float Room{get;private set;}
        public string Failure {get;private set;}
        public Vector3 LastPoint{get;private set;}

        public RidgeCourse():this(194,98,65,38,115,171,254,-42,184){}
        public RidgeCourse(float a,float b,float up,float high,float east,float z,float altitude,float bridgeX,float bridgeY)
        {
            SkyGate Shoulder(SkyGate stone,float shift,float rise,float span)
            {
                var p=stone.Centre+stone.Right*shift+Vector3.up*rise;
                return new SkyGate(p,stone.Forward,span,p.y-42,p.y+39);
            }
            WestGate=new SkyGate(new Vector3(-105,altitude,z),Vector3.back,32,altitude-32,altitude+32);
            Marks=new[]{
                Shoulder(Gates[0],a,up,34),Shoulder(Gates[1],b,high,30),
                new SkyGate(new Vector3(east,altitude,z),Vector3.back,32,altitude-32,altitude+32),
                new SkyGate(new Vector3(bridgeX,bridgeY,0),Vector3.back,41,bridgeY-32,bridgeY+32),
                new SkyGate(new Vector3(-137,133,-92),new Vector3(-.81f,0,-.59f),32,101,165)
            };
            Reset(false);
        }
        public void Reset(bool rescue)
        {
            if(!rescue||Next<=Unlock)West=false;
            if(!rescue||Next==0){
                Next=Core=0;
                Suit.Launch(Leap,Gates[0].Centre-Leap);
            }else if(Next==1){
                Suit.Reset(Marks[0].Centre,new Vector3(-21,-13,-34));
            }else if(Next==Unlock){
                Suit.Reset(Marks[1].Centre,new Vector3(-7,-13,-39));
            }else{
                var from=Next==3?BankPoint(West):Marks[Next-1].Centre;
                RestoreCanopy(from,Aim);
            }
            Failure=null;LastPoint=Suit.Position;Room=0;
        }
        // Recreate a trimmed, already deployed canopy in isolation. Both passes
        // use the real WingMotion clock. No frame of this pre-roll enters the
        // race timer, terrain, input log or checkpoint ledger.
        void RestoreCanopy(Vector3 from,Vector3 to)
        {
            var v=to-from;v.y=0;
            var speed=v.normalized*35f-Vector3.up*13.4f;
            void Prime(Vector3 start)
            {
                Suit.Reset(start,speed);
                for(int i=0;i<406;i++)Suit.Step(1f/120,0,0,i>=6?1:0,0,true);
                Suit.Clear();
            }
            Prime(Vector3.zero);
            Prime(from-Suit.Position);
        }
        static float Ease(float x,float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,x));
        public static Vector3 Wind(Vector3 p)=>Vector3.up*(9f*Ease(p.z,1170,1140)*Ease(p.z,870,1030));
        public void Step(float dt,float turn,float pitch,float gas,float brake,bool keys,FlightSurface terrain)
        {
            if(Suit.Finished||Failure!=null)return;
            var old=Suit.Position;
            Suit.SetWind(Wind(old));
            Suit.Step(dt,turn,pitch,gas,brake,Unlocked,keys);
            var p=Suit.Position;
            float radius=Lerp(.39f,.96f,Suit.Deploy);
            var side=Vector3.Cross(Vector3.up,Suit.Direction).normalized*Lerp(.78f,.31f,Suit.Deploy);
            float gap=p.y-terrain.Height(p.x,p.z)-radius;
            for(int k=1;k<=2;k++){
                var q=Vector3.LerpUnclamped(old,p,.5f*k);
                gap=Min(gap,AirTrack.BridgeMargin(q,radius));
                for(int j=-1;j<=1;j++){
                    var v=q+side*j;
                    gap=Min(gap,v.y-terrain.Height(v.x,v.z)-(j==0?radius:.26f));
                }
            }
            Room=gap;
            if(gap<=0){
                bool target=Final&&RangeToPad<=LandingRadius;
                bool ok=Suit.Touch(new Vector3(p.x,terrain.Height(p.x,p.z)+radius,p.z),Vector3.up,target);
                if(!ok)Failure=!Unlocked?"碰到山岩":!Suit.Canopy?"开伞过晚":!Final?"漏过航标":!target?"落在圈外":"接地过快";
                return;
            }
            if(!Final)Cross(old,p);
            if(p.z< -635||p.z>1400||Abs(p.x)>876||p.y>852||Final&&p.z>180)Failure="离开飞行区";
        }
        internal void Cross(Vector3 before,Vector3 p)
        {
            if(Final||Failure!=null)return;
            var gate=Target;
            if(gate.Cross(before,p,out var point)){
                bool west=Junction&&Abs(WestGate.Across(point))<Abs(gate.Across(point));
                if(west)gate=WestGate;
                float d=Abs(gate.Across(point));
                bool clean=gate.Inside(point);
                if(Unlocked&&!Suit.Canopy){Failure=Suit.Opening?"伞未充满，请提前开伞":"请在第二道石门后开伞";return;}
                if(d>gate.Width+43||point.y<gate.Floor-34||point.y>gate.Ceiling+49){Failure="偏离航标";return;}
                if(Junction)West=west;
                if(clean)Core++;
                LastPoint=point;
                Next++;
            }else if(gate.Lead(p)>921||gate.Lead(p)<-115)Failure="偏离航线";
        }
    }
}
