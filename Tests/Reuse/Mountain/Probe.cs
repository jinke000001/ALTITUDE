// MIT Mountain Game equations exercised by a local fixed-step test harness.
// Match upstream SkiMode's air input ramps and force order, omitting rocket and canopy.
// Ground uses a synthetic uniform groomed plane and a single rigid tangential frame.
// It is NOT the original Unity RiderMotor or a test of its contacts or course.
using System;
using System.IO;
using System.Globalization;
using Mountain;
using UnityEngine;
using static UnityEngine.Mathf;
using Wing=Mountain.WingsuitPhysics;
using Ski=Mountain.SkiPhysics;

sealed class SnowPlane {
    public float s,x,heading,edge,tuck,brake,slip;
    public Vector2 v=new(0,10);
    readonly SkiSettings ski=new();
    float pressure,rebound;
    const float dt=1f/120f;
    public void Step(float steer,float push,float stop,float slope) {
        var snow=SnowConditions.At(1,0,Atan(slope)*Rad2Deg,.55f);
        float cosSlope=1/Sqrt(1+slope*slope), normal=9.81f*cosSlope;
        v.y += normal*slope*dt;
        float speed=v.magnitude;
        bool braking=stop>0;
        brake=MoveTowards(brake,stop,(braking?2.8f:4.5f)*dt);
        tuck=MoveTowards(tuck,push,ski.tuckRate*dt);
        float flex=braking?0:InverseLerp(.32f,.75f,Abs(edge))*InverseLerp(7,16,speed)*
            (1-InverseLerp(ski.carveSlip,ski.skidSlip,Abs(slip)*speed));
        pressure=MoveTowards(pressure,flex,dt*(flex>pressure?2.6f:3.4f));
        bool swap=!braking && edge*steer<-.05f;
        rebound=swap && pressure>.2f?Max(rebound,.18f*pressure):Max(0,rebound-dt);
        float engage=ski.edgeEngageRate*Lerp(1.22f,1,InverseLerp(4,16,speed))*(rebound>0?1.18f:1);
        float release=ski.edgeReleaseRate*(swap?1+.38f*pressure:1);
        edge=Ski.UpdateEdge(edge,steer,engage,release,dt);
        var carve=Ski.EvaluateCarve(ski,speed,Abs(edge),normal,snow,
            hardpackLock:braking?1:1+.08f*Abs(edge),braking:braking);
        heading+=MathF.Sign(edge)*carve.YawRateDeg*(1-ski.tuckTurnPenalty*tuck)*Deg2Rad*dt;
        float c=Cos(heading),sn=Sin(heading);
        var local=new Vector2(c*v.x-sn*v.y,sn*v.x+c*v.y);
        float scrape=braking?0:Ski.SkidDeceleration(ski,Abs(local.x),edge,speed);
        float keep=braking?0:Ski.SlipRetention(ski,local.x,edge,speed);
        local=Ski.ApplyEdgeGrip(local,carve.LateralGrip,Lerp(keep,ski.skidRetention,.85f*carve.SkidFactor),dt);
        local.y=Ski.ApplyResistance(local.y,SnowConditions.KineticFriction(snow.FrictionMu,speed),
                 normal,0,Ski.BrakeDeceleration(ski,brake,speed)+scrape,dt);
        float crouch=Clamp01(.85f*Abs(edge)+.45f*InverseLerp(8,22,speed));
        float cda=Ski.StanceCdA(ski,tuck,crouch,brake);
        float rho=Ski.AirDensity(2000);
        local=Ski.ApplyAeroDrag(local,default,Ski.EffectiveDragCoeff(ski,cda,rho),Ski.PhysicalDragCoeff(cda,rho),dt);
        slip=local.magnitude<.001f?0:MathF.Atan2(local.x,local.y);
        v=new Vector2(c*local.x+sn*local.y,c*local.y-sn*local.x);
        s+=v.y*cosSlope*dt;
        x+=v.x*dt;
    }
}

