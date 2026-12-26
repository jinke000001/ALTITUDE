using UnityEngine;
using static UnityEngine.Mathf;
namespace Altitude
{
    /// Only a forward crossing counts. A segment parallel to the gate plane
    /// or reset on the far side of a gate never advances a race.
    public readonly struct SkyGate
    {
        public readonly Vector3 Centre,Forward,Right;
        public readonly float Width,Floor,Ceiling;
        public SkyGate(Vector3 centre,Vector3 forward,float halfWidth,float low,float high)
        {
            Centre=centre;Forward=new Vector3(forward.x,0,forward.z).normalized;
            Right=Vector3.Cross(Vector3.up,Forward);
            Width=halfWidth;Floor=low;Ceiling=high;
        }
        public SkyGate(float x,float y,float z,float width,float low,float high):
            this(new Vector3(x,y,z),Vector3.forward,width,low,high){}
        public float Lead(Vector3 p)=>Vector3.Dot(Centre-p,Forward);
        public bool Cross(Vector3 a,Vector3 b,out Vector3 point)
        {
            float f=Lead(a),g=Lead(b);
            if(f<=0||g>0||f<=g){point=default;return false;}
            point=Vector3.LerpUnclamped(a,b,f/(f-g));
            return true;
        }
        public float Across(Vector3 p)=>Vector3.Dot(p-Centre,Right);
        public bool Inside(Vector3 p)=>Abs(Across(p))<=Width&&p.y>=Floor&&p.y<=Ceiling;
    }

