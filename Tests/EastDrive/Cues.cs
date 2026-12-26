using System;
using System.IO;
using static System.Math;
namespace Altitude
{
    static partial class Probe
    {
        sealed class Cues
        {
            sealed class Corner
            {
                public int first=-1,main=-1,start=-1,warning=-1;
                public float entry,whenShown,warningAt=-1;
            }
            readonly Corner[] events=new Corner[EastSigns.Count];
            float previousGas,previousBrake,previousX,maxGas,maxBrake,maxX;
            double maxAngle,maxLateral,minHeight=100,maxRange;
            public Cues()
            {
                for(int i=0;i<events.Length;i++){
                    events[i]=new Corner();
                    var sign=EastSigns.At(i);
                    float degrees=(path.Bearing(sign.End)-path.Bearing(sign.Start))*180/(float)PI;
                    if(Sign(degrees)!=sign.Direction||sign.Kph%5!=0||sign.Kph<50||sign.Kph>120||
                       sign.Show>=sign.Start||sign.Clear>=sign.End||sign.Start>=sign.Clear)
                        throw new Exception("sign fields");
                    if(i>0&&sign.Show<EastSigns.At(i-1).Show)throw new Exception("early unannounced bend");
                    if(i>1&&sign.Show<EastSigns.At(i-2).Clear)throw new Exception("three visible signs");
                }
            }

            // Geometry-only check. A ray from the nominal driver's eye to the
            // observed midpoint should remain within the paved corridor. Does
            // not test rendered visibility, rain, scenery or the player's camera.
            void CheckCorridor(RallyCar car)
            {
                float s=car.S,look=Max(9,Min(30,.72f*car.Speed));
                float a=EastRoute.Offset+4*(float)Floor((s+look-EastRoute.Offset)*.25);
                var eye=path.Point(s,car.Offset,1.25f);
                var first=path.Point(a,0,.62f);
                var second=path.Point(a+4,0,.62f);
                var end=first+(second-first)*((s+look-a)*.25f);
                var ray=end-eye;
                double yaw=path.Bearing(s)+car.Heading;
                double u=ray.x*Sin(yaw)+ray.z*Cos(yaw);
                double v=ray.x*Cos(yaw)-ray.z*Sin(yaw);
                maxAngle=Max(maxAngle,Abs(Atan2(v,u)*180/PI));
                maxRange=Max(maxRange,look);
                for(int i=1;i<30;i++){
                    float t=i/30f;
                    float d=s+t*look;
                    var point=eye+ray*t;
                    var delta=point-path.Point(d);
                    double bearing=path.Bearing(d);
                    double offset=delta.x*Cos(bearing)-delta.z*Sin(bearing);
                    double above=delta.y+offset*path.Bank(d);
                    maxLateral=Max(maxLateral,Abs(offset));
                    minHeight=Min(minHeight,above);
                }
            }

            public void Observe(int tick,RallyCar car,Axes a)
            {
                if(tick>0){
                    maxGas=Max(maxGas,Abs(previousGas-a.Gas));
                    maxBrake=Max(maxBrake,Abs(previousBrake-a.Brake));
                    maxX=Max(maxX,Abs(previousX-a.Turn));
                }
                previousGas=a.Gas;previousBrake=a.Brake;previousX=a.Turn;
                CheckCorridor(car);
                float s=car.S;
                // Check the actual public sign reader against a linear list of every
                // marker still visible at this tick, including overlapping previews.
                int count=0;
                for(int i=0;i<events.Length;i++){
                    var sign=EastSigns.At(i);
                    if(s<sign.Show)break;
                    if(s>=sign.Clear)continue;
                    if(!EastSigns.Read(s,out var requested,count)||requested.Index!=i)
                        throw new Exception("missing HUD sign");
                    var e=events[i];
                    if(e.first<0){e.first=tick;e.whenShown=car.Speed*3.6f;}
                    if(count==0&&e.main<0)e.main=tick;
                    if(e.start<0&&s>=sign.Start){e.start=tick;e.entry=car.Speed*3.6f;}
                    if(e.warning<0&&s<sign.Start&&sign.Brake(s,car.Speed)){
                        e.warning=tick;e.warningAt=sign.Distance(s);
                    }
                    count++;
                }
                if(count>2||EastSigns.Read(s,out _,count))throw new Exception("unexpected sign");
            }

            public void Finish(){
                using var rows=new StreamWriter(FileFor("signs.csv"));
                rows.WriteLine("id,start,end,direction,level,kph,hairpin,tightens,show,clear,leadMetres,leadSeconds,mainSeconds,shownKph,entryKph,brakeMetres,brakeSeconds,brakeInPreview");
                int preview=0,warningCount=0,sharp=0;
                double minLead=double.MaxValue,minSharp=double.MaxValue,minPrimary=double.MaxValue;
                for(int i=0;i<events.Length;i++){
                    var sign=EastSigns.At(i);var e=events[i];
                    if(e.first<0||e.main<e.first||e.start<e.main)throw new Exception("missing marker crossing");
                    bool early=e.warning>=0&&e.warning<e.main;
                    float lead=(e.start-e.first)*dt,primary=(e.start-e.main)*dt;
                    minPrimary=Min(minPrimary,primary);minLead=Min(minLead,lead);
                    if(sign.Kph<=65){minSharp=Min(minSharp,lead);sharp++;}
                    if(e.warning>=0)warningCount++;
                    if(early)preview++;
                    float when=e.warning>=0?(e.start-e.warning)*dt:-1;
                    rows.WriteLine($"{i+1},{sign.Start},{sign.End},{(sign.Direction<0?"L":"R")},{sign.Level},{sign.Kph},{(sign.Hairpin?1:0)},{(sign.Tightens?1:0)},{sign.Show},{sign.Clear},{sign.Start-sign.Show},{lead:F3},{primary:F3},{e.whenShown:F2},{e.entry:F2},{e.warningAt:F2},{when:F2},{(early?1:0)}");
                }
                Console.WriteLine($"Visible signs={events.Length} min lead={minLead:F2}s main-only minimum={minPrimary:F2}s. <=65 km/h n={sharp} min lead={minSharp:F2}s. {preview}/{warningCount} first braking cues shown in secondary slot.");
                Console.WriteLine($"Largest axis changes at 120 Hz: steer={maxX:F4} gas={maxGas:F4} brake={maxBrake:F4}");
                Console.WriteLine($"Pilot observation geometry only: peak preview={maxRange:F2}m bearing={maxAngle:F2}° ray abs offset={maxLateral:F2}m min height={minHeight:F2}m");
                if(maxX>.03f||maxGas>.075f||maxBrake>.075f)throw new Exception("command impulse");
                if(maxAngle>30||minHeight<.10||maxLateral>4.8)throw new Exception("hidden midpoint");
            }
        }
    }
}
