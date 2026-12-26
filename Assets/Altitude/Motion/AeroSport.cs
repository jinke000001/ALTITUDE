using UnityEngine;
namespace Altitude
{
    /// Shared for powered and unpowered flight. Rescue requests are consumed
    /// by the game at the end of the tick, after recording the actual impact.
    public abstract class AeroSport : Discipline
    {
        public string Failure {get;protected set;}
        public int Misses {get;protected set;}
        public virtual float Penalty=>1.5f*Misses;
        public abstract string Counts {get;}
        public abstract Vector3 Beacon {get;}
        public virtual Vector3 Alternate=>default;
        public virtual float Width=>18;
        public virtual float HalfHeight=>21;
        public abstract float Altitude {get;}
        public virtual string Status=>null;
        public bool Timed;
        protected bool warp;
        protected AeroSport(Studio s,Highlands w,RunEvidence log):base(s,w,log,false){}
        protected Vector3 Protect(Vector3 eye,Vector3 focus)
        {
            // Clip the boom against the deck if it crosses between top and bottom.
            // Raising the eye underneath the arch would cause a camera pop.
            for(int k=1;k<=8;k++){
                var p=Vector3.Lerp(focus,eye,k*.125f);
                bool bridge=AirTrack.BridgeMargin(p,.35f)<0;
                float floor=world.Flight.Height(p.x,p.z);
                if(!bridge&&p.y>=floor+.46f)continue;
                if(!bridge&&k>=6&&floor-p.y<1.4f){
                    eye.y+=Mathf.Max(0,floor+.52f-p.y)*8/k;
                    continue;
                }
                return Vector3.Lerp(focus,eye,Mathf.Max(.14f,(k-1.2f)*.125f));
            }
            return eye;
        }
    }
}
