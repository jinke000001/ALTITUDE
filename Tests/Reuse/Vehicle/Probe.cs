using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEditor.SceneManagement;
using Stopwatch=System.Diagnostics.Stopwatch;

namespace Altitude.Reuse
{
    public struct Pose
    {
        public float S,Offset,Height,Speed,Heading,Pitch,Roll,Slip,WheelAngle;
        public int Contacts;
    }
    readonly struct Keys
    {
        public readonly int Turn,Gas,Brake;
        public Keys(int x,int gas,int brake){
            if(x < -1 || x>1 || gas<0 || brake<0 || gas+brake>1)throw new ArgumentException("Not a digital key");
            Turn=x;Gas=gas;Brake=brake;
        }
    }

    public static class Probe
    {
        public const float Dt=1f/120;
        enum Motor { Baseline, R24, Arcade, ArcadeR24 }
        sealed class Test
        {
            public readonly string Name;
            public readonly float Start;
            public readonly float? Grade;
            public readonly List<Keys> Axes=new List<Keys>();
            public float TargetSpeed;
            public int Period,Delay;
            public double Look,Band;
            public bool Quick;
            public static Test Live(string name,float start,int period,int delay,double look,double band,bool quick=false)
                =>new Test(name,start){Period=period,Delay=delay,Look=look,Band=band,Quick=quick};
            public int Count=>Period>0?(Start==0?125:54)*120:Axes.Count;
            public Test(string name,float start=0,float? grade=null){Name=name;Start=start;Grade=grade;}
            public Test Hold(int n,int x,int gas,int brake){
                var button=new Keys(x,gas,brake);
                for(int i=0;i<n;i++)Axes.Add(button);
                return this;
            }
            public static Test Tape(string name,float start)
            {
                var trial=new Test(name,start);
                string input=Path.Combine(Application.dataPath,"Inputs",name+".csv");
                var rows=File.ReadAllLines(input);
                if(rows[0]!="ticks,turn,gas,brake")throw new InvalidDataException(input);
                for(int i=1;i<rows.Length;i++){
                    string[] row=rows[i].Split(',');
                    int n=int.Parse(row[0]);
                    if(n<1 || n>18000 || row.Length!=4 || n<12&&i<rows.Length-1)throw new InvalidDataException(input);
                    trial.Hold(n,int.Parse(row[1]),int.Parse(row[2]),int.Parse(row[3]));
                }
                return trial;
            }
        }

        static Test[] Cases() => new[]{
            new Test("down",0,-.08f).Hold(336,0,1,0).Hold(624,0,0,1),
            new Test("up",0,.08f).Hold(336,0,1,0).Hold(624,0,0,1),
            new Test("reverse",0,0).Hold(360,0,1,0).Hold(30,1,0,0).Hold(48,-1,0,0).Hold(60,0,0,0).Hold(462,0,0,1),
            new Test("equalDown",0,-.08f){TargetSpeed=16}.Hold(600,0,0,1),
            new Test("equalUp",0,.08f){TargetSpeed=16}.Hold(600,0,0,1),
            new Test("equalReverse",0,0){TargetSpeed=17.8f}.Hold(30,1,0,0).Hold(48,-1,0,0).Hold(60,0,0,0).Hold(462,0,0,1),
            Test.Tape("pairA",1190),Test.Tape("pairB",1190),Test.Tape("routeA",0),Test.Tape("routeB",0),
            Test.Live("liveFast",1190,12,0,.62,.65),
            Test.Live("liveDelayed",1190,16,12,.62,.65),
            Test.Live("liveSlow",1190,20,12,.76,1),
            Test.Live("liveQuick",1190,16,12,.62,.65,true),
            Test.Live("liveRoute",0,16,12,.62,.65)
        };
        static string Arg(string key,string fallback)
        {
            var args=Environment.GetCommandLineArgs();int i=Array.IndexOf(args,key);
            return i>=0&&i+1<args.Length?args[i+1]:fallback;
        }

