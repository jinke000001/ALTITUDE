using UnityEngine;
using static UnityEngine.Mathf;
namespace Altitude
{
    // Offline projection of Scout.Place and AviationUI.Cue, using the same
    // 60 Hz damper constants. FOV and roll follow the unmodified sport.
    sealed class RiverCamera
    {
        float pan,tilt,roll,boost,tan;
        Vector3 eye,xaxis,yaxis,zaxis;
        static Vector3 Direction(float pan,float tilt)=>new Vector3(Sin(pan)*Cos(tilt),Sin(tilt),Cos(pan)*Cos(tilt));
        static float Follow(float prior,float goal,float rate)=>LerpUnclamped(prior,goal,1-Exp(-rate/60));
        public void Reset(ValleyFlight v){pan=v.Heading;tilt=v.Climb;roll=v.Bank*Rad2Deg;boost=0;Place(v);}
        public void Place(ValleyFlight v)
        {
            pan=Follow(pan,v.Heading,8.7f);tilt=Follow(tilt,v.Climb,8.1f);
            roll=Follow(roll,v.Bank*Rad2Deg,9);
            boost=Follow(boost,InverseLerp(38,69,v.Speed),3.8f);
            eye=v.Position+Direction(pan,tilt+PI*.5f)*3.19f-Direction(pan,tilt)*(16.71f+.795f*boost);
            var aim=v.Position+Direction(v.Heading,v.Climb+PI*.5f)*(2.04f-.021f*Abs(roll))+v.Velocity.normalized*8.66f;
            zaxis=(aim-eye).normalized;
            var right=Vector3.Cross(Vector3.up,zaxis).normalized;
            var up=Vector3.Cross(zaxis,right);
            float bank=-roll*.116f*Deg2Rad;
            xaxis=right*Cos(bank)+up*Sin(bank);yaxis=up*Cos(bank)-right*Sin(bank);
            tan=Tan((38.2f+boost*3.91f)*Deg2Rad*.5f);
        }
        // The 0.1.43 white diamond is conditional. The player's
        // direction and the physical target aperture remain unchanged.
        public bool Diamond(HeadwaterTrack r,Vector3 aim,float aspect,out Vector3 preview)
        {
            preview=default;
            if(!r.Upstream||r.Done)return false;
            float distance=Clamp(r.Craft.Speed*2.55f,101,182);
            if(r.Station-r.Progress<distance+26)return false;
            bool upper=r.Choice&&Abs(r.Alternate.y-eye.y)<Abs(r.Target.Centre.y-eye.y);
            if(r.Choice&&upper!=(aim==r.Alternate))return false;
            preview=HeadwaterLine.Centre(r.Progress+distance,r.Outer||upper);
            Seen(preview,aspect,out float ax,out float ay,out float near);
            Seen(aim,aspect,out float bx,out float by,out float far);
            float dx=(ax-bx)*.5f/aspect,dy=(ay-by)*.5f;
            float bend=Sqrt(dx*dx+.46f*dy*dy);
            float alpha=far<0?1:SmoothStep(0,.97f,InverseLerp(.085f,.196f,bend));
            return near>34&&Abs(ax)<aspect*.918f&&Abs(ay)<.84f&&alpha>.025f;
        }
        public bool Seen(Vector3 point,float aspect,out float x,out float y,out float depth)
        {
            var q=point-eye;
            depth=Vector3.Dot(q,zaxis);
            float f=1/(Max(.01f,depth)*tan);
            x=Vector3.Dot(q,xaxis)*f;y=Vector3.Dot(q,yaxis)*f;
            float ui=Max(1080,1920/aspect);
            return depth>=21&&Abs(x)<aspect-166f/ui&&Abs(y)<1-132f/ui;
        }
    }
}
