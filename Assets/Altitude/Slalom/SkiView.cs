using UnityEngine;

namespace Altitude
{
    /// Work in the measured athlete frame so FBX axis corrections stay intact.
    /// Keep ankle targets fixed to the snow and solve knees forward each frame.
    sealed class SkiView
    {
        sealed class Bone
        {
            readonly Transform frame,part;
            readonly Quaternion rest;
            public readonly Vector3 Bind;
            public Bone(Transform root,SportRig rig,string name)
            {
                frame=root;part=rig.Part(name);
                Bind=Position;rest=Quaternion.Inverse(root.rotation)*part.rotation;
            }
            public Vector3 Position=>frame.InverseTransformPoint(part.position);
            public void Move(Vector3 point)=>part.position=frame.TransformPoint(point);
            public void Rotate(Quaternion delta)=>part.rotation=frame.rotation*delta*rest;
            public void Aim(Vector3 origin,Vector3 target)=>Rotate(Quaternion.FromToRotation(origin,target));
        }
        sealed class Side
        {
            readonly Bone upper,fore,pole,hip,knee,boot;
            readonly Vector3 shaft,thigh,calf;
            readonly float a,b,sign;
            public Side(Transform actor,SportRig rig,string label)
            {
                Bone Part(string name)=>new Bone(actor,rig,name+"_"+label);
                upper=Part("UpperArm");fore=Part("ForeArm");pole=Part("Pole");
                hip=Part("Thigh");knee=Part("Shin");boot=Part("Ski");
                sign=boot.Bind.x>0?1:-1;
                shaft=new Vector3(sign*.719f,.056f,-.684f)-pole.Bind;
                thigh=knee.Bind-hip.Bind;calf=boot.Bind-knee.Bind;
                a=thigh.magnitude;b=calf.magnitude;
            }
            public void Pose(float angle,float tuck,float wedge,float air,float poleTime)
            {
                float edge=angle*(.87f-.33f*wedge),rad=edge*Mathf.Deg2Rad;
                float sine=Mathf.Sin(rad);
                var ankle=new Vector3(sign*(.166f+.082f*wedge)+.166f*sine,
                    .166f*Mathf.Cos(rad)+.059f*Mathf.Abs(sine),-.024f+sign*.091f*sine);
                var h=hip.Position;
                var hf=ankle-h;
                float d=Mathf.Clamp(hf.magnitude,Mathf.Abs(a-b)+.0001f,a+b-.0001f);
                float along=(d*d+a*a-b*b)/(2*d);
                var forward=Vector3.ProjectOnPlane(Vector3.forward,hf).normalized;
                var joint=h+hf.normalized*along+forward*Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
                hip.Aim(thigh,joint-h);
                knee.Aim(calf,ankle-joint);
                boot.Rotate(Quaternion.Euler(-4.8f*air,-sign*7.7f*wedge,-edge));
                // Bring hands in under a tuck. The inside pole kisses the surface
                // as the downhill ski takes the load, outside arm stays extended.
                float reach=sign*Mathf.Clamp01(angle*sign/34);
                upper.Rotate(Quaternion.Euler(-20*tuck-3*sign*poleTime,0,
                    -angle*.35f+sign*(4-12*tuck+11*air)-reach*8));
                fore.Rotate(Quaternion.Euler(-34*tuck-5*sign*poleTime,sign*tuck*6,-angle*.3f));
                var hand=pole.Position;
                float x=sign*(.232f+.21f*air)-angle*.012f;
                float y=.055f+.11f*Mathf.Max(0,-sine*sign)+.29f*tuck+.044f*(1+sign*poleTime)-hand.y;
                x=Mathf.Clamp(x,-.66f,.66f);
                y=Mathf.Clamp(y,-.94f,-.16f);
                float z=-Mathf.Sqrt(Mathf.Max(.07f,shaft.sqrMagnitude-x*x-y*y));
                pole.Aim(shaft,new Vector3(x,y,z));
            }
        }
        readonly NorthPiste piste;
        readonly Transform actor;
        readonly Bone pelvis,body,head;
        readonly Side left,right;
        readonly FieldAudio ice,bite,wind,land;
        readonly SkiWake wake;
        float lean,compress,pitch,yaw,eyeGrade,eyeRoll,load,shock,shudder,clock,lift;
        public SkiView(Studio studio,Transform actor,NorthPiste piste)
        {
            this.piste=piste;this.actor=actor;
            var rig=new SportRig(studio,actor,"Gliders/Alpine","Helmet","Body",.239f);
            pelvis=new Bone(actor,rig,"Pelvis");body=new Bone(actor,rig,"Body");head=new Bone(actor,rig,"Helmet");
            left=new Side(actor,rig,"L");right=new Side(actor,rig,"R");
            ice=new FieldAudio(actor,"Ice");bite=new FieldAudio(actor,"Bite");
            wind=new FieldAudio(actor,"Air");land=new FieldAudio(actor,"Land",false);
            wake=new SkiWake(studio);
        }
        public void Reset()
        {
            clock=lean=compress=pitch=yaw=eyeGrade=eyeRoll=load=shock=shudder=lift=0;
            wake.Reset();
        }
        public void Strike(float hit,float sign)
        {
            shock=Mathf.Max(shock,hit);
            shudder=sign<0?1:-1;
            land.Play(.24f+hit*.55f,1.12f);
        }
        public void Land(float hardness)
        {
            shock=Mathf.Max(shock,hardness*.6f);
            shudder=0;
            land.Play(.2f+.63f*hardness,.88f+hardness*.13f);
        }
        public void Render(SkiRun ski,float dt,bool snap,float menu,float after,bool active,
                           out Vector3 eye,out Vector3 target,out float fov,out float roll)
        {
            float Ease(float rate)=>snap?1:1-Mathf.Exp(-dt*rate);
            float Chase(float from,float to,float rate)=>Mathf.LerpUnclamped(from,to,Ease(rate));
            bool preview=menu>=0;
            if(active||preview||after>0)piste.MoveLift(dt);
            if(active)clock+=dt;
            float coast=after>0?(1-Mathf.Exp(-after*1.86f)):0;
            float distance=Mathf.Min(ski.S,piste.Length)+coast*Mathf.Min(8,ski.Speed*.32f);
            float offset=ski.Offset;
            float v=ski.Speed*(1-coast),pace=Mathf.Clamp01(v/27);
            float air=Mathf.Clamp01(ski.Lift*2.65f);
            float weight=ski.Weight;
            // The clock stops at the line. Let the athlete rise and push the
            // heels out to brake as the body coasts into the runout.
            float settle=coast*coast;
            float tuck=ski.Tuck*(1-coast);
            float brake=Mathf.Max(ski.Plough*(1-coast),coast*(1-settle)*2.22f);
            float e=ski.Edge;
            float shift=Mathf.Clamp(e*1.56f,-1,1);
            float tilt=(.74f*shift+.26f*Mathf.Clamp(ski.Heading*2.3f,-1,1))*(1-coast);
            // The body balances the force being transmitted through the
            // edges. A planted ski can be turning hard before yaw catches up.
            float lateral=Mathf.Atan2(ski.EdgeLoad,9.81f)*Mathf.Rad2Deg;
            float angle=tilt*(20+14*pace)+.66f*lateral*(1-.46f*brake)*(1-coast);
            lean=Chase(lean,Mathf.Clamp(angle,-42,42)*(1-.66f*air),9.7f);
            float press=Mathf.Sin(lean*Mathf.Deg2Rad);
            float carve=press*press;
            load=Chase(load,Mathf.Clamp01(Mathf.Abs(ski.Slip)*10+Mathf.Abs(lean)/56+brake*.78f),14);
            float push=active?Mathf.Sin(clock*4.6f)*(1-pace):0;
            compress=Chase(compress,.087f*tuck+.124f*ski.Landing+.045f*air+.013f*load+.084f*carve,16);
            pitch=Chase(pitch,12*tuck-8*weight-4*air+5*ski.Landing+6*carve,9);
            shock*=Mathf.Exp(-dt*8.1f);
            var up=Vector3.up;
            var ground=piste.At(distance,offset);
            var forward=piste.At(distance+.6f,offset)-piste.At(distance-.6f,offset);
            var side=piste.At(distance,offset+.36f)-piste.At(distance,offset-.36f);
            var normal=Vector3.Cross(forward,side).normalized;
            var slope=Quaternion.LookRotation(forward,normal);
            var rotate=slope*Quaternion.Euler(-air*3.1f,ski.Heading*Mathf.Rad2Deg*(1-coast),0);
            var foot=ground+up*(ski.Lift+.019f);
            actor.SetPositionAndRotation(foot,rotate);
            pelvis.Move(pelvis.Bind-up*compress+Vector3.right*(.45f*press));
            pelvis.Rotate(Quaternion.Euler(0,0,-lean));
            body.Rotate(Quaternion.Euler(pitch,lean*.085f,-lean*.585f));
            head.Rotate(Quaternion.Euler(-3.6f-tuck*2,e*16,-lean*.27f));
            left.Pose(lean,tuck,brake,air,push);
            right.Pose(lean,tuck,brake,air,push);

            // Follow more of the travel direction than the board heading.
            // Avoid letting a rapid edge swap throw the horizon in the opposite direction.
            var travel=piste.Down(distance+v*.21f);
            var baseYaw=Mathf.Atan2(travel.x,travel.z)*Mathf.Rad2Deg;
            float cmd=baseYaw+(ski.Heading+ski.Slip)*Mathf.Rad2Deg*.54f*(1-coast);
            float nextYaw=Mathf.LerpAngle(yaw,cmd,Ease(7.2f));
            // A snowbank reverses the skis in one physics step. Let the camera
            // pivot toward that heading over several frames instead of snapping.
            yaw=snap?nextYaw:yaw+Mathf.Clamp(nextYaw-yaw,-54*dt,54*dt);
            eyeGrade=Chase(eyeGrade,piste.Grade(distance+v*.09f),6.3f);
            eyeRoll=Chase(eyeRoll,-lean*.041f,6.7f);
            lift=Chase(lift,ski.Lift*.59f,9);
            var face=Quaternion.AngleAxis(yaw,up)*Vector3.forward;
            var rightward=Vector3.Cross(up,face);
            // Let the horizon into frame on a steep pitch without moving
            // the skier in front of the next gate. Keep the boom above the snow.
            float balance=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.12f,.365f,eyeGrade));
            float gaze=eyeGrade-.086f*balance;
            float shiftY=.052f+.02f*balance;
            float pull=4.98f+.18f*pace+.83f*coast;
            float bias=lean*.017f;
            float bump=shock*.067f*Mathf.Sin(clock*53);
            float rise=2.02f+shiftY+gaze*pull+lift+bump;
            eye=ground-face*pull+up*rise+rightward*(bias*.34f);
            target=ground+face*2.46f+up*(1.74f+shiftY-gaze*2.46f+lift+.042f*tuck)
                +rightward*(bias+shudder*shock*.095f);
            fov=49f+4.25f*pace+1.3f*tuck;
            roll=eyeRoll+shudder*shock*.63f;
            if(preview){
                var dir=piste.Down(0);
                var r=piste.Right(0);
                eye=ground-dir*4.45f-r*(1.75f+.32f*Mathf.Sin(menu*.27f))+up*2.74f;
                target=ground+dir*.86f-r*1.43f+up*.87f;
                fov=39;roll=0;
            }
            float snow=active&&ski.Grounded?Mathf.Clamp01(v*.1f):0;
            ice.Level(snow*(.27f+.28f*pace),.71f+.54f*pace,dt);
            bite.Level(snow*(load*.53f+ski.Powder*.26f),.82f+.32f*pace,dt,24);
            wind.Level(active?.46f*pace*pace:preview?.084f:0,.75f+.42f*pace,dt);
            if(active||after>0){
                // Coasting beneath the result card keeps its own visual time.
                // Pausing the race must still freeze the wake immediately.
                float runout=after>0&&ski.Grounded?Mathf.Clamp01(v*.08f)*Mathf.Clamp01(1-after*2.2f):0;
                wake.Spray(dt,foot,rotate,v,Mathf.Max(snow,runout),lean,load,brake,shock);
            }
        }
    }
}
