using System;
using System.IO;
using System.Globalization;
using System.Collections.Generic;
using Altitude;
using static System.Math;

class Check
{
    const float dt=1f/120;
    static int failed, assertions;
    static string folder;
    static readonly float[] posts={87,152,217,288,369,449,525,596,675,742,816,884,952,1029,1100};
    static readonly float[] line ={7,-5.5f,6,-7,7,-6.5f,5,-7,6,-6,7,-6.5f,4,-6,5};
    static void Expect(bool ok,string what)
    {
        assertions++;
        if (!ok) failed++;
        Console.WriteLine((ok?"PASS ":"FAIL ")+what);
    }
    static void Tick(SkiRun p,float steer=0,float pitch=0,float push=0,float brake=0,float slope=.34f,float kick=0)
    {
        p.Step(steer,pitch,push,brake,slope,kick);
        if (!float.IsFinite(p.Speed+p.Offset+p.Heading+p.Slip+p.Lift+p.LiftSpeed+p.S+p.Weight+p.Edge+p.Landing))
            throw new InvalidOperationException("non-finite");
        if (p.Speed<0||p.Lift<0||Abs(p.Offset)>25||Abs(p.Weight)>1||Abs(p.Edge)>1)
            throw new InvalidOperationException("out of bounds");
    }

    static void FixedTape()
    {
        string source="Evidence/Reuse/Mountain/input-v1.csv";
        if (!File.Exists(source)){ Console.WriteLine("SKIP no QA tape");return; }
        string scenario=null;
        var p=new SkiRun();
        int ticks=0,rows=0;
        float peak=0,slip=0;
        using var file = new StreamWriter(Path.Combine(folder,"output-v1.csv"));
        file.WriteLine("scenario,tick,s_m,offset_m,heading_rad,speed_mps,edge,weight,slip,lift_m,lift_speed_mps,grounded,landing");
        void summary()
        {
            if (scenario==null)return;
            Console.WriteLine($"tape {scenario,-11} S={p.S,7:F2} x={p.Offset,7:F2} max|x|={peak,6:F2} v={p.Speed,6:F2} peakSlip={slip,5:F3}rad");
            if (ticks!=1440)throw new InvalidDataException();
        }
        foreach(string raw in File.ReadLines(source))
        {
            var f=raw.Split(',');
            if (f[0]=="scenario")continue;
            if (f[0]!=scenario)
            {
                summary();
                p.Reset(0,0,10,0);
                scenario=f[0];peak=slip=0;ticks=0;
            }
            if (int.Parse(f[1])!=ticks)throw new InvalidDataException();
            float a(int i)=>float.Parse(f[i],CultureInfo.InvariantCulture);
            Tick(p,a(2),a(3),a(4),a(5),a(6),a(7));
            peak=Max(peak,Abs(p.Offset));slip=Max(slip,Abs(p.Slip));
            file.WriteLine($"{scenario},{ticks},{p.S:R},{p.Offset:R},{p.Heading:R},{p.Speed:R},{p.Edge:R},{p.Weight:R},{p.Slip:R},{p.Lift:R},{p.LiftSpeed:R},{(p.Grounded?1:0)},{p.Landing:R}");
            ticks++;rows++;
        }
        summary();Expect(rows==14400,"QA input tape consumes all rows");
    }

