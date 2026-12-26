using UnityEngine;
using static UnityEngine.Mathf;
namespace Altitude
{
    /// Renders Swift and its harness. Reads the physical body, never steers or snaps it.
    public sealed class WingView
    {
        readonly Transform actor,silk,pack;
        readonly Vector3 mount,fin;
        readonly SportRig.Hinge spine,head,tail;
        readonly Limb left,right;
        readonly Camera camera;
        readonly float silkScale;
        float heading,look,rollView,spread,brakes,steer,pull;
        bool cold=true,leaping;
        static Quaternion Axis(float angle,Vector3 axis)=>Quaternion.AngleAxis(angle,axis);
        static float Ease(float x,float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,x));
        // Swift's shoe and hand are part of the lower leg and forearm respectively.
        // Measure their bind directions before the actor is ever posed.
        sealed class Limb
        {
            readonly SportRig.Hinge arm,wing,elbow,thigh,knee;
            readonly float side;
            readonly Vector3 panel,fist,sole;
            public Limb(SportRig rig,Transform root,string suffix)
            {
                arm=rig.Joint("UpperArm_"+suffix,Vector3.forward);
                wing=rig.Joint("Wing_"+suffix,Vector3.forward);
                elbow=rig.Joint("ForeArm_"+suffix,Vector3.up);
                thigh=rig.Joint("Thigh_"+suffix,Vector3.up);
                knee=rig.Joint("Shin_"+suffix,Vector3.right);
                panel=wing.Piece.localScale;
                side=root.InverseTransformPoint(arm.Piece.position).x<0?-1:1;
                var hand=root.TransformPoint(new Vector3(side*.815f,.002f,.077f));
                fist=elbow.Piece.InverseTransformPoint(hand);
                var normal=new Vector3(side*.115f,.185f,-.965f).normalized;
                sole=knee.Piece.InverseTransformDirection(root.TransformDirection(normal));
            }
            // Solve the upper arm triangle before the forearm. Keep the elbows out and
            // blend the rotations so the initially extended arms do not cross the torso.
            void Reach(Vector3 goal,Vector3 pole,float weight)
            {
                var a=arm.Piece;var e=elbow.Piece;
                var origin=a.position;
                var fore=e.position;
                var u=fore-origin;
                var v=e.TransformPoint(fist)-fore;
                var line=goal-origin;
                float len=Clamp(line.magnitude,Abs(u.magnitude-v.magnitude)+.005f,u.magnitude+v.magnitude-.005f);
                var direction=line.normalized;
                var outwards=Vector3.ProjectOnPlane(pole,direction).normalized;
                float along=(u.sqrMagnitude-v.sqrMagnitude+len*len)/(2*len);
                float radius=Sqrt(Max(0,u.sqrMagnitude-along*along));
                var bend=direction*along+outwards*radius;
                var neutralArm=a.localRotation;
                var neutralElbow=e.localRotation;
                a.rotation=Quaternion.FromToRotation(u,bend)*a.rotation;
                e.rotation=Quaternion.FromToRotation(e.TransformPoint(fist)-e.position,
                    direction*len-bend)*e.rotation;
                e.localRotation=Quaternion.Slerp(neutralElbow,e.localRotation,weight);
                a.localRotation=Quaternion.Slerp(neutralArm,a.localRotation,weight);
            }
            public void Set(float pressure,float sweep,float hang,float fold,float tuck,float legPitch,
                            Transform silk,Quaternion yaw,float reach,float brake,float steer,float release)
            {
                float twist=side*pressure-sweep;
                wing.Set(twist);arm.Set(twist);
                wing.Piece.localScale=panel*(1-.998f*fold);
                elbow.Set(side*(-1.4f-1.4f*pressure));
                thigh.Set(side*10.8f*hang);
                knee.Set(Lerp(tuck+side*sweep*1.4f,12,hang));
                if(hang>0){
                    var leg=thigh.Piece;
                    leg.rotation=Axis(legPitch*hang,yaw*Vector3.right)*leg.rotation;
                    var boot=knee.Piece;
                    var flat=Quaternion.FromToRotation(boot.TransformDirection(sole),-Vector3.up);
                    boot.rotation=Quaternion.Slerp(Quaternion.identity,flat,hang)*boot.rotation;
                }
                if(reach>0){
                    var ring=new Vector3(side*.193f,.407f,.032f);
                    var toggle=new Vector3(side*.152f,.185f,-.052f);
                    float pull=Clamp01(brake+.72f*side*steer);
                    var grip=silk.TransformPoint(Vector3.Lerp(ring,toggle,pull));
                    var down=arm.Piece.position+yaw*new Vector3(side*.12f,-.698f,.12f);
                    var sweepOut=yaw*new Vector3(side*.29f,.12f,.25f)*Sin(PI*release);
                    var pole=yaw*new Vector3(side,-.48f,.44f-.82f*release);
                    Reach(Vector3.Lerp(grip,down,release)+sweepOut,pole,reach);
                }
            }
        }
        static Transform ImportedRoot(Transform item,Transform parent)
        {
            while(item.parent!=parent&&item.parent!=null)item=item.parent;
            return item;
        }
        public WingView(Studio s,Transform actor)
        {
            this.actor=actor;camera=s.Cam;
            var rig=new SportRig(s,actor,"Gliders/Swift","Helmet","Body",.554f);
            pack=rig.Part("Pack");
            mount=pack.InverseTransformDirection(actor.TransformDirection(Vector3.up));
            spine=rig.Joint("Body",Vector3.right);
            head=rig.Joint("Helmet",Vector3.up);
            tail=rig.Joint("Tail",Vector3.right);fin=tail.Piece.localScale;
            left=new Limb(rig,actor,"L");right=new Limb(rig,actor,"R");
            silk=Geometry.Node(actor,"Harness");
            var chute=new SportRig(s,silk,"Gliders/Chute",null,null,0);
            // Both assets share the exporter axes. Unlike Swift, Chute has no
            // forward marker. Carry over the 180° import correction if needed.
            var bodyRoot=ImportedRoot(rig.Part("Pelvis"),actor);
            var lines=chute.Part("Lines");
            var chuteRoot=ImportedRoot(lines,silk);
            if(Vector3.Dot(bodyRoot.TransformDirection(Vector3.forward),chuteRoot.TransformDirection(Vector3.forward))<-.99f)
                chuteRoot.Rotate(Vector3.up,180,Space.Self);
            float rise=Vector3.Distance(chute.Part("Canopy").position,lines.position);
            silkScale=rise>.01f?4.465f/rise:1;
            Reset();
        }
        public void Reset()
        {
            cold=true;
            silk.gameObject.SetActive(false);
        }
        public void Render(WingMotion motion,float dt,bool snap,float menu,float after,bool active,
                           out Vector3 eye,out Vector3 target,out float fov,out float roll)
        {
            bool preview=menu>=0;
            if(cold)leaping=motion.Elapsed<.5f&&motion.Speed<15&&motion.Deploy==0;
            snap|=cold;cold=false;
            if(!preview&&!active&&!motion.Finished)dt=0;
            Vector3 direction=motion.Direction;
            float yaw=Atan2(direction.x,direction.z)*Rad2Deg;
            float angle=-Atan2(direction.y,Sqrt(direction.x*direction.x+direction.z*direction.z))*Rad2Deg;
            float d=motion.Deploy,hang=Ease(d,.11f,.93f),fold=Ease(d,.06f,.58f);
            float reach=Ease(d,.19f,.85f);
            float ground=motion.Landed?Ease(after,0,.42f):0;
            float release=motion.Landed?Ease(after,.4f,1.21f):0;
            float spill=motion.Landed?Ease(after,.77f,3.12f):0;
            float crouch=motion.Landed?Ease(after,0,.17f)*(1-Ease(after,.17f,.95f)):0;
            float bank=motion.Bank*(1-ground);
            var forward=Axis(yaw,Vector3.up);
            float follow=snap?1:1-Exp(-Max(0,dt)*13);
            brakes=Lerp(brakes,motion.Landed?1:motion.Brake,follow);
            steer=Lerp(steer,motion.Turn,follow);
            pull=Lerp(pull,motion.Pitch,follow);
            float launch=leaping?(1-Ease(motion.Elapsed,2.9f,5.7f))*(1-Ease(d,0,.2f)):0;
            float dive=Clamp(.70f*angle-13-3.6f*pull,-40,68);
            dive=Lerp(dive,Clamp(.30f*angle-6-5*pull,-17,20),launch);
            var root=forward*Axis(Lerp(dive,-90,hang),Vector3.right)*
                Axis(-bank*.88f*(1-hang),Vector3.forward);
            // Touch is at hip height 0.96 m. The tread plane is 0.55625 m below
            // each knee. Recoil about the planted knee axes, not the scene origin.
            float legPitch=-23.36f-19*crouch;
            float rad=legPitch*Deg2Rad;
            float lift=.55625f+.014f*Sin(rad)+.445857f*Cos(rad)-.96f;
            float back=.189638f-.014f*Cos(rad)+.445857f*Sin(rad);
            var pelvis=motion.Position+forward*new Vector3(0,lift*hang,back*hang);
            actor.SetPositionAndRotation(pelvis,root);
            float force=Clamp(.55f+brakes*.83f+pull*.46f,-.6f,1.15f);
            float sweep=Clamp(bank/78f,-1,1)*.81f;
            float tuck=Clamp(-pull*2.2f+brakes*.63f,-2.2f,2.2f);
            float lean=5+13*crouch+3*ground;
            spine.Set(Lerp(-1.8f-pull*.94f,lean,hang));
            if(hang>0)spine.Piece.rotation=Axis(-bank*.46f*hang,forward*Vector3.forward)*spine.Piece.rotation;
            float scan=Clamp(steer*11+bank*.09f,-16,16);
            head.Set(scan*(1-hang));
            if(hang>0){
                // A prone helmet faces down the valley, not up at the canopy.
                head.Piece.rotation=Axis(scan*hang,Vector3.up)*Axis((84-lean)*hang,forward*Vector3.right)*head.Piece.rotation;
            }
            tail.Set(Clamp(tuck,-2,2));
            tail.Piece.localScale=fin*(1-.998f*Ease(d,.15f,.76f));
            if(silk.gameObject.activeSelf!=(d>0))silk.gameObject.SetActive(d>0);
            if(d>0){
                var rig=forward*Axis(-64*spill,Vector3.up)*Axis(-bank*Lerp(.31f,.62f,hang),Vector3.forward)*
                    Axis(Lerp(-36,7-5*brakes,hang)-111.8f*spill,Vector3.right);
                float length=Ease(d,0,.68f),fill=Ease(d,.15f,.98f);
                float span=(.03f+.97f*fill)*(1-.31f*spill);
                // Embed both riser ends in the pack when the matted wing falls to
                // one side. The lowest edge settles just above the meadow plane.
                var normal=pack.TransformDirection(mount);
                float recess=.11f*span*Abs(Vector3.Dot(rig*Vector3.right,normal));
                silk.SetPositionAndRotation(pack.position+normal*(.052f-recess),rig);
                silk.localScale=new Vector3(span,(.015f+.985f*length)*(1-.16f*spill),
                    (.055f+.945f*fill)*(1-.914f*spill))*silkScale;
            }
            left.Set(force,sweep,hang,fold,tuck,legPitch,silk,forward,reach,brakes,steer,release);
            right.Set(force,sweep,hang,fold,tuck,legPitch,silk,forward,reach,brakes,steer,release);
            // At low launch speed gravity changes the flight path rapidly.
            // Follow the diver's intent until the airspeed stabilizes. Neither
            // gates nor target locations influence this boom.
            float down=Clamp(4.3f+.68f*angle,-21,60);
            down=Lerp(down,17.9f+.078f*angle-3*pull,launch);
            down=Lerp(down,22+4.5f*brakes-14.5f*spill,Ease(d,.018f,.86f));
            if(preview)down=18;
            float speed=Clamp01((motion.Speed-16)/47);
            float narrow=InverseLerp(1.78f,1.33f,camera.aspect);
            float goal=Lerp(49+6.7f*speed,46,hang)+narrow*3+(preview?0:3.3f*launch);
            float orbit=preview?14+8*Sin(menu*.28f):21*Ease(after,0,2.5f);
            float move=snap?1:1-Exp(-Max(0,dt)*10);
            heading=LerpAngle(heading,yaw+orbit,move);
            look=Lerp(look,down,move);
            rollView=Lerp(rollView,-bank*.057f,move);
            spread=Lerp(spread,goal,move);
            roll=rollView;fov=spread;
            float distance=Lerp(5.33f,10.35f,Ease(d,.045f,.75f));
            float diameter=2*distance*Tan(fov*.5f*Deg2Rad);
            var view=Axis(heading,Vector3.up)*Axis(look,Vector3.right);
            float horizontal=preview?-.208f*Clamp(camera.aspect,1,2.6f):.025f*steer;
            float up=preview?.082f:Lerp(.25f-.028f*launch-.025f*Abs(bank)/78,
                .232f-.1f*spill,hang);
            var aim=motion.Position+view*new Vector3(horizontal*diameter,up*diameter,0);
            eye=aim-view*Vector3.forward*distance;
            target=aim+view*Vector3.forward*4;
        }
    }
}
