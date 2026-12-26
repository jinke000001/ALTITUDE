using System;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Altitude
{
    static partial class Probe
    {
        static int checks;
        static void Verify(bool ok,string message){checks++;if(!ok)throw new Exception(message);}
        static void LakeParity(bool over,bool keys)
        {
            var a=new AirTrack();a.Reset(false);
            var b=new HeadwaterTrack();b.Reset(false);
            var p=new AirPilot();var q=new HeadwaterPilot();
            var flight=File.ReadAllLines(Path.Combine(source,"fly.csv"));
            int ticks=0;
            float error=0,room=0;
            while(!a.Done&&ticks<7500){
                var before=a.Craft.Position;
                p.Read(a,over,keys,out float x,out float y,out float gas);
                q.Read(b,over,true,keys,out float u,out float v,out float w);
                Verify(x==u&&y==v&&gas==w,"first eight inputs changed");
                a.Fly(dt,x,y,gas,0,keys);b.Fly(dt,u,v,w,0,keys);
                var craft=a.Craft;
                Verify(craft.Position.Equals(b.Craft.Position)&&craft.Velocity.Equals(b.Craft.Velocity)&&
                    craft.Bank==b.Craft.Bank&&a.Pitch==b.Pitch&&a.Turn==b.Turn&&craft.Power==b.Craft.Power,"legacy state");
                Verify(a.Advance(before)==b.Advance(before)&&a.Next==b.Next&&a.Under==b.Under,"legacy crossing");
                if(!over&&!keys&&ticks+1<flight.Length){
                    var row=flight[ticks+1].Split(',');
                    float value(int n)=>float.Parse(row[n]);
                    var observed=new Vector3(value(3),value(4),value(5));
                    error=Max(error,Vector3.Distance(craft.Position,observed));
                    room=Max(room,Abs(a.Margin(survey.Height)-value(10)));
                }
                ticks++;
            }
            Verify(a.Done&&b.Upstream&&!b.Done&&b.Next==8&&b.Under!=over,"entry finish");
            Console.WriteLine($"Legacy {(over?"over":"under")} {(keys?"keys":"axis")} exact across {ticks} steps.");
            if(!over&&!keys){
                Console.WriteLine($"Observed 0.1.23/through {flight.Length-1} steps; max positional error {error:F6} m, margin error {room:F6} m.");
                Verify(ticks+1==flight.Length&&error<.03f&&room<.04f,"export parity");
            }
        }

        // Synthetic segment/unit fixtures only, never used for the flight records.
        static void GateBoundaries(bool outer)
        {
            var t=new HeadwaterTrack();t.Reset(false);
            for(int n=0;n<HeadwaterTrack.Count;n++){
                var target=t.Target;
                var gate=t.Choice&&outer?HeadwaterTrack.Gate(n-8,true):target;
                var e=gate.Centre;
                var d=gate.Forward*.3f;
                Verify(t.Next==n&&!t.Done,"gate order");
                Verify(gate.Cross(e-d,e+d,out var cross)&&Vector3.Distance(cross,e)<.005f,"forward crossing");
                Verify(!gate.Cross(e+d,e-d,out _)&&!gate.Cross(e,e+d,out _)&&!gate.Cross(e,e,out _),"backward or repeated");
                Verify(!gate.Inside(gate.Centre+(gate.Width+.02f)*gate.Right),"lateral overrun");
                Verify(!gate.Inside(new Vector3(e.x,gate.Floor-.02f,e.z))&&!gate.Inside(new Vector3(e.x,gate.Ceiling+.02f,e.z)),"vertical overrun");
                if(n>=19&&n<=21){
                    var primary=HeadwaterTrack.Gate(n-8);
                    var high=HeadwaterTrack.Gate(n-8,true);
                    Verify(Abs(primary.Lead(high.Centre))<.001f&&Vector3.Dot(primary.Forward,high.Forward)>.9999f,"unequal split plane");
                    Verify(Abs(primary.Across(high.Centre))>primary.Width+high.Width,"overlapping fork");
                    if(n>19){
                        var wrong=outer?primary:high;
                        t.Craft.Position=wrong.Centre+d;
                        Verify(t.Advance(wrong.Centre-d)==AirTrack.Transit.Outside&&t.Next==n,"jumping branches");
                    }
                }
                if(n+1<HeadwaterTrack.Count){
                    var later=n+1<8?AirTrack.Gates[n+1]:HeadwaterTrack.Gate(n+1-8,outer);
                    t.Craft.Position=later.Centre+later.Forward*.2f;
                    Verify(t.Advance(later.Centre-later.Forward*.2f)!=AirTrack.Transit.Through&&t.Next==n,"skipped gate");
                }
                t.Craft.Position=e-d;
                Verify(t.Advance(e+d)==AirTrack.Transit.None&&t.Next==n,"reverse accepted");
                var miss=e-gate.Right*(gate.Width+8);
                t.Craft.Position=miss+d;
                Verify(t.Advance(miss-d)==AirTrack.Transit.Outside&&t.Next==n,"outside accepted");
                t.Craft.Position=e+d;
                Verify(t.Advance(e-d)==AirTrack.Transit.Through&&t.Next==n+1,"forward rejected");
                Verify(t.Advance(e-d)==AirTrack.Transit.None&&t.Next==n+1,"duplicate accepted");
                Verify(t.Outer==(n>=19&&outer),"fork selection");
            }
            Verify(t.Done&&t.Progress==HeadwaterTrack.Length,"not finished");
            var pos=t.Craft.Position;
            t.Fly(dt,1,1,1,0,false);
            Verify(t.Craft.Position.Equals(pos),"moved after finish");
            t.Reset(false);
            Verify(t.Next==0&&!t.Upstream&&!t.Outer&&!t.Under&&t.Craft.Position.Equals(AirTrack.Start),"restart");
        }
        static void Route()
        {
            using var stations=new StreamWriter(Path.Combine(outDir,"stations.csv"));
            stations.WriteLine("id,s,branch,x,y,z,nx,nz,width,floor,ceiling,level");
            for(int n=0;n<HeadwaterTrack.Count;n++){
                for(int j=0;j<=1;j++){
                    if(j==1&&(n<19||n>21))continue;
                    var gate=n<8?AirTrack.Gates[n]:HeadwaterTrack.Gate(n-8,j==1);
                    var p=gate.Centre;
                    float s=n<8?p.z-AirTrack.StartZ:HeadwaterTrack.Stations[n-8];
                    float water=n<8?LakeShore.Surface(p.x,p.z):HeadwaterLine.Level(s);
                    stations.WriteLine($"{n+1},{s},{j},{p.x:F3},{p.y:F3},{p.z:F3},{gate.Forward.x:F4},{gate.Forward.z:F4},{gate.Width:F1},{gate.Floor:F1},{gate.Ceiling:F1},{water:F2}");
                }
            }
            using var guide=new StreamWriter(Path.Combine(outDir,"spine.csv"));
            guide.WriteLine("s,x,y,z,highX,highY,highZ,water,width");
            float meter=HeadwaterLine.Join,upper=meter,oldLevel=0;
            for(int s=(int)HeadwaterLine.Join;s<=HeadwaterLine.End;s++){
                var a=HeadwaterLine.Centre(s);var b=HeadwaterLine.Centre(s,true);
                float level=HeadwaterLine.Level(s);
                Verify(a.x>=-4000&&b.x<800&&a.z>=1600&&b.z<11500,"envelope");
                Verify(level>=oldLevel,"reversed flow");
                if(s>HeadwaterLine.Join){
                    var d=a-HeadwaterLine.Centre(s-1);
                    var e=b-HeadwaterLine.Centre(s-1,true);
                    meter+=Sqrt(d.x*d.x+d.z*d.z);upper+=Sqrt(e.x*e.x+e.z*e.z);
                }
                if(s%5==0||s==HeadwaterLine.Join)
                    guide.WriteLine($"{s},{a.x:F2},{a.y:F2},{a.z:F2},{b.x:F2},{b.y:F2},{b.z:F2},{level:F2},{HeadwaterLine.HalfWidth(s):F2}");
                oldLevel=level;
            }
            Console.WriteLine($"Reference length={HeadwaterTrack.Length}m, including {HeadwaterLine.Join}m original; horizontal legacy+main {meter:F1}, legacy+outer {upper:F1}.");
            foreach(float x in new[]{-820,-750,-580,805,1782})
            for(int z=-800;z<=11360;z+=20)
                if(x>800||z<4100)Verify(HeadwaterValley.Sculpt(x,z,542.54f)==542.54f,"protected slope changed");
            float seam=0;
            for(int i=-16;i<=16;i++){
                float f=i/16f,z=1940;
                float x=27*Sin(z*.0104f)+5*Sin(z*.026f);
                float width=45+15*Sin(z*.0086f)+11*Sin(z*.021f)+5*Sin(z*.041f);
                var p=new Vector3(x+f*(width+6),LakeShore.Surface(x,z),z);
                seam=Max(seam,Vector3.Distance(p,HeadwaterLine.Sheet(HeadwaterLine.Seam,f)));
            }
            int triangles=0;
            for(float s=HeadwaterLine.Seam+10;s<=HeadwaterLine.Source;s+=10)
            for(int i=-4;i<4;i++){
                var a=HeadwaterLine.Sheet(s-10,i/4f);
                var b=HeadwaterLine.Sheet(s,i/4f);
                var c=HeadwaterLine.Sheet(s,(i+1)/4f);
                var d=HeadwaterLine.Sheet(s-10,(i+1)/4f);
                Verify(Vector3.Cross(b-a,c-a).y>0&&Vector3.Cross(c-a,d-a).y>0,"water winding");
                triangles+=2;
            }
            Console.WriteLine($"Water 33-point seam max error={seam:F6} m; {triangles} positive triangles at 10m x 8.");
            Verify(seam<.001f,"water seam");
        }
    }
}
