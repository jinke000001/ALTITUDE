using UnityEngine;

namespace Altitude
{
    /// Two-bone chains solved in the measured bind pose. Targets are the actual
    /// bars and shoes, so the hand stays on a turned bar and the knee follows the crank.
    public sealed class RiderRig
    {
        sealed class Reach
        {
            readonly Transform baseBone,hinge,goal,root;
            readonly Quaternion baseRotation,lowerRotation;
            readonly float a,b;
            readonly Vector3 lowerLocal,preferred;
            public Reach(SportRig rig,Transform root,string upper,string lower,string end)
            {
                this.root=root;
                baseBone=rig.Part(upper);hinge=rig.Part(lower);goal=rig.Part(end);
                baseRotation=baseBone.localRotation;
                lowerRotation=hinge.localRotation;
                a=Vector3.Distance(baseBone.position,hinge.position);
                b=Vector3.Distance(hinge.position,goal.position);
                lowerLocal=hinge.InverseTransformPoint(goal.position);
                preferred=root.InverseTransformDirection(Vector3.ProjectOnPlane(hinge.position-baseBone.position,goal.position-baseBone.position).normalized);
            }
            public void Solve()
            {
                baseBone.localRotation=baseRotation;
                hinge.localRotation=lowerRotation;
                Vector3 target=goal.position-baseBone.position;
                Vector3 dir=target.normalized;
                float d=Mathf.Clamp(target.magnitude,Mathf.Abs(a-b)+.0001f,a+b-.0001f);
                float along=(d*d+a*a-b*b)/(2*d);
                Vector3 pole=Vector3.ProjectOnPlane(root.TransformDirection(preferred),dir).normalized;
                var middle=dir*along+pole*Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
                baseBone.rotation=Quaternion.FromToRotation(hinge.position-baseBone.position,middle)*baseBone.rotation;
                var lowerDirection=hinge.TransformPoint(lowerLocal)-hinge.position;
                hinge.rotation=Quaternion.FromToRotation(lowerDirection,goal.position-hinge.position)*hinge.rotation;
            }
        }
        readonly Reach[] arms;
        readonly Transform root,hips;
        readonly Vector3 neutral;
        readonly SportRig.Hinge fork,torso,helmet,crank,pedalL,pedalR;
        float phase;
        public RiderRig(SportRig rig,Transform root)
        {
            this.root=root;
            hips=rig.Part("Pelvis");
            neutral=hips.localPosition;
            fork=rig.Joint("Fork",new Vector3(0,.90f,-.44f));
            torso=rig.Joint("Torso",Vector3.right);
            helmet=rig.Joint("Head",Vector3.up);
            crank=rig.Joint("Crank",Vector3.right);
            pedalL=rig.Joint("PedalL",Vector3.right);pedalR=rig.Joint("PedalR",Vector3.right);
            arms=new[]{
                new Reach(rig,root,"UpperArmL","ForearmL","GloveL"),
                new Reach(rig,root,"UpperArmR","ForearmR","GloveR"),
                new Reach(rig,root,"ThighL","ShinL","BootL"),
                new Reach(rig,root,"ThighR","ShinR","BootR")
            };
        }
        public void Pose(float steer,float load,float lean,float trim,float pedals,float dt,bool snap)
        {
            if(snap)phase=0;
            if(pedals>.01f)phase=Mathf.Repeat(phase+dt*pedals*307f,360);
            else phase=Mathf.MoveTowardsAngle(phase,phase<90||phase>270?0:180,dt*309);
            crank.Set(phase);pedalL.Set(-phase);pedalR.Set(-phase);
            fork.Set(steer*7.8f);
            torso.Set(4.3f*load+.16f*trim);
            helmet.Set(steer*11+lean*.34f);
            Vector3 shift=new Vector3(-.046f*lean/30,-.122f*load+.002f*trim,-.071f*load);
            hips.localPosition=neutral+hips.parent.InverseTransformVector(root.TransformVector(shift));
            foreach(var limb in arms)limb.Solve();
        }
    }
}
