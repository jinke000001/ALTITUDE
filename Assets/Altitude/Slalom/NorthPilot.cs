using UnityEngine;
using static UnityEngine.Mathf;

namespace Altitude
{
    /// Input-only test driver. No references to this class in the physics loop.
    public static class NorthPilot
    {
        public static void Read(NorthRace race,bool keys,bool shelf,bool wide,out float turn,out float push,out float brake)
        {
            var piste=race.Piste;
            var skis=race.Skis;
            int next=race.Next;
            float x=next<piste.GateCount?piste.Lane(next,shelf):0;
            float s=next<piste.GateCount?piste.Gate(next):piste.Length;
            if(wide)x=piste.Prefix==0?x*.53f:x-Sign(x)*Min(Abs(x)*.47f,3.1f);
            float lateral=skis.Speed*Sin(skis.Heading+skis.Slip);
            if(keys&&!wide&&piste.Prefix>0){
                // Allow the outside ski to finish the carve. This threshold is
                // also usable with key changes every 100–170 ms.
                float predicted=x-skis.Offset-lateral*(.59f-.035f*Clamp01((skis.Speed-26)/5));
                turn=Abs(predicted)>Max(1.15f,.08f*(s-race.Distance))?Sign(predicted):0;
                push=1;brake=0;return;
            }
            float error=x-skis.Offset-lateral*.47f;
            float steer=Atan(error/Max(8,s-race.Distance))*1.68f;
            turn=keys?(Abs(steer)<.105f?0:Sign(steer)):Clamp(steer,-.86f,.86f);
            push=wide||Abs(steer)>.43f?0:1;
            brake=wide&&skis.Speed>21?1:0;
        }
    }
}
