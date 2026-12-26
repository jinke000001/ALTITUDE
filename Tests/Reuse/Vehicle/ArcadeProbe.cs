// Adapted for the local ALTITUDE benchmark from HappySapeta/ArcadeVehicle,
// 1d38a1a84e8ed9febecdfde20576aabe6124bf46, Assets/Scripts/Vehicle/VehicleMovement.cs.
// MIT, copyright (c) 2023. See ArcadeVehicle-LICENSE.txt and the accompanying change log.
// No originating scene, prefab, meshes, audio, input polling, boost or AI are run here.
using System;
using UnityEngine;

namespace Altitude.Reuse
{
    // Forward AWD path only. The torque curve, gear table, drag, differential,
    // speed-dependent friction, gyro torque and velocity helper use upstream settings.
    sealed class ArcadeProbe : IDisposable
    {
        static readonly float[] Ratios = {0,3.13f,2.59f,1.96f,1.24f,.98f,.98f,.84f};
        static readonly float[] Threshold = {0,60,100,135,177,223,280};
        readonly AnimationCurve torque = new AnimationCurve(
            new Keyframe(-6.9767f,99.44826f,.042073015f,.042073015f),
            new Keyframe(4464.741f,444.80655f,.1904194f,.1904194f),
            new Keyframe(6681.9595f,552.5776f,0,0),
            new Keyframe(8201.011f,514.32025f,-.045683604f,-.045683604f),
            new Keyframe(9000,0,-1.1291952f,-1.1291952f));
        readonly Rigidbody body;
        readonly WheelCollider[] wheels = new WheelCollider[4];
        readonly TrialRoad road;
        readonly bool tuned;
        float prevYaw, prevRotation, kmh, rpm, steerAngle, key, s;
        int gear=1;
        public Quaternion Rotation => body.rotation;
        readonly float rideHeight;
        public Vector3 Position => body.position-(body.rotation*Vector3.up)*(rideHeight-.018f);

