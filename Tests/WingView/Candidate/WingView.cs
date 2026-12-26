using UnityEngine;
using static UnityEngine.Mathf;
namespace Altitude
{
    /// A view of the free body. No route correction or input processing.
    public sealed class WingView
    {
        readonly Transform actor,silk,pack;
        readonly Vector3 mount;
        readonly SportRig.Hinge spine,head,tail;
        readonly Limb left,right;
        readonly Camera camera;
        readonly float silkScale;
        float heading,look,rollView,spread;
        bool cold=true;
        static Quaternion Axis(float angle,Vector3 axis)=>Quaternion.AngleAxis(angle,axis);
        static float Ease(float x,float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,x));
        sealed class Limb
        {
            readonly SportRig.Hinge arm,wing,elbow,thigh,knee;
            readonly float side;
            readonly Vector3 panel;
            public Limb(SportRig rig,Transform root,string suffix)
            {
                arm=rig.Joint("UpperArm_"+suffix,Vector3.forward);
                wing=rig.Joint("Wing_"+suffix,Vector3.forward);
                elbow=rig.Joint("ForeArm_"+suffix,Vector3.up);
                thigh=rig.Joint("Thigh_"+suffix,Vector3.up);
                knee=rig.Joint("Shin_"+suffix,Vector3.right);
                panel=wing.Piece.localScale;
                side=root.InverseTransformPoint(arm.Piece.position).x<0?-1:1;
            }
            public void Set(float pressure,float sweep,float hang,float ground,float stow,float tuck)
            {
                float twist=side*pressure-sweep;
                wing.Set(twist);
                arm.Set(twist);
                wing.Piece.localScale=panel*(1-.998f*stow);
                elbow.Set(side*Lerp(-1.4f-1.5f*pressure,-153+79*ground,hang));
                thigh.Set(side*Lerp(0,11.4f,hang));
                knee.Set(Lerp(tuck+side*sweep*1.4f,27-21*ground,hang));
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
            tail=rig.Joint("Tail",Vector3.right);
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
            Vector3 direction=motion.Direction;
            float yaw=Atan2(direction.x,direction.z)*Rad2Deg;
            float angle=-Atan2(direction.y,Sqrt(direction.x*direction.x+direction.z*direction.z))*Rad2Deg;
            float d=motion.Deploy, hang=Ease(d,.11f,.93f),fold=Ease(d,.06f,.58f);
            float ground=motion.Landed?Ease(after,0,.45f):0;
            float con=1-ground;
            float bank=motion.Bank*con;
            float air=1-hang;
            var forward=Axis(yaw,Vector3.up);
            float dive=Clamp(.83f*angle-11-4*motion.Pitch,-40,71);
            var root=forward*Axis(-bank*.46f*hang,Vector3.forward)*
                Axis(Lerp(dive,-92+2*ground,hang),Vector3.right)*Axis(-bank*.88f*air,Vector3.forward);
            actor.SetPositionAndRotation(motion.Position,root);
            float force=Clamp(.51f+motion.Brake*.8f+motion.Pitch*.44f,-.7f,1.15f);
            float sweep=Clamp(bank/78f,-1,1)*.81f;
            float tuck=Clamp(-motion.Pitch*2.2f+motion.Brake*.63f,-2.2f,2.2f);
            spine.Set(Lerp(-1.3f-motion.Pitch*.92f,-1+7*ground,hang));
            head.Set(Clamp(motion.Turn*11+bank*.09f,-16,16));
            left.Set(force,sweep,hang,ground,fold,tuck);
            right.Set(force,sweep,hang,ground,fold,tuck);
            tail.Set(Clamp(tuck,-2,2));
            if(silk.gameObject.activeSelf!=(d>0))silk.gameObject.SetActive(d>0);
            if(d>0){
                var rig=forward*Axis(-bank*.62f,Vector3.forward)*Axis(Lerp(-32,4,hang),Vector3.right);
                silk.SetPositionAndRotation(pack.position+pack.TransformDirection(mount),rig);
                float length=Ease(d,0,.75f), fill=Ease(d,.1f,1);
                silk.localScale=new Vector3(.03f+.97f*fill,.015f+.985f*length,.055f+.945f*fill)*silkScale;
            }
            float down=Clamp(1.7f+.74f*angle,-26,62);
            down=Lerp(down,9,hang);
            float speed=Clamp01((motion.Speed-16)/47);
            float goal=46+speed*4;
            float orbit=preview?14+8*Sin(menu*.28f):17*Ease(after,0,2.5f);
            float move=snap?1:1-Exp(-Max(0,dt)*10);
            heading=LerpAngle(heading,yaw+orbit,move);
            look=Lerp(look,down,move);
            rollView=Lerp(rollView,-bank*.057f,move);
            spread=Lerp(spread,goal,move);
            roll=rollView;fov=spread;
            float distance=Lerp(5.25f,11.75f,Ease(d,0,.69f));
            float diameter=2*distance*Tan(fov*.5f*Deg2Rad);
            var view=Axis(heading,Vector3.up)*Axis(look,Vector3.right);
            float horizontal=preview?-.22f*Clamp(camera.aspect,1,2.6f):.02f*motion.Turn;
            float up=preview?.095f:Lerp(.226f,.288f,hang);
            var aim=actor.position+view*new Vector3(horizontal*diameter,up*diameter,0);
            eye=aim-view*Vector3.forward*distance;
            target=aim+view*Vector3.forward*4;
        }
    }
}