    static void Small()
    {
        var p=new SkiRun();
        for(int i=0;i<1200;i++)Tick(p,slope:0);
        Expect(p.S==0&&p.Speed==0,"no propulsion at rest on level snow");
        for(int i=0;i<1200;i++)Tick(p);
        Expect(p.Speed>15&&p.Offset==0&&p.Heading==0,"gravity starts glide, no passive steering");
        p.Reset(0,0,20);
        int engaged=-1,reversed=-1;
        for(int i=0;i<120;i++)
        {
            Tick(p,.83f);
            if(p.Edge>.05&&engaged<0)engaged=i+1;
        }
        float start=p.Edge;
        for(int i=0;i<60;i++)
        {
            Tick(p,-.83f);
            if(p.Edge<-.05&&reversed<0)reversed=i+1;
        }
        Expect(start>.5&&engaged>0&&engaged<=3&&reversed>0&&reversed<=12,
            $"120Hz edge response {engaged} ticks, reversal {reversed} ticks");
        float v=p.Speed,s=p.S,x=p.Offset,h=p.Heading+p.Slip;
        p.ClearInput();
        Expect(v==p.Speed&&s==p.S&&x==p.Offset&&h==p.Heading+p.Slip&&p.Edge==0&&p.Weight==0&&p.Plough==0,"clear preserves velocity, position and direction");
        var left=new SkiRun();var right=new SkiRun();float worst=0;
        for(int i=0;i<3200;i++)
        {
            float t=i*dt;
            float turn=(float)Sin(t*1.26);
            Tick(left,-turn,0,.43f,0,.35f,i==775?3:0);Tick(right,turn,0,.43f,0,.35f,i==775?3:0);
            worst=Max(worst,Abs(left.Offset+right.Offset)+Abs(left.S-right.S)+Abs(left.Heading+right.Heading)+Abs(left.Speed-right.Speed));
        }
        Expect(worst<.00001,$"left-right mirror max summed error {worst:R}");
        p.Reset(0,0,22);
        int impacts=0;
        for(int i=0;i<1440;i++){Tick(p,1,0,1);if(p.Impact>0)impacts++;}
        Expect(impacts<=3&&p.S>60,$"12 s held full right keeps moving, contacts={impacts} x={p.Offset:F2}");
        p.Reset(float.NaN,float.PositiveInfinity,-2,float.NaN);
        Tick(p,float.NaN,float.NaN,float.NaN,float.NaN,float.NaN,float.NaN);
        Expect(p.S==0&&p.Speed==0&&p.Lift==0,"invalid inputs stay finite");
        var rnd=new Random(711);
        bool advancing=true;
        for(int i=0;i<60000;i++)
        {
            float d()=>(float)rnd.NextDouble();
            float before=p.S;
            Tick(p,2*d()-1,2*d()-1,d(),.4f*d(),.25f+.21f*d(),i%1300==0?5:0);
            advancing&=p.S>=before;
        }
        Expect(advancing,"60,000 noisy steps, no negative progress or invalid output");
    }

    static void Pressure()
    {
        float after(float pitch,float push,float brake,int ticks=480,int tap=10000)
        {
            var p=new SkiRun();p.Reset(0,0,22);
            for(int i=0;i<ticks;i++)Tick(p,0,pitch,push,i<tap?brake:0);
            return p.Speed;
        }
        float roll=after(0,0,0),tuck=after(0,1,0),lean=after(-1,0,0),back=after(1,0,0),
              tap=after(0,0,1,480,17),stop=after(0,0,1,720),both=after(0,1,1,720);
        Expect(tuck>roll+1&&lean>roll+.5f&&lean<tuck-.5f&&back<roll-4,
            $"4 s from 22 m/s no input={roll:F2} tuck={tuck:F2} lean={lean:F2} back={back:F2}");
        Expect(tap<roll-.35&&tap>back&&stop==0&&both==0,$"140 ms brake={tap:F2} continuous={stop:F2} both={both:F2}");
    }

    static void Jump()
    {
        (float v,float hard,float max,int frames) jump(float lean,float steer)
        {
            var p=new SkiRun();p.Reset(0,0,23);
            float max=0;int frames=0;
            for(int i=0;i<200;i++)
            {
                Tick(p,i==0?0:steer,lean,0,0,.34f,4);
                if (p.Grounded)
                {
                    if(p.Offset!=0||p.Lift!=0||p.LiftSpeed!=0)throw new InvalidOperationException("air steering changed flight path");
                    return(p.Speed,p.Landing,max,frames);
                }
                frames++;max=Max(max,p.Lift);
            }
            throw new InvalidOperationException("did not land");
        }
        var soft=jump(-.16f,0);var back=jump(1,1);
        Expect(soft.frames==97&&Abs(soft.max-.8155)<.002,$"4 m/s takeoff observed {soft.frames} airborne frames, peak {soft.max:F3}m");
        Expect(back.hard>soft.hard&&back.v<soft.v-1,$"landing centered {soft.v:F2}m/s feedback={soft.hard:F2}, crossed {back.v:F2}m/s feedback={back.hard:F2}");
        var p=new SkiRun();p.Reset(0,0,24);
        Tick(p,slope:.25f);Tick(p,slope:.43f);
        Expect(!p.Grounded&&p.LiftSpeed>3,"crest releases without an explicit kick");
        int contacts=0;
        for(int i=0;i<360;i++)
        {
            bool airborne=!p.Grounded;Tick(p,slope:.43f,kick:i<2?0:3);
            if(airborne&&p.Grounded)contacts++;
        }
        Expect(contacts==1,"holding a lip does not auto-bounce");
    }