static class Probe {
    static StreamWriter New(string p)=>new(File.Open(p,FileMode.CreateNew,FileAccess.Write));
    static void Require(bool condition,string test) {
        if (!condition) throw new Exception(test);
    }
    static void Wings(string file) {
        using var output=New(file);
        output.WriteLine("scenario,hz,tick,x_m,h_m,z_m,speed_mps,v_y_mps,heading_deg,bank_deg,steer,pitch");
        foreach (int hz in new[]{120,60}) {
            float dt=1f/hz;
            foreach(string name in new[]{"straight","dive","release","flare","bank","bank-left","full","full-left","pull","turn-step-only","bank25","bank30","bank35","bank40","full30","bank-neg30","full-neg30","modest-pull","subtle-lean","subtle-lean30","dive55","release55","flare55"}) {
                float edge=0,throttle=0,bank=0,rate=0;
                Vector3 pos=new(0,900,0),v=new(0,-14,37),wind=default;
                for(int i=0;i<12*hz;i++) {
                    float t=i*dt;
                    float steer=t>=2 && t<3? name switch {
                        "bank" or "bank25" or "bank30" or "bank35" or "bank40"=>.55f,
                        "bank-left" or "bank-neg30"=>-.55f,"full" or "full30"=>1,"full-left" or "full-neg30"=>-1,
                        "subtle-lean" or "subtle-lean30"=>.12f,"turn-step-only"=>.55f,_=>0}:0;
                    float pitch=name switch {
                        "dive" or "dive55" when t>=2=>-1,
                        "release" or "flare" or "release55" or "flare55" when t>=2 && t<4=>-1,
                        "flare" or "flare55" when t>=4 && t<4.8f=>1,
                        "pull" or "modest-pull" when t>=2 && t<3=>1,
                        _=>0
                    };
                    edge=MoveTowards(edge,steer,5.5f*dt);
                    throttle=MoveTowards(throttle,-pitch,8f*dt);
                    Wing.Roll(ref bank,ref rate,edge*Wing.MostBank,dt);
                    v=Wing.Step(v,wind,throttle,bank,dt);
                    float noseGain=name.EndsWith("55")||name=="modest-pull"?.55f:1f;
                    v=Wing.Nose(v,throttle,dt*noseGain,wind);
                    float pull=Max(0,-throttle);
                    v=Wing.Brake(v,pull*Lerp(1,.12f,InverseLerp(25,70,pos.y)),dt,wind);
                    float turnGain=name switch {
                        "turn-step-only"=>0,
                        "bank25"=>.25f,"bank35"=>.35f,"bank40"=>.40f,
                        _ when name.EndsWith("30")=>.30f,_=>1f };
                    v=Wing.Turn(v,bank,dt*turnGain,wind,pull);
                    pos+=v*dt;
                    float heading=MathF.Atan2(v.x,v.z)*Rad2Deg;
                    Require(float.IsFinite(pos.sqrMagnitude) && float.IsFinite(v.sqrMagnitude),"non-finite flight");
                    output.WriteLine($"{name},{hz},{i},{pos.x:R},{pos.y:R},{pos.z:R},{v.magnitude:R},{v.y:R},{heading:R},{bank:R},{steer},{pitch}");
                }
                if(hz==120) Console.WriteLine($"flight {name,-16} h={pos.y:F2} m z={pos.z:F2} m v={v.magnitude:F2} m/s yaw={MathF.Atan2(v.x,v.z)*Rad2Deg:F2} deg");
            }
        }
    }
    static void Snow(string input,string folder) {
        using var upstream=New(Path.Combine(folder,"snow-plane.csv"));
        using var own=New(Path.Combine(folder,"snow-local.csv"));
        string header="scenario,tick,s_m,offset_m,heading_rad,speed_mps,edge,weight,slip,lift_m,lift_speed_mps,grounded,landing";
        upstream.WriteLine(header);
        own.WriteLine(header);
        var baseline=new SnowPlane();
        var local=new Altitude.SkiRun();
        int n=0;
        foreach(string line in File.ReadLines(input)) {
            if(n++==0)continue;
            string[] d=line.Split(',');
            int tick=int.Parse(d[1]);
            float A(int k)=>float.Parse(d[k]);
            if(tick==0) {
                baseline=new SnowPlane();
                local.Reset(0,0,10,0);
            }
            Require(tick==(n-2)%1440 && A(7)==0,"unexpected inputs");
            baseline.Step(A(2),A(4),A(5),A(6));
            local.Step(A(2),A(3),A(4),A(5),A(6),A(7));
            var m=baseline;
            var a=local;
            Require(float.IsFinite(m.s+m.x+m.v.magnitude+a.S+a.Offset+a.Speed),"non-finite ground");
            upstream.WriteLine($"{d[0]},{tick},{m.s:R},{m.x:R},{m.heading:R},{m.v.magnitude:R},{m.edge:R},,{m.slip:R},0,0,1,0");
            own.WriteLine($"{d[0]},{tick},{a.S:R},{a.Offset:R},{a.Heading:R},{a.Speed:R},{a.Edge:R},{a.Weight:R},{a.Slip:R},{a.Lift:R},{a.LiftSpeed:R},{(a.Grounded?1:0)},{a.Landing:R}");
            if(tick==1439) Console.WriteLine($"ski {d[0],-16} Mountain plane s={m.s:F2} x={m.x:F2} v={m.v.magnitude:F2}   local s={a.S:F2} x={a.Offset:F2} v={a.Speed:F2}");
        }
        Require(n==14401,"input count");
        foreach(float impact in new[]{3f,8f,13f})
            foreach(float angle in new[]{0f,35f,60f}) {
                float loss=Ski.LandingSpeedLoss(new SkiSettings(),impact,angle,18);
                bool crash=Ski.IsCrashLanding(new SkiSettings(),angle,18,impact);
                Console.WriteLine($"landing {impact} m/s {angle} deg -> {loss:F3} m/s lost, crash={crash}");
            }
    }
    static void Main(string[] args) {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        Wings(Path.Combine(args[1],"flight.csv"));
        Snow(args[0],args[1]);
    }
}
