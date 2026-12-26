using System;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;
namespace Altitude
{
    static partial class Bench
    {
        static void RiverChecks(bool full)
        {
            using var tab=Csv("upstream","mode,key,high,period,delay,finish,next,outer,core,ticks,seconds,min,first,why,aim,x,y,z,hidden");
            using var split=Csv("spans","mode,key,high,period,delay,n,along,tick,offset,height,gap,exposed,hidden,maxangle,aim,success");
            using var sight=Csv("sight","mode,key,high,period,delay,n,approach,delay16,delay10,whole16,whole10,behind,close,preview16,preview10,initialAngle");
            var visual=new AirTrack.HeightAt(river.Rendered);
            foreach(string mode in full?new[]{"screen","maxgate","guided","guidedfast","stream","fast","auto"}:new[]{"screen","maxgate","guided","guidedfast","auto"})
            foreach(bool high in new[]{false,true})foreach(bool key in new[]{false,true})
            foreach(int period in mode=="auto"||!full?new[]{18}:new[]{12,24})
            foreach(int lag in mode=="auto"?new[]{0}:full?new[]{0,12,24}:new[]{0,24}){
                var r=new HeadwaterTrack(true);r.Reset(false);
                var pilot=new HeadwaterPilot();
                int tick=0,core=0,occluded=0,samples=0,total=0;
                float turn=0,pitch=0,gas=0,minimum=999,low=999,maxAngle=0,alpha=0;
                var delay=new (float t,float p,float g)[lag+1];
                int flags=0;
                int visible16=-1,visible10=-1,left16=0,left10=0,lost=0,near=0,seen16=0,seen10=0;
                float firstView=0;
                var camera=new RiverCamera();camera.Reset(r.Craft);
                string fault="none";
                var v=r.Craft;
                while(tick<120*610&&!r.Done){
                    int n=r.Next;
                    bool outer=r.Chosen?r.Outer:high;
                    var gate=outer&&r.Choice?HeadwaterTrack.Gate(n-8,true):r.Target;
                    Vector3 aim=gate.Centre;
                    if(tick%2==0){
                        camera.Place(v);
                        if(r.Upstream){
                            if(flags==0)firstView=DeltaAngle(v.Heading*Rad2Deg,Atan2(aim.x-v.Position.x,aim.z-v.Position.z)*Rad2Deg);
                            bool wide=camera.Seen(aim,16f/9,out _,out _,out float depth);
                            bool narrow=camera.Seen(aim,1.6f,out _,out _,out _);
                            if(wide){left16++;if(visible16<0)visible16=flags;}
                            if(narrow){left10++;if(visible10<0)visible10=flags;}
                            if(depth<0)lost++;
                            if(depth<21)near++;
                            var preview=RiverSight.Focus(r,outer);
                            if(camera.Seen(preview,16f/9,out _,out _,out _))seen16++;
                            if(camera.Seen(preview,1.6f,out _,out _,out _))seen10++;
                            flags++;
                        }
                    }
                    if(!r.Upstream||mode=="auto"){
                        pilot.Read(r,false,high,key,out turn,out pitch,out gas);
                    }else if(tick%period==0){
                        // Purely visible cues: target gate centre, or a point on
                        // the river that leaves enough time to bank before a bend.
                        float lead=gate.Lead(v.Position);
                        if(mode=="stream"||mode=="fast")aim=RiverSight.Focus(r,outer);
                        if(mode=="bend"&&lead<160){
                            float s=r.Station+Max(0,160-lead);
                            aim=HeadwaterLine.Centre(s,outer);
                        }
                        bool assisted=mode=="guided"||mode=="guidedfast";
                        if(assisted&&camera.Diamond(r,aim,1.6f,out var marker))aim=marker;
                        Vector3 d=aim-v.Position;
                        Vector3 f=gate.Forward;
                        float reach=Sqrt(d.x*d.x+d.z*d.z);
                        if(reach<70&&mode=="gate"){
                            d+=f*(70-reach);reach=Sqrt(d.x*d.x+d.z*d.z);
                        }
                        float error=DeltaAngle(v.Heading*Rad2Deg,Atan2(d.x,d.z)*Rad2Deg)*Deg2Rad;
                        float bank=Clamp(3.9f*error-v.Bank*.43f,-1,1);
                        float elev=Clamp(1.8f*Atan2(d.y,Max(60,reach))-v.Climb*.61f,-1,1);
                        turn=key?(Abs(bank)>.13f?Sign(bank):0):Round(bank*6)/6;
                        pitch=key?(Abs(elev)>.19f?Sign(elev):0):Round(elev*6)/6;
                        gas=mode=="fast"||mode=="maxgate"||mode=="guidedfast"?1:0;
                        if(mode=="screen"||mode=="maxgate"||assisted){
                            bool visible=camera.Seen(aim,1.6f,out float x,out float y,out float depth);
                            if(depth<21){turn=pitch=0;}
                            else if(!visible){
                                if(Abs(x)>1.46167f){turn=Sign(x);pitch=0;}
                                else {pitch=Sign(y);turn=0;}
                            }
                        }
                        alpha=Abs(error*Rad2Deg);
                    }
                    if(r.Upstream&&tick%60==0){
                        var q=gate.Centre-v.Position;
                        float angle=Abs(DeltaAngle(v.Heading*Rad2Deg,Atan2(q.x,q.z)*Rad2Deg));
                        if(gate.Lead(v.Position)>35)maxAngle=Max(maxAngle,angle);
                        int cuts=CeilToInt(q.magnitude/12);
                        bool block=false;
                        for(int i=1;i<cuts;i++){
                            var p=v.Position+q*((float)i/cuts);
                            if(visual(p.x,p.z)>p.y+1){block=true;break;}
                        }
                        if(block){occluded++;total++;}samples++;
                    }
                    delay[tick%delay.Length]=(turn,pitch,gas);
                    var a=r.Upstream?delay[(tick+1)%delay.Length]:(t:turn,p:pitch,g:gas);
                    var before=v.Position;
                    r.Fly(dt,a.t,a.p,a.g,0,key);tick++;
                    float room=r.Margin(heightQuery);
                    if(r.Upstream){minimum=Min(minimum,room);low=Min(low,room);}
                    bool failed=room<=0||r.OutOfPlay();
                    if(failed)fault=room<=0?"contact":"boundary";
                    var pass=failed?AirTrack.Transit.None:r.Advance(before);
                    if(pass==AirTrack.Transit.Outside){fault="outside";failed=true;}
                    if(failed||pass!=AirTrack.Transit.None){
                        var hit=failed?v.Position:r.LastCrossing;
                        float dx=gate.Across(hit),dy=hit.y-gate.Centre.y;
                        if(!failed&&Abs(dx)<=18&&Abs(dy)<=21)core++;
                        if(n>=8)split.WriteLine($"{mode},{key},{high},{period},{lag},{n+1},{r.Progress:F2},{tick},{dx:F1},{dy:F1},{low:F2},{samples},{occluded},{maxAngle:F1},{alpha:F1},{!failed}");
                        if(n>=8){
                            sight.WriteLine($"{mode},{key},{high},{period},{lag},{n+1},{flags},{visible16},{visible10},{left16},{left10},{lost},{near},{seen16},{seen10},{firstView:F1}");
                            visible16=visible10=-1;flags=left16=left10=lost=near=seen16=seen10=0;
                        }
                        low=999;occluded=samples=0;maxAngle=0;
                        if(failed)break;
                    }
                }
                tab.WriteLine($"{mode},{key},{high},{period},{lag},{r.Done},{r.Next},{r.Outer},{core},{tick},{tick*dt:F3},{minimum:F2},{r.Progress:F2},{fault},{alpha:F2},{v.Position.x:F1},{v.Position.y:F1},{v.Position.z:F1},{total}");
                tab.Flush();split.Flush();
            }
            Console.WriteLine($"River full={full} stitched mesh queries at the 1,940 m seam {river.SeamSamples}.");
        }
    }
    public static class RiverSight
    {
        public static Vector3 Focus(HeadwaterTrack route,bool high)
        {
            float along=route.Along;
            float lead=Clamp(route.Craft.Speed*2.55f,100,174);
            return HeadwaterLine.Centre(along+lead,high);
        }
    }
}
