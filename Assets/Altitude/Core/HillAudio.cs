using UnityEngine;
namespace Altitude
{
    public sealed class HillAudio
    {
        readonly AudioSource engine,rain,air,tires,impact,exhaust;
        float rev=.37f,cooldown,popCooldown,lastBackfire;
        public HillAudio(Transform root)
        {
            AudioSource Make(string name,bool loop){
                var a=root.gameObject.AddComponent<AudioSource>();
                a.clip=Resources.Load<AudioClip>("Audio/"+name);
                a.spatialBlend=0;
                a.volume=0;
                a.loop=loop;
                a.playOnAwake=loop;
                if(loop)a.Play();
                return a;
            }
            engine=Make("Engine",true);rain=Make("Rain",true);
            air=Make("Air",true);tires=Make("Slip",true);impact=Make("Barrier",false);
            exhaust=root.gameObject.AddComponent<AudioSource>();
            exhaust.clip=BuildBackfireClip();
            exhaust.spatialBlend=0;exhaust.volume=0;exhaust.loop=false;exhaust.playOnAwake=false;
        }
        static AudioClip BuildBackfireClip()
        {
            const int hz=44100;
            int samples=(int)(hz*.15f);
            var data=new float[samples];
            uint state=0x5A17C391u;
            float lp=0,lp2=0;
            for(int i=0;i<samples;i++){
                float t=(float)i/hz;
                // Two quick rally overrun crackles + warm exhaust thump.
                float env=Mathf.Exp(-t*38f)+.52f*Mathf.Exp(-Mathf.Max(0,t-.048f)*55f)*(t>.048f?1:0);
                state=state*1664525u+1013904223u;
                float n=((state>>8)&0xFFFF)/32768f-1f;
                lp+=.26f*(n-lp);
                lp2+=.08f*(lp-lp2);
                float thump=Mathf.Sin(t*2*Mathf.PI*(108f-45f*t))*Mathf.Exp(-t*28f);
                data[i]=Mathf.Clamp((lp*.78f+lp2*.42f+thump*.58f)*env*.85f,-1f,1f);
            }
            var clip=AudioClip.Create("RallyBackfire",samples,1,hz,false);
            clip.SetData(data,0);
            return clip;
        }
        public void Drive(RallyCar car,Axes a,float hit,float dt,bool running,bool wet,bool muted)
        {
            float v=car.Speed;
            float amount=muted?0:running?.88f:.09f;
            float f=1-Mathf.Exp(-14*dt);
            float gearTone=.36f+car.Rpm*1.28f+(car.Gear-1)*.032f+.11f*a.Gas-.22f*car.ShiftCut;
            if(car.Coupe)gearTone+=.045f+car.Rpm*.078f;
            rev=Mathf.Lerp(rev,Mathf.Clamp(gearTone,.30f,1.88f),f);
            engine.pitch=rev;
            float cutDip=1-.38f*car.ShiftCut;
            engine.volume=Mathf.Lerp(engine.volume,amount*(.12f+.27f*a.Gas+.055f*rev)*cutDip,f);
            rain.volume=Mathf.Lerp(rain.volume,wet&&!muted?(running?.87f:.44f):0,f);
            air.volume=Mathf.Lerp(air.volume,amount*Mathf.Clamp01(v/41)*.115f,f);
            air.pitch=.78f+.012f*v;
            float slipMag=Mathf.Abs(car.Slip);
            float driftCue=Mathf.InverseLerp(.022f,.24f,slipMag);
            float skid=car.Handbrake?Mathf.Max(a.Brake,.85f):a.Brake;
            tires.volume=Mathf.Lerp(tires.volume,amount*(.36f*driftCue+.19f*skid*Mathf.Clamp01(v/17)),f);
            tires.pitch=.76f+Mathf.Min(1,v*.026f)*.34f+.16f*driftCue;
            cooldown-=dt;popCooldown-=dt;
            if(running&&!muted&&car.Backfire>.45f&&lastBackfire<=.45f&&popCooldown<=0){
                popCooldown=.22f;
                exhaust.pitch=.86f+Mathf.Clamp01(v/42f)*.24f+Mathf.Sin(car.S*.7f)*.06f;
                exhaust.volume=Mathf.Clamp01(.22f+.32f*car.Backfire);
                exhaust.Play();
            }
            lastBackfire=car.Backfire;
            if(running&&hit>.07f&&cooldown<=0&&!muted){
                cooldown=.37f;impact.pitch=.86f+.2f*hit;impact.volume=Mathf.Clamp01(.25f+.72f*hit);impact.Play();
            }
        }
    }
}
