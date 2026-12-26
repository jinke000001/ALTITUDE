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
        float heading,look,rollView,spread,brakes,steer;
        bool cold=true;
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
                    var down=arm.Piece.position+yaw*new Vector3(side*.15f,-.64f,.15f);
                    var pole=yaw*new Vector3(side,-.48f,.44f);
                    Reach(Vector3.Lerp(grip,down,release),pole,reach);
                }
            }
        }
        public WingView(Studio s,Transform actor)
        {
            this.actor=actor;camera=s.Cam;
            var rig=new SportRig(s,actor,"Gliders/Swift","Helmet","Body",.554f);
            pack=rig.Part("Pack");
            mount=pack.InverseTransformDirection(actor.TransformDirection(Vector3.up))*.07f;
            spine=rig.Joint("Body",Vector3.right);
            head=rig.Joint("Helmet",Vector3.up);
            tail=rig.Joint("Tail",Vector3.right);fin=tail.Piece.localScale;
            left=new Limb(rig,actor,"L");right=new Limb(rig,actor,"R");
            silk=Geometry.Node(actor,"Harness");
            var chute=new SportRig(s,silk,"Gliders/Chute",null,null,0);
            float rise=Vector3.Distance(chute.Part("Canopy").position,chute.Part("Lines").position);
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
            float dive=Clamp(.73f*angle-13-3.6f*motion.Pitch,-40,68);
            var root=forward*Axis(Lerp(dive,-90,hang),Vector3.right)*
                Axis(-bank*.88f*(1-hang),Vector3.forward);
            // Touch is at hip height 0.96 m. The tread plane is 0.55625 m below
            // each knee. Recoil about the planted knee axes, not the scene origin.
            float legPitch=-23.36f-19*crouch;
            float rad=legPitch*Deg2Rad;
            float lift=.55625f+.014f*Sin(rad)+.44584f*Cos(rad)-.96f;
            float back=.1896f+.014f*Cos(rad)+.44584f*Sin(rad);
            var pelvis=motion.Position+forward*new Vector3(0,lift*hang,back*hang);
            actor.SetPositionAndRotation(pelvis,root);
            float force=Clamp(.55f+motion.Brake*.83f+motion.Pitch*.46f,-.6f,1.15f);
            float sweep=Clamp(bank/78f,-1,1)*.81f;
            float tuck=Clamp(-motion.Pitch*2.2f+motion.Brake*.63f,-2.2f,2.2f);
            float follow=snap?1:1-Exp(-Max(0,dt)*13);
            brakes=Lerp(brakes,motion.Landed?1:motion.Brake,follow);
            steer=Lerp(steer,motion.Turn,follow);
            spine.Set(Lerp(-1.8f-motion.Pitch*.94f,5+13*crouch+3*ground,hang));
            if(hang>0)spine.Piece.rotation=Axis(-bank*.46f*hang,forward*Vector3.forward)*spine.Piece.rotation;
            head.Set(Clamp(steer*11+bank*.09f,-16,16)*(1-hang));
            tail.Set(Clamp(tuck,-2,2));
            tail.Piece.localScale=fin*(1-.998f*Ease(d,.15f,.76f));
            if(silk.gameObject.activeSelf!=(d>0))silk.gameObject.SetActive(d>0);
            if(d>0){
                var rig=forward*Axis(-64*spill,Vector3.up)*Axis(-bank*.62f,Vector3.forward)*
                    Axis(Lerp(-45,7-5*brakes,hang)-106*spill,Vector3.right);
                silk.SetPositionAndRotation(pack.position+pack.TransformDirection(mount),rig);
                float length=Ease(d,0,.68f),fill=Ease(d,.15f,.98f);
                silk.localScale=new Vector3((.03f+.97f*fill)*(1-.31f*spill),
                    (.015f+.985f*length)*(1-.16f*spill),(.055f+.945f*fill)*(1-.71f*spill))*silkScale;
            }
            left.Set(force,sweep,hang,fold,tuck,legPitch,silk,forward,reach,brakes,steer,release);
            right.Set(force,sweep,hang,fold,tuck,legPitch,silk,forward,reach,brakes,steer,release);
            float down=Clamp(10+.75f*angle,-21,64);
            down=Lerp(down,20-8*spill,hang);
            float speed=Clamp01((motion.Speed-16)/47);
            float goal=46+speed*4;
            float orbit=preview?14+8*Sin(menu*.28f):21*Ease(after,0,2.5f);
            float move=snap?1:1-Exp(-Max(0,dt)*10);
            heading=LerpAngle(heading,yaw+orbit,move);
            look=Lerp(look,down,move);
            rollView=Lerp(rollView,-bank*.057f,move);
            spread=Lerp(spread,goal,move);
            roll=rollView;fov=spread;
            float distance=Lerp(5.73f,10.35f,Ease(d,.045f,.75f));
            float diameter=2*distance*Tan(fov*.5f*Deg2Rad);
            var view=Axis(heading,Vector3.up)*Axis(look,Vector3.right);
            float horizontal=preview?-.208f*Clamp(camera.aspect,1,2.6f):.025f*steer;
            float up=preview?.082f:Lerp(.219f,.232f-.1f*spill,hang);
            var aim=motion.Position+view*new Vector3(horizontal*diameter,up*diameter,0);
            eye=aim-view*Vector3.forward*distance;
            target=aim+view*Vector3.forward*4;
        }
    }
}
