// Pure launch experiment. The only player data are measured, static world elevations.
// Inputs are generated here. No application, account, socket or settings.
using System;
using System.IO;
using System.Globalization;
using Altitude;
using UnityEngine;
using static System.MathF;

static class WingLift {
    const float DT=1f/120;
    static readonly Vector3 origin=new(542,690,1170),first=new(212,450,704),second=new(97,329,388);
    static readonly Vector3 normal=new Vector3(-.44f,0,-.898f).normalized;
    static readonly Vector3 right=Vector3.Cross(Vector3.up,normal);
    static readonly Vector3 right2=Vector3.Cross(Vector3.up,new Vector3(-.267f,0,-.964f).normalized);
    static Field ground,mask;
    sealed class Field {
        public int west,south,w,d;public float step;
        public float[] heights;
        public Field(string path,bool obstacles) {
            using var rd=new BinaryReader(File.OpenRead(path));
            west=rd.ReadInt32();south=rd.ReadInt32();w=rd.ReadInt32();d=rd.ReadInt32();
            step=obstacles?rd.ReadSingle():rd.ReadInt32();
            if(w<2||w>4096||d<2||d>4096||step<1||step>100||rd.BaseStream.Length!=20+w*d*4)
                throw new InvalidDataException();
            heights=new float[w*d];
            for(int i=0;i<w*d;i++)heights[i]=rd.ReadSingle();
        }
        public float Surface(Vector3 p) {
            float u=(p.x-west)/step,v=(p.z-south)/step;
            if(u<0||v<0||u>=w-1||v>=d-1)throw new ArgumentOutOfRangeException();
            int idx=(int)u+(int)v*w;
            u-=(int)u;v-=(int)v;
            return (1-Max(u,v))*heights[idx]+Min(u,v)*heights[idx+w+1]+Abs(u-v)*heights[idx+(u>=v?1:w)];
        }
        public float Obstacle(Vector3 p) {
            int i=(int)Round((p.x-west)/step),j=(int)Round((p.z-south)/step);
            if(i<0||j<0||i>=w||j>=d)return 0;
            return heights[i+j*w];
        }
    }
    static float Margin(Vector3 p,float radius) {
        // First gate is well north of the bridge and falls.
        if (p.z<477)return -999;
        return p.y-Max(Max(mask.Obstacle(p),ground.Surface(p)),65+.128f*(p.z-415))-radius;
    }
    static float Ramp(float x,float a,float b){
        float t=Math.Clamp((x-a)/(b-a),0,1);return t*t*(3-2*t);
    }
    record struct Wind(float peak,float start,float full,float fade,float stop) {
        public float At(float z)=>peak*Ramp(z,start,full)*Ramp(z,stop,fade);
    }
    record struct Trial(int tick,float x,float y,float z,float side,float relY,float speed,float room,
                        float least,float when,float swing,string status);
    static Trial Launch(Wind wind,int onset=0,int pulse=0,float lift=0,float turn=0,int pilot=-1){
        var m=new WingMotion();
        m.Launch(origin,first-origin);
        var plan=new WingPilot();
        if(pilot>=2)plan.Course(first+right*194+Vector3.up*54,second+right2*112+Vector3.up*18,
                    new(-20,185,0),new(-270,65,-165));
        float lowest=999,at=0,up=0;
        for(int i=0;i<3600;i++){
            var a=m.Position;
            float pitch=i>=onset&&i<onset+pulse?lift:0;
            float steer=i>=onset&&i<onset+pulse?turn:0;
            if(pilot!=-1){
                plan.Read(m,false,pilot%2==1,out steer,out pitch,out _,out _);
                if(i==0){m.Clear();plan.Reset();}
            }
            m.SetWind(Vector3.up*wind.At(a.z));
            m.Step(DT,steer,pitch,0,0,false);
            var b=m.Position;
            var flank=Vector3.Cross(Vector3.up,m.Direction).normalized*.78f;
            float room=999;
            for(int j=1;j<=2;j++){
                var c=a+(b-a)*(j*.5f);
                room=Min(room,Min(Margin(c,.39f),Min(Margin(c-flank,.26f),Margin(c+flank,.26f))));
            }
            if(i>=240&&room<lowest){lowest=room;at=(i+1)*DT;}
            if(i>=240)up=Max(up,m.Velocity.y);
            float h=Vector3.Dot(a-first,normal),k=Vector3.Dot(b-first,normal);
            bool crosses=h<0&&k>=0;
            if(room<=0||crosses||i==3599){
                var q=crosses&&room>0?a+(b-a)*(h/(h-k)):b;
                var side=Vector3.Dot(q-first,right);
                string verdict=room<=0?"contact":!crosses?"timeout":Abs(side)>242||q.y<114?"invalid":
                        Abs(side)<=39&&q.y>=400&&q.y<=498?"inside":"outside";
                return new(i+1,q.x,q.y,q.z,side,q.y-450,m.Speed,room,lowest,at,up,verdict);
            }
        }
        throw new InvalidOperationException();
    }
    static void Main(string[] argv){
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        ground=new(argv[0],false);mask=new(argv[1],true);
        using var output=new StreamWriter(new FileStream(argv[2],FileMode.CreateNew));
        output.WriteLine("peak,start,full,fade,stop,input,onset,n,axis,turn,step,x,y,z,side,delta_y,speed,room,minimum,at_s,max_climb,status");
        Trial Test(Wind a,int start=0,int n=0,float y=0,float x=0,int pilot=-1){
            var r=Launch(a,start,n,y,x,pilot);
            string key=pilot<0?n==0?"coast":"pulse":new[]{"pilot","keys","wide","wide_keys"}[pilot];
            output.WriteLine($"{a.peak},{a.start},{a.full},{a.fade},{a.stop},{key},{start},{n},{y},{x},{r.tick},{r.x},{r.y},{r.z},{r.side},{r.relY},{r.speed},{r.room},{r.least},{r.when},{r.swing},{r.status}");
            return r;
        }
        void Control(Wind a){
            var r=Test(a);
            Console.WriteLine($"lift {a.peak} [{a.start},{a.full},{a.fade},{a.stop}] {r.status} step={r.tick} y={r.y:F2} min_after_2s={r.least:F2} at={r.when:F3}");
            for(int k=0;k<4;k++)Test(a,pilot:k);
        }
        if(argv.Length==3){
            var original=new Wind(1.5f,1160,1090,810,730);
            Control(original);
            Test(original,360,39,1);
            foreach(int start in new[]{120,240,360,480,600,720,840,960})
                for(int n=12;n<=300;n+=12)Test(original,start,n,1);
            foreach(var zone in new[]{
                new Wind(0,1160,1090,810,730),new(0,1170,1140,845,750),new(0,1170,1120,960,780),
                new(0,1170,1140,1030,870),new(0,1140,1060,970,790),new(0,1160,1110,990,910)})
                for(int j=0;j<=64;j++)Test(zone with {peak=j*.25f});
            return;
        }
        if((argv.Length-3)%5!=0)throw new ArgumentException();
        for(int i=3;i<argv.Length;i+=5){
            float Arg(int j)=>float.Parse(argv[i+j]);
            var a=new Wind(Arg(0),Arg(1),Arg(2),Arg(3),Arg(4));
            Control(a);
            foreach(int t in new[]{240,360,480,600,720,840})
            foreach(float y in new[]{-.1f,0,.1f,.25f,.5f,1})
            foreach(float x in new[]{-.10f,0,.10f})
            foreach(int n in new[]{18,36,60,90,120})Test(a,t,n,y,x);
        }
    }
}