        public static void Run()
        {
            CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
            var project=Directory.GetParent(Application.dataPath).FullName;
            if(!File.Exists(Path.Combine(project,"ALTITUDE-PROBE.txt"))||!Application.isBatchMode)
                throw new InvalidOperationException("Only run from the dedicated vehicle batch project.");
            var outDir=Path.Combine(project,"Results",DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"));
            Directory.CreateDirectory(outDir);
            bool render=Arg("-vehicleRender","0")=="1"&&SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null;
            int repeats=Mathf.Clamp(int.Parse(Arg("-vehicleRepeats","2")),1,5);
            Debug.Log($"VEHICLE BEGIN {Application.unityVersion} output={outDir} render={render} repeats={repeats}");
            var previous=Physics.simulationMode;
            float initialDt=Time.fixedDeltaTime;
            try{
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                Physics.simulationMode=SimulationMode.Script;
                Time.fixedDeltaTime=Dt;
                using var summary=new StreamWriter(Path.Combine(outDir,"summary.csv"));
                using var trace=new StreamWriter(Path.Combine(outDir,"trace.csv"));
                summary.AutoFlush=true;
                summary.WriteLine("case,engine,repeat,status,steps,time_s,final_s,final_kmh,max_kmh,max_heading_deg,max_slip_deg,max_roll_deg,max_offset_m,near_rail_events,last_pair_events,front_left_kmh,front_right_kmh,exit_kmh,heading_response_ms,reversal_ms,brake_start_kmh,stop_time_s,stop_distance_m,hold_last_1s_m,airborne_ticks,step_mean_us,step_p95_us,driver,start_kmh,key_changes,minimum_hold,native_hits");
                trace.WriteLine("case,engine,tick,turn,gas,brake,s_m,offset_m,speed_kmh,heading_deg,slip_deg,pitch_deg,roll_deg,wheel_angle_deg,height_m,contacts,near_rail");
                foreach(var trial in Cases()){
                    using var road=new TrialRoad(trial.Grade,render);
                    for(int pass=1;pass<=repeats;pass++)
                    foreach(Motor kind in Enum.GetValues(typeof(Motor)))
                        Measure(trial,road,kind,pass,summary,trace,outDir,render&&pass==1);
                }
                Debug.Log("VEHICLE COMPLETE "+outDir);
            }finally{
                Display.Cleanup();
                Physics.simulationMode=previous;
                Time.fixedDeltaTime=initialDt;
            }
        }

        static void Measure(Test test,TrialRoad road,Motor kind,int pass,TextWriter summary,TextWriter trace,string outDir,bool render)
        {
            var car=kind==Motor.Baseline?new RallyCar():null;
            var next=kind==Motor.R24?new RallyCar24():null;
            car?.Reset(test.Start);next?.Reset(test.Start);
            using var rig=(car==null&&next==null)?new ArcadeProbe(road,test.Start,kind==Motor.ArcadeR24):null;
            using var display=new Display(road,render);
            var p=rig==null?new Pose{S=test.Start}:rig.Read();
            var observer=test.Period>0?new Observer(test.Period,test.Delay,test.Look,test.Band,test.Quick):null;
            int lastChange=0,changes=0,minimum=int.MaxValue;
            Keys old=default;
            string driver=observer!=null?"feedback":test.TargetSpeed>0?"speed_matched":"fixed";
            int firstTurn=test.Name=="reverse"?360:test.Name=="equalReverse"?0:-1;
            float top=0,peakHeading=0,peakSlip=0,peakRoll=0,maxOffset=0,left=-1,right=-1,exit=-1;
            float stopTime=-1,stopDist=-1,brakeStart=-1,brakeSpeed=-1,lo=float.PositiveInfinity,hi=float.NegativeInfinity;
            int touch=0,rearPair=0,airborne=0,steps=0,standing=0,brakeTick=-1,wall=0,first=-1,reverse=-1;
            long total=0;
            void Step(Keys a) {
                if(car!=null){
                    float s=car.S;
                    car.Bank=road.Bank(s);
                    car.Step(Dt,a.Turn,a.Gas,a.Brake,true,road.Curvature(s),road.Grade(s),EchoRoute.Width);
                    p=new Pose{S=car.S,Speed=car.Speed,Offset=car.Offset,Heading=car.Heading,Slip=car.Slip,Pitch=car.Pitch,Roll=car.Roll,WheelAngle=car.WheelAngle,Contacts=-1};
                }else if(next!=null){
                    float s=next.S;
                    next.Bank=road.Bank(s);
                    next.Step(Dt,a.Turn,a.Gas,a.Brake,true,road.Curvature(s),road.Grade(s),EchoRoute.Width);
                    p=new Pose{S=next.S,Speed=next.Speed,Offset=next.Offset,Heading=next.Heading,Slip=next.Slip,Pitch=next.Pitch,Roll=next.Roll,WheelAngle=next.WheelAngle,Contacts=-1};
                }else{
                    rig.Step(a);
                    p=rig.Read();
                }
            }
            // Equalize speed by driving the same straight with throttle held.
            // No velocity injection or control-state reset at the measurement gate.
            if(test.TargetSpeed>0){
                for(int n=0;n<1200&&p.Speed<test.TargetSpeed;n++)Step(new Keys(0,1,0));
                if(Mathf.Abs(p.Speed-test.TargetSpeed)>.2f)throw new Exception("Speed gate "+test.Name+" "+kind+" "+p.Speed);
            }
            float startKmh=p.Speed*3.6f,initialHeading=p.Heading;
            var costs=new List<long>(test.Count);
            string status=observer!=null?"timeout":test.Grade.HasValue?"done":"tape_end";
            int shot=0;
            for(int i=0;i<test.Count;i++){
                Keys a=observer!=null?observer.Read(p,i):test.Axes[i];
                if(i>0 && (a.Turn!=old.Turn || a.Gas!=old.Gas || a.Brake!=old.Brake)){
                    minimum=Mathf.Min(minimum,i-lastChange);lastChange=i;changes++;
                    if(minimum<12)throw new Exception("Illegal command switch");
                }
                old=a;
                var prev=p;
                if(a.Brake>0&&brakeTick<0){brakeTick=i;brakeStart=prev.S;brakeSpeed=prev.Speed*3.6f;}
                long stamp=Stopwatch.GetTimestamp();
                Step(a);
                long cost=Stopwatch.GetTimestamp()-stamp;
                if(i>=24){costs.Add(cost);total+=cost;}
                steps++;
                if(float.IsNaN(p.S+p.Speed+p.Heading+p.Height)||float.IsInfinity(p.S+p.Speed+p.Heading+p.Height))
                    throw new ArithmeticException("Non-finite pose "+test.Name+"/"+kind+"/"+i);
                display.Update(p,rig,i==0);
                float x=Mathf.Abs(p.Offset);
                float reach=x+Mathf.Abs(Mathf.Cos(p.Heading))+2.1f*Mathf.Abs(Mathf.Sin(p.Heading));
                bool near=reach>=EchoRoute.Width-.06f;
                int side=p.Offset>=0?1:-1;
                if(near&&wall!=side){
                    touch++;
                    if(p.S>=1252&&p.S<1479)rearPair++;
                    wall=side;
                }
                if(reach<EchoRoute.Width-.35f)wall=0;
                if(p.Contacts==0)airborne++;
                if(firstTurn>=0){
                    if(i>=firstTurn&&first<0&&p.Heading-initialHeading>.1f*Mathf.Deg2Rad)first=1+i-firstTurn;
                    if(i>=firstTurn+30&&reverse<0&&p.Heading<prev.Heading)reverse=1+i-firstTurn-30;
                }
                if(!test.Grade.HasValue){
                    if(left<0&&prev.S<1252&&p.S>=1252)left=p.Speed*3.6f;
                    if(right<0&&prev.S<1363&&p.S>=1363)right=p.Speed*3.6f;
                    if(exit<0&&prev.S<EchoRoute.ExitTrap&&p.S>=EchoRoute.ExitTrap)exit=p.Speed*3.6f;
                    if(render&&test.Name=="liveDelayed"&&shot<3&&p.S>=1252+shot*108){
                        display.Capture(Path.Combine(outDir,$"{test.Name}-{kind}-{shot}.png"));shot++;
                    }
                } else if(brakeTick>=0){
                    standing=p.Speed<.1f?standing+1:0;
                    if(standing==12&&stopTime<0){
                        stopTime=(i+1-brakeTick-11)*Dt;stopDist=p.S-brakeStart;
                    }
                    if(i>=test.Count-120){lo=Mathf.Min(lo,p.S);hi=Mathf.Max(hi,p.S);}
                }
                top=Mathf.Max(top,p.Speed);
                maxOffset=Mathf.Max(maxOffset,x);
                peakHeading=Mathf.Max(peakHeading,Mathf.Abs(p.Heading));
                peakRoll=Mathf.Max(peakRoll,Mathf.Abs(p.Roll));
                if(p.Speed>5)peakSlip=Mathf.Max(peakSlip,Mathf.Abs(p.Slip));
                if(pass==1&&(i%6==0||i==test.Count-1))trace.WriteLine($"{test.Name},{kind},{i},{a.Turn},{a.Gas},{a.Brake},{p.S:F4},{p.Offset:F4},{p.Speed*3.6f:F4},{p.Heading*Mathf.Rad2Deg:F3},{p.Slip*Mathf.Rad2Deg:F3},{p.Pitch*Mathf.Rad2Deg:F3},{p.Roll*Mathf.Rad2Deg:F3},{p.WheelAngle*Mathf.Rad2Deg:F3},{p.Height:F4},{p.Contacts},{(near?1:0)}");
                if(p.S>=EchoRoute.Length){status="finish";break;}
                if(x>6||Mathf.Abs(p.Height)>2||p.S<test.Start-9){status="off_road";break;}
                if(Mathf.Abs(p.Roll)>Mathf.PI*.55f){status="rollover";break;}
            }
            double mean=costs.Count==0?-1:total*1e6/Stopwatch.Frequency/costs.Count;
            costs.Sort();
            double p95=costs.Count==0?-1:costs[(int)((costs.Count-1)*.95)]*1e6/Stopwatch.Frequency;
            float hold=float.IsInfinity(lo)?-1:hi-lo;
            if(test.Grade.HasValue&&firstTurn<0&&status=="done"&&(stopTime<0||hold>.05f))status="failed_hold";
            if(render&&test.Name=="liveDelayed"&&shot<3)display.Capture(Path.Combine(outDir,$"{test.Name}-{kind}-end.png"));
            int nativeHits=car?.Hits??next?.Hits??-1;
            summary.WriteLine($"{test.Name},{kind},{pass},{status},{steps},{steps*Dt:F5},{p.S:F5},{p.Speed*3.6:F3},{top*3.6:F3},{peakHeading*Mathf.Rad2Deg:F2},{peakSlip*Mathf.Rad2Deg:F2},{peakRoll*Mathf.Rad2Deg:F2},{maxOffset:F4},{touch},{rearPair},{left:F2},{right:F2},{exit:F2},{(first<0?-1:first*Dt*1000):F2},{(reverse<0?-1:reverse*Dt*1000):F2},{brakeSpeed:F2},{stopTime:F3},{stopDist:F3},{hold:F4},{(rig==null?-1:airborne)},{mean:F4},{p95:F4},{driver},{startKmh:F3},{changes},{(minimum==int.MaxValue?-1:minimum)},{nativeHits}");
            Debug.Log($"VEHICLE {test.Name}/{kind} pass={pass} {status} s={p.S:F1} nearRail={touch} stepUs={mean:F2}");
        }
    }
}
