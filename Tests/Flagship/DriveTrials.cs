using System;
using Altitude;
using static System.Math;
namespace Altitude.Tests
{
    static class DriveTrials
    {
        const float Dt=1f/120;
        static int errors;
        static void Check(bool ok,string msg)
        {
            if(!ok){errors++;Console.WriteLine("FAIL "+msg);}
        }
        static void Attempts()
        {
            var d=new DriftRun();
            float s=0;
            void Travel(int steps,float angle,float speed=18){
                for(int i=0;i<steps;i++)d.Step(Dt,s+=Dt*speed,speed,angle,0);
            }
            Travel(480,4);
            for(int i=0;i<360;i++)d.Step(Dt,s,22,25,0);
            Check(d.Pending==0&&d.Score==0,"gentle and stationary");
            Travel(60,-17);
            Check(d.Sliding&&d.Pending>0&&d.Chain==1,"trigger");
            Travel(42,0);Travel(84,15);
            Check(d.Chain==2&&d.Pending>0,"combo");
            d.Step(Dt,s,22,14,.07f);
            Check(!d.Sliding&&d.Pending==0&&d.Score==0,"impact");
            Check(d.BestChain==0&&d.Longest==0,"impact must not set clean distance or combo");
            Travel(92,18);d.Break();Travel(180,0);
            Check(d.Score==0&&!d.Sliding,"rescue clears pending");
            Travel(72,-18);Travel(42,0);Travel(66,15);Travel(180,0);
            int score=d.Score;
            Check(score>0&&d.Pending==0&&d.BestChain==2&&d.Longest>9,"clean bank");
            d.Break();s-=8;
            Travel(50,-16);Travel(180,0);
            Check(d.Score==score,"no repeated points on rescued distance");
            Travel(60,17);Travel(4,68);
            Check(d.Score==score&&d.Pending==0,"spin cancels");
            Travel(60,17);int remain=d.Pending;
            d.Finish();d.Finish();Travel(180,22);
            Check(remain>0&&d.Score==score+remain&&d.Pending==0,"finish closes once");
            d.Reset();
            Check(d.Score==0&&d.BestChain==0&&d.Longest==0,"retry");
            Console.WriteLine($"score test combo={score} finishBonus={remain}");
        }
        static float Curve(int side,bool pull,float speed=22)
        {
            var car=new RallyCar();car.Reset();
            for(int k=0;car.Speed<speed&&k<3600;k++)car.Step(Dt,0,1,0,false,0,0,10000);
            Check(car.Speed>=speed,"initial speed");
            float peak=0;
            for(int j=0;j<240;j++){
                car.Handbrake=pull&&j<40;
                car.Step(Dt,j<47?side:0,.66f,0,false,0,0,10000);
                peak=Max(peak,Abs(car.Slip)*180/(float)PI);
            }
            Console.WriteLine($"pull={pull} side={side} speed={speed} peak={peak:F3} final={car.Slip*180/PI:F3}");
            Check(float.IsFinite(peak)&&peak<42&&Abs(car.Slip)<.09f,"catch "+side+" "+speed);
            car.Handbrake=true;car.ClearInput();Check(!car.Handbrake,"clear");
            car.Handbrake=true;car.Reset();Check(!car.Handbrake,"reset");
            return peak;
        }
        static float Stage(float begin,float end,float steer,float until=EchoRoute.Length,bool coupe=false)
        {
            var car=new RallyCar{Coupe=coupe};var d=new DriftRun();car.Reset();
            float lean=0;
            float peak=0,at=0,xmax=0;
            int i=0;
            for(;car.S<until&&i<14000;i++){
                EchoPilot.Read(car,out var turn,out var gas,out var brake);
                bool pull=car.S>=begin&&car.S<end;
                car.Handbrake=pull;
                if(pull)turn=steer;
                car.Bank=EchoRoute.Bank(car.S);
                car.Step(Dt,turn,gas,brake,false,EchoRoute.Curvature(car.S),EchoRoute.Grade(car.S),EchoRoute.Width);
                float angle=car.Slip*180/(float)PI;
                d.Step(Dt,car.S,car.Speed,angle,car.Impact);
                if(Abs(angle)>peak){peak=Abs(angle);at=(i+1)*Dt;}
                xmax=Max(xmax,Abs(car.Offset));lean=Max(lean,Abs(car.Roll));
            }
            d.Finish();
            Console.WriteLine($"coupe={coupe} lean={lean*180/PI:F2} window={begin}-{end} input={steer} max={peak:F1} at={at:F3} x={xmax:F2} t={i*Dt:F2} hits={car.Hits} pts={d.Score} length={d.Longest:F2}");
            if(until==EchoRoute.Length)Check(car.S>=until&&car.Hits==0&&(begin<0||d.Score>0)&&car.Coupe==coupe,"clean road "+begin);
            return lean;
        }
        static int Main(string[] args)
        {
            if(args.Length==1&&args[0]=="sweep"){
                foreach(float s in new[]{29,34,39,44,49,54,59,64})
                foreach(float span in new[]{4,5,6,7,8,9,10})
                foreach(float steer in new[]{.72f,1f})Stage(s,s+span,steer,135);
                return 0;
            }
            AirTrials.Run();AirframeTrials.Run();FlightComparison.Run();
            if(args.Length==1&&args[0]=="air")return 0;
            Attempts();
            foreach(float speed in new[]{12f,22f,38f}){
                float a=Curve(1,false,speed),b=Curve(1,true,speed);
                Check(Abs(b-Curve(-1,true,speed))<.001&&b>(speed<15?5:9)&&b>a,"mirror and increased rotation "+speed);
            }
            Check(Curve(0,true)<.001f,"straight");
            float stock=Stage(-1,-1,0), r2=Stage(-1,-1,0,coupe:true);
            Check(r2<stock*.9f,"reduced R2 body roll");
            Stage(39,48,1);Stage(39,48,1,coupe:true);
            return errors;
        }
    }
}