    /// The camera, course markers and optional benchmark pilot use these same
    /// points. Between beacons the player can fly anywhere inside the valley.
    public sealed class AirTrack
    {
        public static readonly SkyGate[] Gates={
            new SkyGate( 18, 22,-356,151,  2,185),
            new SkyGate(  0, 23,   0,104,  2,195),
            new SkyGate( 19, 49, 207, 82, 21,260),
            new SkyGate(-23,108, 416, 87, 71,294),
            new SkyGate( 23,142, 721,100,111,340),
            new SkyGate(-24,194,1034,114,153,383),
            new SkyGate( 26,222,1349,112,194,413),
            new SkyGate(-18,259,1620,111,231,451)
        };
        public const float StartZ=-692f,FinishZ=1620;
        public static readonly Vector3 Start=new Vector3(7,32,StartZ);
        public readonly ValleyFlight Craft=new ValleyFlight();
        public int Next {get;private set;}
        public bool Under {get;private set;}
        public bool Done=>Next==Gates.Length;
        public bool Assisting {get;private set;}
        public float Turn {get;private set;}
        public float Pitch {get;private set;}
        public Vector3 LastCrossing {get;private set;}
        public float Progress=>Clamp(Craft.Position.z-StartZ,0,FinishZ-StartZ);
        public float Drift=>Craft.Position.x-Corridor(Craft.Position.z).x;
        public SkyGate Target=>Gates[Min(Next,Gates.Length-1)];
        float released;
        public static Vector3 Corridor(float z)
        {
            var p=Start;
            for(int k=0;k<Gates.Length;k++){
                var q=Gates[k].Centre;
                if(z<=q.z){
                    float f=InverseLerp(p.z,q.z,z);
                    return new Vector3(SmoothStep(p.x,q.x,f),Lerp(p.y,q.y,f),z);
                }
                p=q;
            }
            return p;
        }
        public void Reset(bool rescue)
        {
            if(!rescue){Next=0;Under=false;LastCrossing=default;}
            Vector3 p=Next==0?Start:Gates[Next-1].Centre;
            if(Next==2&&!Under)p.y=97;
            if(Next>0&&Next!=2)p.y+=11;
            // For a rescue past the bridge, leave the entire aircraft and
            // follow camera clear of the steelwork before resuming.
            if(Next==2)p.z+=38;
            // A restart after the third checkpoint must face open air, not
            // the east buttress. This changes the departure pose only.
            var departure=new Vector3(0,0,Next==0?46:43);
            if(Next==3){
                p.y=Gates[2].Centre.y+3;
                var lane=Gates[3].Centre-p;lane.y=0;
                departure=lane.normalized*43;
            }
            Craft.Reset(p,departure);
            Clear();
        }
        public void Clear(){Turn=Pitch=released=0;Assisting=false;}
        public void Fly(float dt,float turn,float pitch,float gas,float brake,bool digital)
        {
            if(Done)return;
            var c=Craft;
            float command=Clamp(turn,-1,1);
            Turn=MoveTowards(Turn,command,dt*(digital&&Abs(command)>.2f?4.4f:11.8f));
            // Releasing the yoke trims to a cruise. Over rising water only,
            // a neutral elevator gets a small climb command. Manual pitch wins.
            // Lateral steering, bridge route and throttle remain the player's.
            released=Abs(pitch)>.075f?0:Min(.74f,released+dt);
            float ahead=Max(0,c.Velocity.z)*1.44f;
            float cruise=Corridor(c.Position.z+ahead).y-5;
            float bump=Clamp01((cruise-c.Position.y)/Max(12,ahead)/.61f);
            float assist=SmoothStep(0,1,InverseLerp(.10f,.52f,released));
            if(c.Position.z<25||c.Velocity.z<12||Abs(Drift)>114)assist=0;
            // Support a gradual climb over water; the steeper waterfall
            // climb needs the elevator. Manual commands retain priority.
            float authority=Lerp(.78f,0.14f,SmoothStep(0,1,InverseLerp(92,191,c.Position.z))
                            *(1-SmoothStep(0,1,InverseLerp(416,525,c.Position.z))));
            float tilt=Lerp(pitch,Min(authority,bump),assist);
            Assisting=assist*bump>.08f;
            Pitch=MoveTowards(Pitch,Clamp(tilt,-1,1),dt*(digital?7.7f:11.6f));
            c.Step(dt,Pitch,Turn,gas,brake);
        }
        public enum Transit { None, Through, Outside }
        public Transit Advance(Vector3 before)
        {
            if(Done||!Target.Cross(before,Craft.Position,out var hit))return Transit.None;
            LastCrossing=hit;
            if(!Target.Inside(hit))return Transit.Outside;
            if(Next==1)Under=hit.y<66;
            Next++;
            return Transit.Through;
        }
        // Signed net clearance including the steelwork, wing tips and high tail.
        // Surface is queried separately for each sample, not just under the fuselage.
        public delegate float HeightAt(float x,float z);
        public delegate float HeightBelow(float x,float z,float ceiling);
        public static float BridgeMargin(Vector3 p,float margin)
        {
            float x=Abs(p.x);
            if(Abs(p.z)>8.45f+margin||x>154+margin)return 1000;
            if(p.y>66)return p.y-72.15f-margin;
            if(x>115.6f)return -1;
            return 57.8f-36*x*x/(119*119)-1.57f-p.y-margin;
        }
        // Scout coordinates in metres (span, height, chord, half thickness).
        // The last 30 cm roll up into a rounded tip. The leading edge can
        // meet an oblique bank well before the widest point does.
        static readonly Vector4[] WingSections={
            new Vector4(5.400f, .840f, .097f, .009f),
            new Vector4(5.380f, .845f, .287f, .042f),
            new Vector4(5.380f, .836f, .440f, .011f),
            new Vector4(5.324f, .838f, -.416f, .018f),
            new Vector4(5.324f, .838f, .589f, .033f),
            new Vector4(5.240f, .833f, .745f, .024f),
            new Vector4(5.095f, .846f, .285f, .093f),
            new Vector4(4.440f, .791f, .872f, .023f),
            new Vector4(4.440f, .800f, -.550f, .032f),
            new Vector4(3.290f, .786f, .345f, .111f),
            new Vector4(1.920f, .756f, .765f, .072f),
        };
        // A height field with no overhangs can still be used in route tests.
        public float Margin(HeightAt heightAt)=>Margin((x,z,_)=>heightAt(x,z));
        public float Margin(HeightBelow heightAt)
        {
            var c=Craft;
            var f=c.Velocity.normalized;
            var horizontal=new Vector3(Cos(c.Heading),0,-Sin(c.Heading));
            var vertical=Vector3.Cross(f,horizontal);
            var right=horizontal*Cos(c.Bank)-vertical*Sin(c.Bank);
            var up=vertical*Cos(c.Bank)+horizontal*Sin(c.Bank);
            float Limit(Vector3 p,float r)
            {
                float terrain=p.y-heightAt(p.x,p.z,p.y+r)-r;
                return Min(terrain,BridgeMargin(p,r));
            }
            float h=Min(Limit(c.Position-up*1.11f,.34f),Limit(c.Position+up*.97f,.27f));
            h=Min(h,Limit(c.Position+f*2.28f,.38f));
            h=Min(h,Limit(c.Position-f*3.88f+up*1.08f,.44f));
            foreach(var section in WingSections){
                var chord=c.Position+up*section.y+f*section.z;
                var span=right*section.x;
                h=Min(h,Limit(chord+span,section.w));
                h=Min(h,Limit(chord-span,section.w));
            }
            return h;
        }
        public bool OutOfPlay()
        {
            var p=Craft.Position;
            return p.z< -798||p.z>1775||Abs(p.x)>902||p.y>719||p.y< -15;
        }
    }
}
