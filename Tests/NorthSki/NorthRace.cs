using UnityEngine;
using static UnityEngine.Mathf;

namespace Altitude
{
    /// Handles only pass/fail, post contact, pressure and recovery. A gate pair
    /// consumes one station, whichever side the skier approaches from.
    public sealed class NorthRace
    {
        public readonly NorthPiste Piste;
        public readonly SkiRun Skis=new SkiRun();
        public int Next{get;private set;}
        public int Tight{get;private set;}
        public int Passed{get;private set;}
        public int Posts{get;private set;}
        public int Shelf{get;private set;}
        public int Misses=>Next-Passed;
        public bool Finished=>Skis.S>=Piste.Length;
        public float Distance=>Min(Piste.Length,Skis.S);
        public float Deviation{get;private set;}
        public bool LastShelf{get;private set;}
        public bool LastPost{get;private set;}
        public bool LastTight=>Abs(Deviation)<=SnowBowl.Tight;
        public bool LastInside=>Abs(Deviation)<=SnowBowl.Wide;
        public float Graze{get;private set;}
        float snag;
        bool brushing;
        public NorthRace(NorthPiste piste){Piste=piste;}
        public void Reset(bool rescue=false)
        {
            if(!rescue){
                Next=Passed=Tight=Posts=Shelf=0;
                Skis.Reset();
            }else if(!Finished){
                float stop=Next==0?0:Piste.Gate(Next-1)+.03f;
                float s=Min(Distance,Max(stop,Distance-11));
                // Project back onto the same snow track. Do not hand a skier
                // who chose the blue line the other path after recovery.
                Skis.Reset(s,Piste.Packed(s,Skis.Offset));
            }
            snag=Graze=Deviation=0;LastShelf=LastPost=brushing=false;
        }
        public void Step(float steer,float pitch,float push,float brake,bool keys)
        {
            if(Finished)return;
            const float dt=1f/120;
            float s=Distance,x=Skis.Offset;
            Graze=0;
            Skis.StepTrail(steer,pitch,push,Max(brake,.63f*Clamp01(snag*7)),Piste.Grade(s),Piste.Packed(s,x),
                Piste.Launch(s,x,Skis.Speed),keys);
            snag=Max(0,snag-dt);
            float offset=Skis.Offset;
            if(Abs(offset)<22)brushing=false;
            bool graze=Skis.Grounded&&Abs(offset)>24.6f&&Abs(offset-x)>dt*.8f;
            if(!brushing&&(graze||Skis.Impact>.04f)){
                brushing=true;Graze=Max(Skis.Impact,.12f);
            }
            if(Next>=Piste.GateCount||Distance<Piste.Gate(Next))return;
            float t=InverseLerp(s,Distance,Piste.Gate(Next));
            Register(Lerp(x,offset,t));
        }
        internal void Register(float x)
        {
            float dev=x-Piste.Lane(Next),other=x-Piste.Lane(Next,true);
            LastShelf=Abs(other)<Abs(dev);
            Deviation=LastShelf?other:dev;
            LastPost=Abs(Abs(Deviation)-SnowBowl.Wide)<.27f;
            if(LastInside){Passed++;if(LastShelf)Shelf++;}
            if(LastTight)Tight++;
            if(LastPost){Posts++;snag=.23f;}
            Next++;
        }
    }
}
