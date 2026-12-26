using System;
using System.Linq;
using Altitude;
using static System.Math;

static partial class Robustness {
    static float TrackCenter(float station,int next){
        float x0=next==0?0:Lane[next-1],x1=next==Lane.Length?0:Lane[next];
        float s0=next==0?0:Posts[next-1],s1=next==Lane.Length?End:Posts[next];
        float u=Clamp((station-s0)/(s1-s0),0,1);
        float blend=u*u*(3-2*u);
        return x0+(x1-x0)*blend;
    }

    static void CheckTrail(){
        var raw=new SkiRun();
        var lane=new SkiRun();
        bool same=true;
        for(int tick=0;tick<3600;tick++){
            float x=.39f*(float)Sin(.019*tick),y=.21f*(float)Cos(.029*tick);
            float gas=tick%500<230?1:0,brake=tick%720<51?1:0;
            float kick=tick==829?3:0;
            float grade=Continuous(raw.S);
            raw.Step(x,y,gas,brake,grade,kick);
            lane.StepTrail(x,y,gas,brake,grade,lane.Offset,kick);
            same&=raw.S==lane.S&&raw.Offset==lane.Offset&&raw.Speed==lane.Speed&&
                raw.Heading==lane.Heading&&raw.Lift==lane.Lift&&raw.Landing==lane.Landing;
        }
        Check(same,"zero deviation repeats original Step exactly for 3600 ticks");

        float coast(float center){
            lane.Reset(0,0,21);
            for(int i=0;i<2*Hz;i++)lane.StepTrail(0,0,1,0,.34f,center);
            if(lane.Offset!=0||lane.Heading!=0)throw new InvalidOperationException("forbidden steering intervention");
            return lane.Speed;
        }
        var points=new[]{0f,1f,2f,3.5f,8f,-8f}.Select(coast).ToArray();
        Check(points[0]==points[1] && points[1]>points[2] && points[2]>points[3] &&
              points[3]==points[4] && points[4]==points[5],
              "m/s by lateral distance 0,1,2,3.5,8,-8 = "+string.Join(" ",points.Select(v=>v.ToString("F3"))));
        lane.Reset();
        for(int i=0;i<8*Hz;i++)lane.StepTrail(0,0,0,0,.25f,9);
        Check(lane.Speed>8&&lane.Offset==0&&lane.Heading==0,"soft snow still permits hands-off downhill launch");
        lane.Reset(0,0,15);
        void hold(int direction,int ticks) {
            for(int i=0;i<ticks;i++)lane.StepTrail(direction,0,0,0,.28f,0,keyboard:true);
        }
        hold(1,120);
        Check(Abs(lane.Edge-.4f)<.0001f,"digital short hold stays at 40%");
        hold(1,80);
        Check(lane.Edge==1,"digital sustained hold reaches full edge");
        hold(-1,23);
        Check(Abs(lane.Edge+.4f)<.0001f,"opposite key starts a fresh hold");
        hold(-1,180);hold(0,24);hold(-1,20);
        Check(Abs(lane.Edge+.4f)<.0001f,"release resets digital ramp");
        hold(1,170);
        float speed=lane.Speed,station=lane.S;
        lane.ClearInput();
        Check(speed==lane.Speed&&station==lane.S&&lane.Edge==0,"clear preserves momentum");
        hold(1,18);
        Check(Abs(lane.Edge-.4f)<.0001f,"clear resets digital ramp");
        for(int i=0;i<22;i++)lane.StepTrail(.91f,0,0,0,.34f,0);
        Check(Abs(lane.Edge-.91f)<.0001f,"continuous steering bypasses digital shaping");
        lane.Reset();
        lane.StepTrail(float.NaN,float.NaN,float.NaN,float.NaN,float.NaN,float.NaN,float.NaN,true);
        Check(float.IsFinite(lane.Offset+lane.Speed+lane.S+lane.Heading+lane.Edge),"non-finite digital inputs stay bounded");

        var straight=Band(Rider.StraightTuck,n:1)[0];
        var glide=Band(Rider.Glide,n:1)[0];
        Check(straight.Inner==0&&glide.Time<80,"no-input line finish and no inside gates");
        foreach(var rider in new[]{Rider.Novice,Rider.Touch,Rider.Skilled}){
            foreach(int lag in new[]{4,8,12})foreach(float gain in new[]{.8f,1,1.25f}){
                var group=Band(rider,lag:lag,gain:gain);
                Check(group.All(v=>v.Hits==0&&v.Broad>=13),"wide line / "+rider+" "+lag+" "+gain);
                if(rider==Rider.Skilled&&gain==1&&lag==8){
                    double lead=straight.Time-Q(group.Select(v=>v.Time),.5);
                    Check(lead>2&&lead<5,"inside line advantage "+lead.ToString("F2")+" s");
                }
            }
        }
        foreach(var rider in new[]{Rider.Keyboard,Rider.RaceKeys}){
            foreach(int lag in new[]{0,8,12}){
                var direct=Band(rider,Scheme.Raw,lag:lag);
                var guided=Band(rider,Scheme.Progressive,lag:lag);
                Check(guided.All(v=>v.Hits==0&&v.Broad>=13),"digital wide line / "+rider+" "+lag);
                Check(Q(guided.Select(v=>(float)v.Turns),.5)<Q(direct.Select(v=>(float)v.Turns),.5),
                    "lower digital edge changes / "+rider+" "+lag);
            }
        }
        foreach(var rider in new[]{Rider.Novice,Rider.Skilled}){
            foreach(var hill in new[]{Hill.Shallow,Hill.Steep,Hill.Linear,Hill.Kick}){
                var group=Band(rider,hill:hill);
                Check(group.All(v=>v.Hits==0&&v.Air==(hill==Hill.Kick?3:0)),"launch count / "+rider+" "+hill);
            }
        }
    }
}
