// Controls are supplied through WingPilot.Read and WingMotion.Step only.
// Offline replay of the sampled collision checks in Wingsuit.Step (no view).
using System;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;
using static Altitude.StoneLine;
namespace Altitude
{
    static class Trial
    {
        static FlightSurface field;
        static string output;
        static float Clearance(Vector3 before,Vector3 p,Vector3 dir,float deploy)
        {
            float radius=Lerp(.39f,.96f,deploy);
            var flank=Vector3.Cross(Vector3.up,dir).normalized*Lerp(.78f,.31f,deploy);
            float room=p.y-field.Height(p.x,p.z)-radius;
            for(int k=1;k<=2;k++){
                var centrePoint=Vector3.LerpUnclamped(before,p,k*.5f);
                room=Min(room,AirTrack.BridgeMargin(centrePoint,radius));
                for(int j=-1;j<=1;j++){
                    var q=centrePoint+j*flank;
                    room=Min(room,q.y-field.Height(q.x,q.z)-(j==0?radius:.26f));
                }
            }
            return room;
        }
        static void Verify(string folder)
        {
            var path=Path.Combine(folder,"fly.csv");if(!File.Exists(path))return;
            var previous=Leap;int count=0;float peak=0;
            foreach(var line in File.ReadLines(path)){
                if(line.StartsWith("run,"))continue;
                var c=line.Split(',');if(c.Length<13||c[2]!="4"||c[0]!="1")continue;
                int flags=int.Parse(c[12]);
                if((flags&2)>0||(flags&8)>0)break;
                float f(int i)=>float.Parse(c[i]);
                Vector3 p=new(f(3),f(4),f(5)),v=new(f(6),f(7),f(8));
                float h=Clearance(previous,p,v.normalized,0);
                peak=Max(peak,Abs(h-f(10)));
                count++;previous=p;
            }
            Console.WriteLine($"Observed flight clearance: {count} pre-opening samples, peak error {peak:F6} m.");
        }
        static float Smooth(float value,float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,value));
        readonly record struct Plan(int first,int second,int up1=0,int up2=0);
        readonly record struct Result(bool ok,int passed,float time,float radius,float sink,float room,float closeX,float closeZ,
                                      float x1,float x2,float y1,float y2,float x3,float y3,float road,int misses,string status);
        static Result Fly(Plan plan,bool keys,StreamWriter replay=null)
        {
            var b=new WingMotion();
            var pilot=new WingPilot();
            var first=Gates[0].Centre+plan.first*Gates[0].Right+plan.up1*Vector3.up;
            var second=Gates[1].Centre+plan.second*Gates[1].Right+plan.up2*Vector3.up;
            pilot.Course(first,second,Gates[2].Centre,Meadow);
            Restore(b,0);
            int next=0,misses=0,tick=0;string status="timeout";
            float near=999,lx=0,lz=0,x1=0,x2=0,y1=0,y2=0,x3=0,y3=0,arch=999;
            replay?.WriteLine("tick,x,y,z,steer,pitch,gas,brake,bank,deploy,net,sector");
            while(tick<120*92){
                var old=b.Position;
                bool unlocked=next==Gates.Length;
                pilot.Read(b,unlocked,keys,out float steer,out float pitch,out float gas,out float brake);
                if(keys&&(steer!=(int)steer||pitch!=(int)pitch||gas!=(int)gas||brake!=(int)brake))throw new Exception("non-digital action");
                b.SetWind(Vector3.up*(1.5f*Smooth(old.z,1160,1090)*Smooth(old.z,730,810)));
                b.Step(1f/120,steer,pitch,gas,brake,unlocked,keys);
                tick++;
                var p=b.Position;
                float room=Clearance(old,p,b.Direction,b.Deploy);
                if(p.z<1110&&p.z>100&&room<near){near=room;lx=p.x;lz=p.z;}
                if(Abs(p.z)<8.5f)arch=Min(arch,room);
                replay?.WriteLine($"{tick},{p.x:F3},{p.y:F3},{p.z:F3},{steer:F3},{pitch:F3},{gas:F0},{brake:F3},{b.Bank:F3},{b.Deploy:F3},{room:F4},{next}");
                if(room<=0){
                    bool target=unlocked&&Range(p.x,p.z)<=LandingRadius;
                    float floor=field.Height(p.x,p.z);
                    bool ok=b.Touch(new(p.x,floor+Lerp(.39f,.96f,b.Deploy),p.z),Vector3.up,target);
                    status=ok?"landed":!unlocked?"rock":!target?"outside":"impact";break;
                }
                if(!unlocked){
                    var gate=Gates[next];
                    if(gate.Cross(old,p,out var cross)){
                        if(next==0){x1=cross.x;y1=cross.y;}
                        if(next==1){x2=cross.x;y2=cross.y;}
                        if(next==2){x3=cross.x;y3=cross.y;}
                        if(Abs(gate.Across(cross))>(next==2?121:242)||cross.y<(next==2?75:114)){status="invalid";break;}
                        if(!gate.Inside(cross))misses++;
                        next++;
                    }
                    if(gate.Lead(p)>921||p.z<gate.Centre.z-163){status="bypass";break;}
                }
                if(p.z< -635||p.z>1400||Abs(p.x)>876||p.y>852||unlocked&&p.z>312){status="corridor";break;}
            }
            return new(b.Landed,next,tick/120f,Range(b.Position.x,b.Position.z),b.TouchSink,near,lx,lz,
                       x1,x2,y1,y2,x3,y3,arch,misses,status);
        }
        static void Main(string[] args)
        {
            output=args[1];field=new FlightSurface(args[0]);Verify(args[0]);
            using var scan=new StreamWriter(Path.Combine(output,"scan.csv"));
            scan.WriteLine("right1,right2,up1,up2,keys,status,passed,misses,time,radius,sink,minMargin,x,z,x1,x2,y1,y2,x3,y3,bridgeMargin");
            void Attempt(Plan p,string label=null)
            {
                foreach(bool keys in new[]{true,false}){
                    string mode=keys?"keys":"axis";
                    using var replay=label==null?null:new StreamWriter(Path.Combine(output,label+"-"+mode+".csv"));
                    var r=Fly(p,keys,replay);
                    scan.WriteLine($"{p.first},{p.second},{p.up1},{p.up2},{keys},{r.status},{r.passed},{r.misses},{r.time:F3},{r.radius:F2},{r.sink:F2},{r.room:F3},{r.closeX:F2},{r.closeZ:F2},{r.x1:F2},{r.x2:F2},{r.y1:F2},{r.y2:F2},{r.x3:F2},{r.y3:F2},{r.road:F2}");
                    if(label!=null)Console.WriteLine($"{label}/{mode} {r.status} {r.passed}/3 {r.misses} wide {r.time:F3}s target {r.radius:F2} sink {r.sink:F2} min margin={r.room:F2} at {r.closeX:F1}/{r.closeZ:F1} x1={r.x1:F2} x2={r.x2:F2} x3={r.x3:F2}");
                }
            }
            Attempt(new(0,0),"centre");
            Attempt(new(180,110),"west");
            Attempt(new(194,112,54,18),"high");
            if(args.Length>2&&args[2]=="height"){
                for(int i=176;i<=200;i+=6)for(int j=104;j<=124;j+=4)
                    for(int h=30;h<=90;h+=15)for(int k=8;k<=32;k+=12)Attempt(new(i,j,h,k));
            }
            if(args.Length>2&&args[2]=="sweep"){
                for(int i=148;i<=204;i+=4)for(int j=92;j<=132;j+=4)Attempt(new(i,j));
            }
        }
    }
}
