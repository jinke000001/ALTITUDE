using UnityEngine;
namespace Altitude
{
    public sealed class BushPilot : Discipline
    {
        readonly CourseLine survey;
        readonly SportRig.Hinge prop;
        readonly SurfaceServo aileronL,aileronR,elevator,rudder;
        readonly FieldAudio motor,air,cascade;
        float rotation,bank,flightTime,lowest;
        Vector3 position,direction;
        public override string MetricUnit=>" kt";
        public BushPilot(Studio s,Highlands w,RunEvidence log,bool tour):base(s,w,log,tour)
        {
            var rig=new SportRig(s,actor,"Actors/Scout","Propeller",null,2.246f);
            prop=rig.Joint("Propeller",Vector3.forward);
            aileronL=new SurfaceServo(rig.Joint("AileronL",Vector3.right),-16,87);
            aileronR=new SurfaceServo(rig.Joint("AileronR",Vector3.right),16,87);
            elevator=new SurfaceServo(rig.Joint("Elevator",Vector3.right),17,94);
            rudder=new SurfaceServo(rig.Joint("Rudder",Vector3.up),9,82);
            motor=new FieldAudio(actor,"Scout");
            air=new FieldAudio(actor,"Air");
            cascade=new FieldAudio(actor,"Creek");
            survey=new CourseLine(false,
                new Vector3(85,33,-735),new Vector3(20,21,-528),
                new Vector3(0,17,-382),new Vector3(0,17,-288),new Vector3(0,18,-192),
                new Vector3(-3,20,-77),new Vector3(0,23,0),
                new Vector3(22,32,134),new Vector3(15,51,225),new Vector3(-3,77,296),
                new Vector3(-26,123,414),new Vector3(-12,187,560),new Vector3(-57,258,693),
                new Vector3(-161,300,728),new Vector3(-245,309,674),new Vector3(-253,287,584),
                new Vector3(-169,228,461),new Vector3(-54,148,361),new Vector3(7,95,294),
                new Vector3(25,54,160),new Vector3(0,28,0),new Vector3(-67,26,-204),
                new Vector3(-109,42,-366),new Vector3(-65,68,-522));
            proof.Event("survey",$"plane {survey.Length:F1} m");
        }
        void FlyTo(float d)
        {
            position=survey.At(d);
            direction=survey.Direction(d,7.5f);
            float k=survey.Curvature(d,36);
            bank=Mathf.Atan(k*Speed*Speed/9.81f)*Mathf.Rad2Deg*.71f;
            Applied=bank/60;
        }
        public override void Reset(bool rescue)
        {
            lowest=999;Distance=rotation=bank=flightTime=Metric=0;
            Finished=false;Speed=survey.Length/60;
            FlyTo(0);
        }
        public override void Clear(){}
        public override void Step(float dt,Axes a,int tick)
        {
            flightTime=(tick+1)*dt;
            Distance=Speed*flightTime;
            Metric=Mathf.Max(Metric,Speed*1.94384f);
            float prev=position.z;
            FlyTo(Distance);
            float floor=world.Flight.Height(position.x,position.z);
            float clearance=position.y-floor-1.6f;
            if(Mathf.Abs(position.z)<7)clearance=Mathf.Min(clearance,Redbow.Soffit(position.x)-position.y-3.1f);
            proof.Flight(tick,3,position,direction*Speed,bank,clearance,0,0);
            if(clearance<lowest)lowest=clearance;
            if((position.z<0)!=(prev<0)||tick%240==0)
                proof.Event((position.z<0)!=(prev<0)?"bridge":"fly",$"{flightTime:F2} {position:F1} bank={bank:F1} h={clearance:F1}");
            Finished=flightTime>=60;
            if(Finished)proof.Event("min-clearance",lowest.ToString("F1"));
        }
        public override void Place(float dt,bool snap,float menu,float after,bool active)
        {
            var d=Distance+Speed*(1-Mathf.Exp(-after));
            var p=after>0?survey.At(d):position;
            var q=Quaternion.LookRotation(direction,Vector3.up);
            actor.SetPositionAndRotation(p,q*Quaternion.Euler(0,0,-bank));
            if(active||after>0)rotation=Mathf.Repeat(rotation+dt*8750,360);
            prop.Set(rotation);
            aileronL.Apply(Applied,dt,snap);aileronR.Apply(Applied,dt,snap);
            rudder.Apply(Applied,dt,snap);elevator.Apply(direction.y*1.6f,dt,snap);
            float wake=1-Ease(Mathf.Abs(p.z),6,54);
            float rpm=.83f+Speed*.004f+.08f*direction.y;
            motor.Level(active?.34f+.112f*wake:.035f,rpm,dt);
            air.Level(active?.13f+.12f*wake:0,.99f,dt);
            cascade.Level(active?.53f*Ease(p.z,135,214)*(1-Ease(p.z,404,529))*(1-Ease(p.y,71,166)):0,.78f,dt);
            var sight=Quaternion.LookRotation(survey.Direction(d-5,17),Vector3.up);
            var eye=p+sight*new Vector3(0,3.17f,-16.66f);
            var aim=p+q*new Vector3(0,2.28f-.03f*Mathf.Abs(bank),8.6f);
            SetCamera(eye,aim,38.4f,-bank*.10f);
        }
    }
}
