using UnityEngine;

namespace Altitude
{
    public sealed class RearCamera
    {
        readonly Camera camera;
        readonly IRoadLine path;
        readonly Transform body,vehicle;
        float heading,hit,lean,shockTime,driftLag,accelFlex;
        readonly bool trail;
        readonly Vector2 parallax;

        public RearCamera(Studio studio,IRoadLine road,Transform root,Transform chassis)
        {
            camera=studio.Cam;path=road;vehicle=root;body=chassis;
            parallax=new Vector2(.97f,.32f);
            trail=RunEvidence.Arg("-altLens","trail")=="trail";
        }
        public void Shock(float v) { if(v>hit){hit=v;shockTime=0;} }
        public void Place(RallyCar car,float dt,bool snap=false,float arrival=0)
        {
            float brakeRoll=arrival>0?(1-Mathf.Exp(-1.15f*arrival))*car.Speed/1.15f:0;
            var s=car.S+brakeRoll;
            Vector3 p=path.Point(s,car.Offset,.018f);
            Quaternion q=path.Rotation(s)*Quaternion.AngleAxis(car.Heading*Mathf.Rad2Deg,Vector3.up);
            vehicle.SetPositionAndRotation(p,q);
            body.localPosition=new Vector3(0,car.Heave,0);
            body.localRotation=Quaternion.Euler(-car.Pitch*Mathf.Rad2Deg,0,-car.Roll*Mathf.Rad2Deg);
            Shader.SetGlobalVector("_CarPos",new Vector4(p.x,p.y,p.z,path.Lab?0:1));
            Shader.SetGlobalVector("_CarAim",q*Vector3.forward);
            Shader.SetGlobalVector("_CarSide",q*Vector3.right);
            // Forza-style dynamic chase framing: lag slightly into the drift angle so the
            // rear 3/4 wide-body haunches, mudflaps and counter-steer shine while keeping sightlines clear.
            float speed=car.Speed;
            float preview=path.Bearing(s+Mathf.Clamp(5+speed*.48f,5,24))-path.Bearing(s);
            float bias=trail?-.20f:.18f;
            float slipRate=snap?1:1-Mathf.Exp(-dt*5.8f);
            float targetLag=path.Lab?0:Mathf.Clamp(car.Slip*1.55f,-.42f,.42f);
            driftLag=Mathf.Lerp(driftLag,targetLag,slipRate);
            float targetFlex=path.Lab?0:Mathf.Clamp(car.LongAccel*.042f,-.32f,.36f);
            accelFlex=Mathf.Lerp(accelFlex,targetFlex,snap?1:1-Mathf.Exp(-dt*6.4f));
            // Above normal cornering slip, ease the lens towards the velocity
            // vector so the player can see the countersteer and the exit.
            float drift=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.16f,.38f,Mathf.Abs(driftLag)));
            float target=path.Bearing(s)+car.Heading*.64f+Mathf.Clamp(preview*bias,-.15f,.15f)+driftLag*(.24f+.34f*drift);
            if(arrival>0)target+=Mathf.SmoothStep(0,.34f,Mathf.Clamp01(arrival/3.7f));
            float alpha=snap?1:1-Mathf.Exp(-dt*(trail?10.2f:12.6f));
            heading=Mathf.Lerp(heading,target,alpha);
            lean=Mathf.Lerp(lean,Mathf.Clamp((car.Roll-path.Bank(s))*.46f+driftLag*.055f,-.038f,.038f),alpha*.78f);
            if(snap){hit=lean=driftLag=accelFlex=0;}
            var f=new Vector3(Mathf.Sin(heading),0,Mathf.Cos(heading));
            // Only the short route opens on the lake. Blend to the regular chase by 135 m.
            float opening=path.Lab||path.EchoStart!=0?0:1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(3,135,s));
            float dist=(path.Lab?6.9f:6.78f)+speed*.014f+accelFlex-.68f*opening;
            var behind=p-f*dist;
            var anchor=path.Point(s-dist);
            var right=path.Rotation(s-dist)*Vector3.right;
            // Track the outside of the first corner briefly to separate the
            // bridge lamps from the foreground guardrail. Fade by the first apex.
            float reveal=opening*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(8,103,s)));
            float slide=parallax.x*reveal-driftLag*(.78f-.61f*drift);
            behind-=right*slide;
            float side=Vector3.Dot(behind-anchor,right);
            behind-=right*(side-Mathf.Clamp(side,-3.68f,3.68f));
            behind.y=anchor.y+(path.Lab?2.62f:2.08f)+.005f*speed+Mathf.SmoothStep(0,.84f,arrival*.235f)-.34f*opening;
            shockTime+=dt;
            hit*=Mathf.Exp(-dt*9);
            float roadBuzz=car.RoadRumble*.013f*Mathf.Sin(s*6.4f);
            behind+=Vector3.up*(hit*.14f*Mathf.Sin(shockTime*55)+roadBuzz)+right*(car.RoadRumble*.008f*Mathf.Cos(s*4.9f));
            float angle=(path.Bearing(s)-heading)+Mathf.Clamp(preview*(trail?.18f:.23f),-.15f,.15f)+car.Heading*.44f;
            // The quicker pitch adjustment keeps the first braking zone in sight.
            float open=path.Lab?0:1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(5,72,s));
            Vector3 aim=p+Vector3.up*(path.Lab?1.04f:1.22f+.20f*open+.15f*opening)+(Quaternion.Euler(0,angle*Mathf.Rad2Deg,0)*f)*4.5f;
            aim.y+=path.Grade(s)*4.5f;
            aim+=right*(parallax.x*reveal*.45f+driftLag*(-.24f+.81f*drift));
            behind.y+=parallax.y*reveal;
            camera.transform.SetPositionAndRotation(behind,Quaternion.LookRotation(aim-behind)*Quaternion.AngleAxis(lean*Mathf.Rad2Deg,Vector3.forward));
            Shader.SetGlobalVector("_RoadEye",new Vector4(s-dist-path.EchoStart,Mathf.Clamp(side,-3.68f,3.68f),behind.y-anchor.y,0));
            camera.fieldOfView=(path.Lab?43.5f:46.8f+1.7f*open+4.6f*opening)+Mathf.SmoothStep(0,7.4f,speed/42);
        }
    }
}
