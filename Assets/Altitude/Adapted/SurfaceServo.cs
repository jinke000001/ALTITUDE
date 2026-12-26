// Adapted from ControlSurface.cs, ArcadeAircraftPhysics, AliZarrar (2026).
// MIT. The complete original notice ships in StreamingAssets/Credits.
// Independent of the old input manager, fixed model axes and Aircraft singleton.
using UnityEngine;
namespace Altitude
{
    public sealed class SurfaceServo
    {
        readonly SportRig.Hinge hinge;
        readonly float limit,rate;
        float angle;
        public SurfaceServo(SportRig.Hinge joint,float degrees,float degreesPerSecond)
        {
            hinge=joint;limit=degrees;rate=degreesPerSecond;
        }
        public void Apply(float command,float dt,bool snap)
        {
            float target=Mathf.Clamp(command,-1f,1f)*limit;
            angle=snap?target:Mathf.MoveTowards(angle,target,rate*dt);
            hinge.Set(angle);
        }
    }
}