    // Raw controller input. Alternative curves are test-only transforms.
    static float Profile(float x,string name) => name=="linear"?x:
        name=="blend"?x*(.66f+.34f*x*x):name=="quadratic"?x*Abs(x):x*(.93f+.07f*x*x);

    static void Route(string style,string shape)
    {
        var p=new SkiRun();
        bool pro=style=="skier", novice=style=="novice", glide=style=="glide";
        double misses=0,steerSum=0;
        float u=0,push=0,brake=0,maxOffset=0,peak=0,maxError=0,worst=0;
        int turns=0,side=0,gate=0,inner=0,broad=0,contact=0,ticks=0;
        var rnd=new Random(12345);
        using var csv=new StreamWriter(Path.Combine(folder,style+"-"+shape+".csv"));
        csv.WriteLine("tick,s,offset,speed,heading,slip,edge,weight,steer,push,brake,plough,lift,landing");
        for(;ticks<120*160&&p.S<1150;ticks++)
        {
            float d=p.S;
            int hz=pro?5:novice?25:9;
            if(!glide&&ticks%hz==0)
            {
                int next=Min(gate,posts.Length);
                float aim=next<posts.Length?line[next]:0;
                float ds=next<posts.Length?posts[next]-d:1150-d;
                float lateral=p.Speed*(float)Sin(p.Heading+p.Slip);
                float error=aim-p.Offset-lateral*(pro?.459f:.34f);
                float demand=(float)Atan2(error,Max(pro?6:10,ds))*(pro?1.75f:1.56f);
                u=Clamp(demand,-1,1);
                if(novice)u=Clamp((float)Round(u*5)/5f+(float)(rnd.NextDouble()-.5)*.12f,-.76f,.76f);
                push=pro&&Abs(u)<.4?1:0;
                brake=novice&&p.Speed>21?1:0;
            }
            float slope=(float)(.346+.063*Sin(d*.023)+.031*Cos(d*.047));
            Tick(p,Profile(u,shape),0,push,brake,slope);
            steerSum+=Abs(u);
            peak=Max(peak,p.Speed);maxOffset=Max(maxOffset,Abs(p.Offset));worst=Max(worst,Abs(p.Slip));
            if(p.Impact>0)contact++;
            int sign=Abs(p.Edge)>.14?Sign(p.Edge):0;
            if(sign!=0&&sign!=side){turns++;side=sign;}
            if(gate<posts.Length&&p.S>=posts[gate])
            {
                float error=Abs(p.Offset-line[gate]);maxError=Max(error,maxError);misses+=error;
                if(error<1.85)inner++;
                if(error<5.5)broad++;
                gate++;
            }
            if(ticks%4==0)csv.WriteLine($"{ticks},{p.S:F4},{p.Offset:F4},{p.Speed:F4},{p.Heading:F5},{p.Slip:F5},{p.Edge:F4},{p.Weight:F4},{u:F4},{push},{brake},{p.Plough:F4},{p.Lift:F4},{p.Landing:F4}");
        }
        Console.WriteLine($"route {style,-8} {shape,-8} {ticks*dt,5:F2}s peak={peak*3.6,5:F1}km/h maxX={maxOffset,5:F1} gate={inner,2}/{broad,2}/{gate} error avg={misses/gate,5:F2}m max={maxError,5:F2}m edge={turns} avgInput={steerSum/ticks:F3} slip={worst:F3} contacts={contact}");
        if(shape=="linear")
            Expect(gate==posts.Length&&contact==0&&(glide?inner==0:pro?inner>=13:broad>=13),style+" 1150m synthetic goal");
    }

    static int Main(string[] args)
    {
        folder=args[0];
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        Console.WriteLine("Synthetic 120Hz controls, metres and radians. No Unity, real course, iPhone, camera or comfort verdict.");
        Small();Pressure();Jump();FixedTape(); Route("glide","linear");
        foreach(string curve in new[]{"linear","blend","quadratic","fine"})
            foreach(string style in new[]{"novice","skier","coast"}) Route(style,curve);
        Console.WriteLine($"checked={assertions} failures={failed}");
        return failed==0?0:2;
    }
}
