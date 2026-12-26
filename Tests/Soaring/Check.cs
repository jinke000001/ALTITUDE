using System;
using System.Linq;
using System.IO;
using System.Globalization;
using UnityEngine;
using Altitude;
using static UnityEngine.Mathf;

class Check
{
    static string proof;
    static int x0,z0,n,d,h;
    static float[] surface;
    static int errors,checks;
    static void Assert(bool ok,string check)
    {
        checks++;
        if(!ok){Console.WriteLine("FAIL "+check);errors++;}
    }
    static float Ground(float x,float z)
    {
        float col=(x-x0)/h,row=(z-z0)/h;
        int k=(int)col,j=(int)row;
        if(k<0||k>=n-1||j<0||j>=d-1)return 1000;
        float a=col-k,b=row-j;
        int i=j*n+k;
        float bed=(1-Max(a,b))*surface[i]+Min(a,b)*surface[i+n+1]+
            (b>a?(b-a)*surface[i+n]:(a-b)*surface[i+1]);
        float f(float u,float v)=>SmoothStep(0,1,InverseLerp(u,v,z));
        float height=14*f(198,216)+21*f(275,300)+30*f(394,415)+Max(0,z-415)*.128f;
        return Max(bed,height);
    }
    static void Load(string filename)
    {
        using var reader=new BinaryReader(File.OpenRead(filename));
        x0=reader.ReadInt32();z0=reader.ReadInt32();n=reader.ReadInt32();d=reader.ReadInt32();h=reader.ReadInt32();
        surface=Enumerable.Range(0,n*d).Select(i=>reader.ReadSingle()).ToArray();
    }
    static void Flight(string label,int lag,bool digital,bool over,bool coast,bool gasOnly=false,bool rescue=false,bool pull=false)
    {
        using var w=new StreamWriter(Path.Combine(proof,label+".csv"));
        w.WriteLine("tick,x,y,z,vx,vy,vz,roll,pitch,gas,bank,clearance,next");
        const float dt=1f/120;
        var queue=new Vector3[lag+1];
        var air=new AirTrack();air.Reset(false);var pilot=new AirPilot();
        var v=air.Craft;
        float low=999,arch=0,maxRoll=0,top=0;
        int i=0,mistakes=0;
        bool success=false,contact=false,raised=false;
        for(;i<120*120;i++){
            var prev=v.Position;
            pilot.Read(air,over,digital,out var turn,out var pitch,out var gas);
            if(coast){
                turn=gas=0;
                if(!pull||v.Position.z<100)pitch=0;
                if(pitch>0)raised=true;
            }
            if(gasOnly)gas=1;
            queue[i%queue.Length]=new Vector3(turn,pitch,gas);
            var a=queue[(i+1)%queue.Length];
            air.Fly(dt,a.x,a.y,a.z,0,digital);
            var p=v.Position;
            var vel=v.Velocity;
            float m=air.Margin(Ground);
            low=Min(low,m);maxRoll=Max(maxRoll,Abs(v.Bank*Rad2Deg));top=Max(top,v.Speed);
            int next=air.Next;
            if(m<=0||air.OutOfPlay()){
                contact=m<=0&&!air.OutOfPlay();
                Console.WriteLine("CONTACT "+label+" "+p+" m="+m);break;
            }
            var crossing=air.Advance(prev);
            if(crossing==AirTrack.Transit.Outside){Console.WriteLine("MISS "+label+" n="+next+" p="+p);break;}
            if(next==1&&air.Next!=next)arch=p.y;
            if(rescue&&next!=air.Next&&!air.Done){
                air.Reset(true);pilot.Reset();
                Array.Clear(queue,0,queue.Length);
                Assert(air.Next==next+1&&Abs(v.Bank)<.01f&&air.Margin(Ground)>0,"rescue "+label);
                mistakes++;
            }
            w.WriteLine($"{i},{p.x:R},{p.y:R},{p.z:R},{vel.x:R},{vel.y:R},{vel.z:R},{a.x:R},{a.y:R},{a.z:R},{v.Bank:R},{m:R},{air.Next}");
            if(air.Done){success=true;break;}
        }
        Console.WriteLine($"{label} done={success} steps={i+1} bridge={arch:F2}m min={low:F2}m peak={top*1.944f:F2}kt bank={maxRoll:F2} jumps={mistakes}");
        if(coast&&!pull){
            // Since 2670c90 the trim supports the first cascade only. A run
            // without elevator input must still pass the bridge and reach
            // the third step of the falls before hitting water.
            Assert(!raised&&!success&&contact&&air.Under&&air.Next==3&&
                v.Position.z>=394&&v.Position.z<=415&&arch>31&&arch<33&&maxRoll<.01f,label);
        }else{
            Assert(success&&air.Next==8&&air.Under==!over&&low>0,label);
            if(pull)Assert(raised&&arch>31&&arch<33&&maxRoll<.01f,"only elevator "+label);
        }
    }
    static void Boundaries()
    {
        var g=AirTrack.Gates[1];
        var p=new Vector3(0,22,-.3f);var b=new Vector3(0,21,.25f);
        Assert(g.Cross(p,b,out var q)&&Abs(q.z)<.00001f&&g.Inside(q),"forward");
        Assert(!g.Cross(b,p,out _)&&!g.Cross(b,b,out _),"no reverse");
        Assert(!g.Inside(new Vector3(0,-5,0))&&!g.Inside(new Vector3(111,25,0)),"not inside");
        var air=new AirTrack();
        foreach(float height in new[]{-1f,.8f,2,18,30,51,57,64,69,73,77,132}){
            air.Craft.Reset(new Vector3(0,height,0),new Vector3(0,0,54));
            Assert((air.Margin(Ground)>0)==(height>=2&&height<56||height>74),"under/over "+height);
        }
        foreach(int sign in new[]{-1,1}){
            air.Reset(false);
            for(int t=0;t<18;t++)air.Fly(1f/120,sign,sign,0,0,false);
            Assert(air.Craft.Bank*sign>.1&&air.Craft.Climb*sign>.06,"axis");
            for(int t=0;t<330;t++)air.Fly(1f/120,0,0,0,0,false);
            Assert(Abs(air.Craft.Bank)<.001f&&Abs(air.Craft.Climb)<.001f,"neutral");
        }
    }
    static int Main(string[] args)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        proof=args[0];Load(args[1]);
        Boundaries();
        Flight("coast",0,false,false,true);
        Flight("throttle",0,true,false,true,true);
        Flight("coast-pull",0,false,false,true,false,false,true);
        Flight("throttle-pull",0,true,false,true,true,false,true);
        Flight("rescue",0,false,false,false,false,true);
        foreach(bool over in new[]{false,true})
        foreach(bool digital in new[]{false,true})
        foreach(int lag in new[]{0,6,12,24,36})
            Flight((over?"high":"low")+(digital?"-key":"-axis")+lag,lag,digital,over,false);
        Console.WriteLine($"checks={checks} errors={errors} terrain=UnityGrid water=estimated poles=not-included");
        return errors;
    }
}