        public ArcadeProbe(TrialRoad road,float start,bool tuned)
        {
            this.road=road;this.tuned=tuned;s=start;
            var root=new GameObject("ZY4 wheel dynamics");
            root.transform.SetPositionAndRotation(road.Point(s,0,.07f),road.Rotation(s));
            var box=root.AddComponent<BoxCollider>();
            box.size=new Vector3(2,1.20f,4.20f);
            box.center=new Vector3(0,.82f,0);
            body=root.AddComponent<Rigidbody>();
            body.mass=1550;
            body.centerOfMass=new Vector3(0,.50f,0);
            body.angularDamping=2;
            body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
            for(int i=0;i<4;i++){
                var child=new GameObject("Hub"+i);
                child.transform.SetParent(root.transform,false);
                child.transform.localPosition=new Vector3((i%2==0?-1:1)*.795f,.359f,i<2?1.12f:-1.45f);
                var w=wheels[i]=child.AddComponent<WheelCollider>();
                w.mass=20; w.radius=.349f;
                w.suspensionDistance=.20555f;
                w.wheelDampingRate=.25f;
                w.forceAppPointDistance=.43f;
                float mass=body.mass*(i<2?1.45f:1.12f)/(2*2.57f);
                w.suspensionSpring=new JointSpring{spring=mass*9.77f*9.77f,damper=2*.43f*mass*9.77f,targetPosition=.5f};
                w.forwardFriction=new WheelFrictionCurve{extremumSlip=.4f,extremumValue=1,asymptoteSlip=.8f,asymptoteValue=.5f,stiffness=1};
                w.sidewaysFriction=new WheelFrictionCurve{extremumSlip=.2f,extremumValue=1,asymptoteSlip=.5f,asymptoteValue=.75f,stiffness=1.25f};
            }
            var inertia=body.inertiaTensor;
            body.inertiaTensor=new Vector3(inertia.x,body.mass*1.34f,inertia.z);
            wheels[0].ConfigureVehicleSubsteps(5,3,1);
            Physics.SyncTransforms();
            prevRotation=body.rotation.eulerAngles.y;
            // Let the suspension settle with all brakes held. Translate only the
            // initial fixture back onto the start line, preserving ride height.
            for(int i=0;i<120;i++) Step(new Keys(0,0,1));
            float height=Vector3.Dot(body.position-road.Point(start),road.Rotation(start)*Vector3.up);
            rideHeight=height;
            body.position=road.Point(start,0,height);
            body.linearVelocity=Vector3.zero;
            body.angularVelocity=Vector3.zero;
            s=start;kmh=prevYaw=key=steerAngle=0;
            prevRotation=body.rotation.eulerAngles.y;
            Physics.SyncTransforms();
            if(Contacts()==0||height<-.35f||height>1)
                throw new Exception("WheelCollider failed to settle. contacts="+Contacts()+" height="+height);
        }
        int Contacts()
        {
            int count=0;
            foreach(var w in wheels)if(w.isGrounded)count++;
            return count;
        }
        float Motor(float throttle,bool grounded)
        {
            float finalDrive=gear==1||gear==4||gear==5?4.89f:3.94f;
            float gain=gear==1?Mathf.MoveTowards(0,throttle,.8f):1;
            if(grounded&&gear<7&&rpm>=8500&&kmh>=Threshold[gear])gear++;
            if(gear>1&&rpm<=5000)gear--;
            int n=0;
            float wheelRpm=0;
            foreach(var w in wheels)if(w.isGrounded){wheelRpm+=w.rpm;n++;}
            float idle=gear>1?0:1000;
            float velocity=0;
            float target=idle+Mathf.Abs(wheelRpm/Mathf.Max(1,n))*finalDrive*Ratios[gear];
            rpm=Mathf.SmoothDamp(rpm,target,ref velocity,.05f,Mathf.Infinity,Probe.Dt);
            if(rpm>=8500)return 0;
            return torque.Evaluate(rpm)*Ratios[gear]*finalDrive*throttle*gain*.25f;
        }
        void Friction(float localX)
        {
            var forward=wheels[0].forwardFriction;
            float extra=Mathf.Max(0,kmh/330f)*10;
            forward.extremumValue=Mathf.Clamp(1+extra,1,5);
            forward.asymptoteValue=Mathf.Clamp(.5f+extra,.5f,5);
            var side=wheels[0].sidewaysFriction;
            float drift=Mathf.Abs(localX)*.05f;
            side.stiffness=Mathf.Abs(kmh)<40?.8f:1.1f;
            side.asymptoteValue=Mathf.Clamp(1+drift,1,1.5f);
            side.extremumValue=Mathf.Clamp(.75f+drift,1,1.5f);
            foreach(var w in wheels){w.forwardFriction=forward;w.sidewaysFriction=side;}
        }
        float Calibrate(float turn,float speed,float yaw)
        {
            // r24 digital slew and 2.57 m chassis angle cap; no second smoothing.
            float pace=Mathf.Clamp01((speed-12)/8);
            float rate=turn==0?7.4f+16.6f*pace:4.1f+1.5f*pace;
            if(turn*yaw<-.15f&&Mathf.Abs(key)<.45f)rate=10;
            if(key*turn<0)rate=24;
            key=Mathf.MoveTowards(key,turn,rate*Probe.Dt);
            return key*(.62f+.38f*Mathf.Abs(key))*(Mathf.Atan(35/(speed*speed+60))+.048f)*Mathf.Rad2Deg;
        }
        public void Step(Keys input)
        {
            var rotation=body.rotation;
            var velocity=Quaternion.Inverse(rotation)*body.linearVelocity;
            int contacts=Contacts();
            float motor=Motor(input.Gas*(1-input.Brake),contacts>0);
            float yaw=body.angularVelocity.y;
            float turn=input.Turn;
            float maxSteer=35-kmh*15/330f;
            float left=motor*(1-Mathf.Clamp(-.04f*steerAngle,0,.9f));
            float right=motor*(1-Mathf.Clamp(.04f*steerAngle,0,.9f));
            steerAngle=tuned?Calibrate(turn,velocity.z,yaw):
                Mathf.SmoothStep(steerAngle,turn*maxSteer,.1f+kmh*.4f/330);
            for(int i=0;i<4;i++){
                var w=wheels[i];
                w.motorTorque=i%2==0?left:right;
                w.brakeTorque=input.Brake*1000;
                if(i<2)w.steerAngle=steerAngle;
            }
            var up=rotation*Vector3.up;
            if(contacts>0)body.AddRelativeTorque(up*(20*kmh*(tuned?steerAngle/Mathf.Max(1,maxSteer):turn)));
            kmh=Mathf.Round(velocity.z*3.6f);
            body.linearDamping=kmh>=330?.03f:motor==0?.2f:.02f;
            Friction(velocity.x);
            float stabilize=-Mathf.Abs((prevYaw-yaw)/Probe.Dt)*3000*Mathf.Sign(yaw)*kmh/330;
            prevYaw=yaw;
            body.AddRelativeTorque(up*stabilize);
            if(contacts==4){
                float current=rotation.eulerAngles.y;
                if(Mathf.Abs(prevRotation-current)<10)
                    body.linearVelocity=Quaternion.AngleAxis(current-prevRotation,Vector3.up)*body.linearVelocity;
                prevRotation=current;
            }
            if(!tuned && input.Brake>0 && kmh>0 && contacts>0)
                body.AddRelativeTorque(up*Mathf.Clamp(80*turn*kmh,-15000,15000));
            Physics.defaultPhysicsScene.Simulate(Probe.Dt);
        }

        public Pose Read()
        {
            // Projection for telemetry and camera only. The rigid body is never
            // repositioned, rotated or corrected from road coordinates during a run.
            Vector3 p=body.position;
            for(int i=0;i<3;i++){
                Vector3 f=road.Rotation(s)*Vector3.forward;
                float delta=Vector3.Dot(f,p-road.Point(s));
                s+=Mathf.Clamp(delta,-2,2)/Mathf.Sqrt(1+road.Grade(s)*road.Grade(s));
            }
            var q=Quaternion.Inverse(road.Rotation(s));
            var local=q*(p-road.Point(s));
            var angles=(q*body.rotation).eulerAngles;
            var v=Quaternion.Inverse(body.rotation)*body.linearVelocity;
            return new Pose{S=s,Offset=local.x,Height=local.y,Speed=body.linearVelocity.magnitude,
                Heading=Mathf.DeltaAngle(0,angles.y)*Mathf.Deg2Rad,Pitch=-Mathf.DeltaAngle(0,angles.x)*Mathf.Deg2Rad,
                Roll=-Mathf.DeltaAngle(0,angles.z)*Mathf.Deg2Rad,Slip=Mathf.Atan2(v.x,Mathf.Max(.5f,v.z)),
                WheelAngle=steerAngle*Mathf.Deg2Rad,Contacts=Contacts()};
        }
        public void Dispose()=>UnityEngine.Object.DestroyImmediate(body.gameObject);
    }
}
