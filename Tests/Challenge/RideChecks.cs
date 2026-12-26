using System;
using UnityEngine;
using static UnityEngine.Mathf;
namespace Altitude
{
    static partial class Bench
    {
        static void Stops()
        {
            using var rows=Csv("restart","long,station,key,turn,hold,push,seconds,arrived,stopped,roll,delay,choice,correct,hit,top");
            int blocked=0,wrong=0,all=0;
            foreach(bool lon in new[]{false,true}){
                var path=new WestRide(new WestSlope(),lon);
                foreach(float gate in lon?new[]{WestRide.Slab,WestRide.Creek,path.Choice}:new[]{path.Choice}){
                    var machine=new BikeMotion(path);
                    float t,p,g,b;int tick=0;
                    while(machine.S<gate-75&&tick<85000){
                        BikePilot.Read(machine,path,true,out t,out g,out b,out p,false);
                        machine.Step(dt,t,g,b,p,false);tick++;
                    }
                    foreach(bool push in new[]{false,true})foreach(bool keys in new[]{false,true}){
                        float force=keys?1:.48f;
                        foreach(int sign in new[]{-1,1})
                        foreach(int hold in new[]{12,24,42,66,102,168,480}){
                            var rider=ForkState.Clone(machine);
                            int k=0,n=0,hits=0;float top=0;
                            while(k<2400&&rider.S<gate){
                                rider.Step(dt,0,push?1:0,0,0,keys);k++;
                                if(rider.Speed==0)n++;else n=0;
                                if(n>120)break;
                            }
                            bool stopped=n>=120;
                            float arrive=rider.S;
                            int move=0;
                            while(move<600&&rider.S<gate){
                                rider.Step(dt,move<hold?force*sign:0,push?1:0,0,0,keys);move++;
                                top=Max(top,rider.Speed);if(rider.Impact>.01f)hits++;
                            }
                            bool passed=rider.S>=gate;
                            bool ok=passed&&rider.Wood==(sign==1);
                            if(!passed||!stopped)blocked++;else if(!ok)wrong++;all++;
                            rows.WriteLine($"{lon},{gate:F2},{keys},{force*sign},{hold},{push},{k*dt:F3},{arrive:F2},{stopped},{passed},{move*dt:F3},{rider.Wood},{ok},{hits},{top:F2}");
                        }
                    }
                }
            }
            Console.WriteLine($"Restart {all} cases. No stop or stuck {blocked}, chose other lane {wrong}.");
        }
    }
    // The bike holds only value fields except for the immutable path reference.
    static class ForkState
    {
        static readonly System.Reflection.MethodInfo Copy=typeof(object).GetMethod("MemberwiseClone",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
        public static BikeMotion Clone(BikeMotion b)=>(BikeMotion)Copy.Invoke(b,null);
    }
}
namespace Altitude
{
    static partial class Bench
    {
        static void Choices()
        {
            using var rows=Csv("lanes","long,mode,keys,plan,lag,period,outcome,expected,actual,ticks,time,changes,idle,impacts,landed,releases,jump");
            using var split=Csv("decisions","long,mode,keys,mask,lag,n,right,actual,offset,side,turn,velocity,previous,early");
            int total=0,all=0,fail=0,stops=0,hits=0;
            foreach(bool lon in new[]{false,true}){
                var path=new WestRide(new WestSlope(),lon);
                foreach(string mode in new[]{"race","only-fork","grip","delayed","centred","vibrate"}){
                    bool hands=mode=="centred"||mode=="vibrate";
                    foreach(bool keys in new[]{false,true}){
                        if(mode=="vibrate"&&keys)continue;
                        foreach(int lag in hands?new[]{0}:new[]{0,12,24})
                        for(int mask=0;mask<(hands?1:lon?8:2);mask++){
                            total++;
                            var b=new BikeMotion(path);
                            int n=0,choice=0,hit=0,air=0,release=0,step=0,idle=0,taps=0;
                            int goal=lon?3:1;
                            int period=mode=="race"?(keys?12:4):mode=="delayed"?24:18;
                            var queue=new (float t,float p,float g,float b)[lag+1];
                            float turn=0,pitch=0,push=0,brake=0;var memory=new float[96];
                            while(b.S<path.Length&&step<120*(lon?650:110)){
                                var decision=path.Decision(b.S);
                                bool high=((mask>>n)&1)!=0;
                                if(step%period==0){
                                    float d=decision-b.S;
                                    var old=(turn,pitch,push,brake);
                                    turn=pitch=push=brake=0;
                                    if(mode=="race")BikePilot.Read(b,path,high,out turn,out push,out brake,out pitch,keys);
                                    if(mode=="only-fork"||mode=="grip"||mode=="delayed"){
                                        if(mode=="grip"){
                                            float k=path.Curvature(b.S+b.Speed*.42f,6);
                                            if(Abs(k)>.008f)turn=keys?Sign(k):Clamp(26*k,-.58f,.58f);
                                            float lip=path.ToLip(b.S);
                                            push=lip>2.5f&&lip<13?1:0;
                                        }
                                        if(d>0&&d<=(mode=="delayed"?5:22)){
                                            float plan=high?1.12f:-.73f;
                                            float diff=plan-b.Offset-b.SideSpeed*.46f;
                                            turn=keys?(Abs(diff)>.21f?Sign(diff):0):Clamp(diff,-.60f,.60f);
                                        }
                                    }
                                    if(mode=="vibrate")turn=.028f*Sin(step*.052f);
                                    if(old!=(turn,pitch,push,brake))taps++;
                                }
                                queue[step%queue.Length]=(turn,pitch,push,brake);
                                var a=queue[(step+1)%queue.Length];
                                float prev=b.S,px=b.Offset,v=b.SideSpeed,angle=b.Turn;
                                memory[step%96]=px;
                                b.Step(dt,a.t,a.g,a.b,a.p,keys);step++;
                                if(b.Impact>.01f)hit++;
                                if(b.LastJump>.5f&&b.Clean)air++;
                                if(b.Released)release++;
                                if(b.Speed<.01f)idle++;
                                if(hands&&idle>120)break;
                                if(prev<decision&&b.S>=decision){
                                    split.WriteLine($"{lon},{mode},{keys},{mask},{lag},{n},{high},{b.Wood},{px:F5},{v:F5},{angle:F5},{b.Speed:F3},{memory[(step+66)%96]:F5},{memory[(step+36)%96]:F5}");
                                    if(b.Wood)choice|=1<<n;
                                    n++;
                                }
                            }
                            bool finish=b.S>=path.Length;
                            if(finish)all++;
                            if(!finish&&hands&&idle>120)stops++;
                            bool good=n==goal&&choice==mask;
                            if(!hands&&!good)fail++;
                            hits+=hit;
                            rows.WriteLine($"{lon},{mode},{keys},{mask},{lag},{period},{(finish?"finish":idle>120?"waiting":"limit")},{goal},{choice},{step},{step*dt:F3},{taps},{idle},{hit},{air},{release},{b.Longest:F2}");
                        }
                    }
                }
            }
            Console.WriteLine($"Lane cases {total}, finish {all}, safe stop {stops}, wrong active {fail}, impacts {hits}.");
        }
    }
}
