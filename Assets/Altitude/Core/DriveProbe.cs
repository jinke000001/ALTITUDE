using System;
using static System.Math;

namespace Altitude
{
    // Closed-loop driving trial. Only affects an opt-in automatic run.
    // Compare models using the same driver and observations, not a frozen
    // steering trace once the car has moved away from its original path.
    sealed class DriveProbe
    {
        readonly EastDriver eyes;
        readonly Axes[] queue;
        readonly bool keys;
        readonly int period;
        readonly float preview, pace, band;
        Axes intent, applied;

        public static DriveProbe Begin(RunEvidence log,IRoadLine road)
        {
            if(RunEvidence.Arg("-altDriveProbe")!="1")return null;
            if(log.Run==1)StepTest(log);
            return new DriveProbe(log,road);
        }
        DriveProbe(RunEvidence log,IRoadLine road)
        {
            eyes=new EastDriver(road);
            int i=log.Run-1;
            keys=(i&1)==0;
            bool early=(i&2)!=0, quick=(i&4)!=0;
            int lag=(i&8)!=0?18:10;
            period=keys?(quick?13:17):(quick?6:10);
            preview=early?.81f:.65f;
            pace=(i&16)!=0?1.10f:1;
            band=(i&32)!=0?.45f:.74f;
            queue=new Axes[lag+1];
            log.Event("drive-probe",$"synthetic keys={keys} samples={period} lag={lag} preview={preview:F2} pace={pace:F2} band={band:F2}");
        }
        public Axes Demand(int tick,RallyCar car)
        {
            if(tick%period==0){
                EastDriver.React(eyes.Observe(car,preview),out intent.Turn,out intent.Gas,out intent.Brake,keys,pace,band);
                if(!keys)intent.Turn=(float)Round(intent.Turn*16)/16;
            }
            queue[tick%queue.Length]=intent;
            var next=queue[(tick+1)%queue.Length];
            if(!keys){
                float To(float start,float end,float rate)=>start+Max(-rate/120,Min(rate/120,end-start));
                next.Turn=To(applied.Turn,next.Turn,4.25f);
                next.Gas=To(applied.Gas,next.Gas,5);
                next.Brake=To(applied.Brake,next.Brake,6);
            }
            next.Keys=keys;
            return applied=next;
        }
        // Unconstrained flat surface to distinguish a recovery from a wall
        // deflection. The timed road immediately below keeps both guard rails.
        static void StepTest(RunEvidence log)
        {
            const float dt=1f/120;
            const double degrees=180/PI;
            foreach(float target in new[]{17.8f,33f}){
                var c=new RallyCar();
                for(int n=0;n<3000&&c.Speed<target;n++)c.Step(dt,0,1,0,true,0,0,10000);
                float v=c.Speed,offset=0;
                double peak=0,slip=0,atBrake=0;
                int response=-1,reverse=-1;
                for(int t=0;t<600;t++){
                    float old=c.Heading;
                    if(t==138)atBrake=Abs(old)*degrees;
                    c.Step(dt,t<30?1:t<78?-1:0,0,t>=138?1:0,true,0,0,10000);
                    if(response<0&&c.Heading*degrees>.1)response=t+1;
                    if(reverse<0&&t>=30&&c.Heading<old)reverse=t-29;
                    offset=Max(offset,Abs(c.Offset));
                    peak=Max(peak,Abs(c.Heading)*degrees);
                    slip=Max(slip,Abs(c.Slip)*degrees);
                }
                log.Event("drive-flat",$"no_walls kmh={v*3.6f:F2} response_ticks={response} reverse_ticks={reverse} brake_deg={atBrake:F3} peak_deg={peak:F3} max_x={offset:F3} slip_deg={slip:F3}");
            }
        }
    }
}
