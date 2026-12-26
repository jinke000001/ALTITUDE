using UnityEngine;
using static UnityEngine.Mathf;

namespace Altitude
{
    /// A single craft and one ordered sequence, including the untouched lake race.
    /// Control, passage and rescue are separate so collision still takes priority.
    public sealed class HeadwaterTrack
    {
        public readonly AirTrack Entry=new AirTrack();
        public readonly bool Extended;
        public HeadwaterTrack(bool extended=true){Extended=extended;}
        public int GateCount=>Extended?Count:AirTrack.Gates.Length;
        public ValleyFlight Craft=>Entry.Craft;
        public const float Length=HeadwaterLine.End;
        public static readonly int[] Stations={
            2660,3020,3410,3710,4030,4450,4760,5120,5460,5800,6250,
            6870,7310,7770,8370,8800,9150,9480,9890,10480,10930,11280,11620,
            12010,12570,13000,13350,13700,14170,14740,15120,15530,15910,16450,16840,17140
        };
        const int Split=11,Rejoin=14;
        static readonly SkyGate[] River=Build(false),High=Build(true);
        int index;
        float released,steer,lift;
        bool assisting;
        public int Next=>Entry.Next+index;
        public static int Count=>AirTrack.Gates.Length+Stations.Length;
        public bool Upstream=>Extended&&Entry.Done;
        public bool Under=>Entry.Under;
        public bool Outer{get;private set;}
        public bool Choice=>Upstream&&index==Split;
        public bool Chosen=>index>Split;
        public bool Done=>Extended?index>=Stations.Length:Entry.Done;
        public bool Assisting=>Upstream?assisting:Entry.Assisting;
        public float Pitch=>Upstream?lift:Entry.Pitch;
        public float Turn=>Upstream?steer:Entry.Turn;
        public Vector3 LastCrossing{get;private set;}
        public float Station=>!Upstream?Entry.Target.Centre.z-AirTrack.StartZ:Stations[Min(index,Stations.Length-1)];
        public float Previous=>index==0?HeadwaterLine.Join:Stations[index-1];
        public SkyGate Target=>!Upstream?Entry.Target:Gate(index,Outer);
        public Vector3 Alternate=>!Upstream?(Entry.Next==1?new Vector3(0,94,0):
            Entry.Next==2?new Vector3(19,103,207):default):Choice?High[index].Centre:default;
        public float Progress=>Upstream?(Done?Length:Clamp(along,Previous,Station)):Entry.Progress;
        public float Along=>Upstream?along:Entry.Progress;
        public float Drift=>Upstream?drift:Entry.Drift;
        float along,drift,range;
        static SkyGate[] Build(bool upper)
        {
            var gates=new SkyGate[Stations.Length];
            for(int i=0;i<gates.Length;i++){
                bool branch=i>=Split&&i<Rejoin;
                float s=Stations[i];
                Vector3 p=HeadwaterLine.Centre(s,branch&&upper);
                float width=branch?(upper?148:97):i==0?103:i%4==1?122:135;
                float low=Max(HeadwaterLine.Level(s)+8,p.y-(branch&&upper?82:56));
                float high=p.y+(branch?(upper?98:55):90);
                // Both choices share a crossing plane. The narrow and wide apertures
                // cannot be collected on two different ticks or switched mid-fork.
                gates[i]=new SkyGate(p,branch?Vector3.left:HeadwaterLine.Forward(s),width,low,high);
            }
            return gates;
        }
        public static SkyGate Gate(int n,bool outer=false)=>(outer?High:River)[Min(n,Stations.Length-1)];
        public void Clear()
        {
            Entry.Clear();steer=lift=released=0;assisting=false;
        }
        public void Reset(bool rescue)
        {
            if(!rescue||!Upstream){
                Entry.Reset(rescue);index=0;Outer=false;LastCrossing=Entry.LastCrossing;
                along=drift=range=0;Clear();return;
            }
            // Starting from a known clear centre never inherits attitude, power,
            // held inputs or a location near a side wall from an earlier miss.
            var p=HeadwaterLine.Centre(Previous,Outer);
            var f=HeadwaterLine.Forward(Previous,Outer);
            float grade=(HeadwaterLine.Centre(Previous+20,Outer).y-p.y)*.05f;
            Craft.Reset(p+Vector3.up*9,(f+Vector3.up*grade).normalized*47);
            Clear();Locate();
        }
        // Project only to the active leg. Never acquire progress from a nearby
        // switchback even if that leg is closer in world coordinates.
        void Locate()
        {
            float best=1e8f;
            Vector3 v=Craft.Position;
            int low=Max(0,(int)((Previous-HeadwaterLine.Join-110)/HeadwaterLine.Step));
            int high=Min(HeadwaterLine.Count-1,(int)((Station-HeadwaterLine.Join+130)/HeadwaterLine.Step));
            for(int side=0;side<=(Choice?1:0);side++){
                bool lane=Outer||side==1;
                var q=HeadwaterLine.Centre(HeadwaterLine.Join+low*HeadwaterLine.Step,lane);
                for(int i=low;i<high;i++){
                    float s=HeadwaterLine.Join+i*HeadwaterLine.Step;
                    var p=HeadwaterLine.Centre(s+HeadwaterLine.Step,lane);
                    float dx=p.x-q.x,dz=p.z-q.z,x=v.x-q.x,z=v.z-q.z;
                    float t=Clamp01((x*dx+z*dz)/(dx*dx+dz*dz));
                    float ex=x-t*dx,ez=z-t*dz,dd=ex*ex+ez*ez;
                    if(dd<best){along=s+t*HeadwaterLine.Step;best=dd;drift=(ex*dz-ez*dx)/Sqrt(dx*dx+dz*dz);}
                    q=p;
                }
            }
            range=Sqrt(best);
        }
        public void Fly(float dt,float turn,float pitch,float gas,float brake,bool digital)
        {
            if(Done)return;
            if(!Upstream){Entry.Fly(dt,turn,pitch,gas,brake,digital);return;}
            float command=Clamp(turn,-1,1);
            steer=MoveTowards(steer,command,dt*(digital&&Abs(command)>.2f?4.4f:11.8f));
            // Retain a small neutral-elevator terrain trim near the river only.
            // Flying over the shoulder requires manual climb. No roll assist.
            released=Abs(pitch)>.075f?0:Min(.74f,released+dt);
            float ahead=Max(36,Craft.Speed*1.48f);
            float y=HeadwaterLine.Level(along+ahead)+35;
            float need=Clamp01((y-Craft.Position.y)/(ahead*.58f));
            float trim=SmoothStep(0,1,InverseLerp(.10f,.52f,released));
            if(Abs(drift)>102||Vector3.Dot(Craft.Velocity,HeadwaterLine.Forward(along))<15)trim=0;
            assisting=trim*need>.08f;
            lift=MoveTowards(lift,Clamp(Lerp(pitch,Min(.68f,need),trim),-1,1),dt*(digital?7.7f:11.6f));
            Craft.Step(dt,lift,steer,gas,brake);
            Locate();
        }
        public AirTrack.Transit Advance(Vector3 before)
        {
            if(Done)return AirTrack.Transit.None;
            if(!Upstream){
                var pass=Entry.Advance(before);
                LastCrossing=Entry.LastCrossing;
                if(Upstream){steer=Entry.Turn;lift=Entry.Pitch;Locate();}
                return pass;
            }
            var gate=Target;
            if(!gate.Cross(before,Craft.Position,out var hit))return AirTrack.Transit.None;
            LastCrossing=hit;
            if(!gate.Inside(hit)){
                if(!Choice||!High[index].Inside(hit))return AirTrack.Transit.Outside;
                Outer=true;
            }
            index++;
            if(!Done)Locate();
            return AirTrack.Transit.Through;
        }
        public float Margin(AirTrack.HeightAt heightAt)=>Entry.Margin(heightAt);
        public float Margin(AirTrack.HeightBelow heightAt)=>Entry.Margin(heightAt);
        public bool OutOfPlay()
        {
            if(!Upstream)return Entry.OutOfPlay();
            if(Done)return false;
            var p=Craft.Position;
            return p.x< -4000||p.x>1300||p.z<1210||p.z>11500||p.y<130||p.y>1980||
                   range>435||Target.Lead(p)<-3;
        }
    }
}
