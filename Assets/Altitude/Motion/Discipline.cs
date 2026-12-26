using System;
using UnityEngine;
using static Altitude.Geometry;

namespace Altitude
{
    /// Sports update on the same 120 Hz clock. Bench tours cannot be selected or save times.
    public abstract class Discipline
    {
        protected readonly Studio stage;
        protected readonly Highlands world;
        protected readonly RunEvidence proof;
        protected readonly Transform actor;
        public Transform Anchor=>actor;
        public readonly bool Tour;
        public float Distance {get;protected set;}
        public float Speed {get;protected set;}
        public float Offset {get;protected set;}
        public float Applied {get;protected set;}
        public float Hit {get;protected set;}
        public float Metric {get;protected set;}
        public string Notice {get;protected set;}
        public bool Finished {get;protected set;}
        public int Sector {get;protected set;}
        public virtual string Hint=>null;
        public virtual string MetricTitle=>"最高速度";
        public virtual string MetricText=>Metric.ToString("0.0")+MetricUnit;
        public virtual string FinalSection=>"冲线";
        public virtual bool LowerMetricBetter=>false;
        public virtual string MetricUnit=>" km/h";
        public virtual string SplitName(int n)=>n==1?"第一段":"第二段";
        public void ClearNotice(){Notice=null;}
        public abstract void Reset(bool rescue);
        public abstract void Clear();
        public virtual Axes Assist()=>default;
        public abstract void Step(float dt,Axes a,int tick);
        public abstract void Place(float dt,bool snap,float menu,float after,bool active);
        protected Discipline(Studio s,Highlands h,RunEvidence log,bool tour)
        {
            stage=s;world=h;proof=log;Tour=tour;
            actor=Node(stage.Root,"Competitor");
        }
        protected static float Follow(float from,float to,float dt,float rate)=>Mathf.LerpUnclamped(from,to,1-Mathf.Exp(-dt*rate));
        protected static float Ease(float x,float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,x));
        protected void SetCamera(Vector3 eye,Vector3 target,float field,float roll=0)
        {
            var camera=stage.Cam;
            camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye)*Quaternion.AngleAxis(roll,Vector3.forward));
            camera.fieldOfView=field;
        }
    }
    /// Mesh children retain import transforms. Rotate around a measured axis in the
    /// frame of the vehicle, even after Unity has baked the FBX coordinate change.
    public sealed class SportRig
    {
        readonly Transform root,mesh;
        readonly Transform[] parts;
        public SportRig(Studio studio,Transform parent,string file,string front,string back,float measured)
        {
            root=parent;
            mesh=CarModel.Import(studio,parent,file);
            parts=mesh.GetComponentsInChildren<Transform>();
            if(string.IsNullOrEmpty(front))return;
            Vector3 Local(string s)=>root.InverseTransformPoint(Part(s).position);
            var fore=Local(front);var aft=string.IsNullOrEmpty(back)?Vector3.zero:Local(back);
            if(fore.z<aft.z)mesh.Rotate(Vector3.up,180,Space.Self);
            float size=Mathf.Abs(fore.z-aft.z);
            if(size<.01f)throw new InvalidOperationException("Bad actor axis "+file);
            if(Mathf.Abs(size-measured)>.006f)mesh.localScale*=measured/size;
            Debug.Log($"ALTITUDE rig {file} {front}={Local(front):F3} size={size:F3} scale={mesh.localScale:F3}");
        }
        public Transform Part(string name)=>Array.Find(parts,item=>item.name==name)??throw new InvalidOperationException("Missing "+name);
        public sealed class Hinge
        {
            readonly Quaternion rest;
            readonly Vector3 axis;
            public readonly Transform Piece;
            public Hinge(Transform part,Transform pivot,Vector3 direction)
            {
                Piece=part;
                rest=part.localRotation;
                axis=part.parent.InverseTransformDirection(pivot.TransformDirection(direction)).normalized;
            }
            public void Set(float degrees){Piece.localRotation=Quaternion.AngleAxis(degrees,axis)*rest;}
        }
        public Hinge Joint(string name,Vector3 direction)=>new Hinge(Part(name),root,direction);
    }
}
