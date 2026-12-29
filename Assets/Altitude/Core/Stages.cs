using System;
using UnityEngine;
using static Altitude.Geometry;

namespace Altitude
{
    public sealed partial class AltitudeGame
    {
        // Two lighting setups use the same survey. All four daylight activities
        // share a single set of terrain, forests, villages and water meshes.
        sealed class Stage
        {
            public Studio Scene;
            public MountainPath Path;
            public RearCamera LongRear;
            public EastDriver Driver;
            public Highlands World;
            public Transform Vehicle,Body;
            public CarModel Car,SecondCar;
            public RearCamera Rear;
            public RainMirror Mirror;
            public HillAudio Sound;
            public GameObject Forest,LowForest,Cirques;
            public readonly Discipline[] Sports=new Discipline[12];
            public readonly GameObject[] Actors=new GameObject[12];
            public void Hide(){Scene.Root.gameObject.SetActive(false);}
        }
        Stage night,day,practice,current;
        bool loadedFull,loadedVariant;
        // Keep actor identity independent of the length selected on the next menu frame.
        int ActorSlot=>sport==Air&&loadedVariant?(loadedFull?11:10):sport+(loadedFull?5:0);
        Stage Driving(bool lab)
        {
            var state=lab?practice:night;
            if(state!=null)return state;
            var p=new MountainPath(lab);
            var s=new Studio(transform,chase,!lab);
            state=new Stage{Scene=s,Path=p};
            try{
                var v=Node(s.Root,"Rally");
                var frame=Node(v,"Suspension");
                state.Vehicle=v;state.Body=frame;
                if(lab){
                    ProvingGround.Build(s,p,testSign);
                    ProvingGround.Proxy(s,frame);
                }else{
                    var world=new Highlands(s,p);
                    BuildTrail(s,world,false);
                    world.land.Snow.Build(s,world,false);
                    var slope=new NorthPiste(world.land.Snow);
                    slope.Build(s,false);
                    slope.Landmarks(s,world.land.Soil,false);
                    state.World=world;
                    state.Car=new CarModel(s,v,frame);
                    Fallout.Shower(s);
                    Fallout.Beams(s,frame);
                    state.Mirror=new RainMirror(s,v);
                    log.Event("coat","env="+state.Mirror.Coat);
                    log.Event("mirror","mirror="+state.Mirror.Mode);
                    Debug.Log($"ALTITUDE east={p.Point(0)} bridge={p.Point(1480)} destination={p.Point(1790)}");
                }
                state.Sound=new HillAudio(v);
                state.Rear=new RearCamera(s,p,v,frame);
                state.Hide();
                if(lab)practice=state;else night=state;
                return state;
            }catch{ s.Dispose();throw; }
        }
        static void BuildTrail(Studio s,Highlands world,bool close)
        {
            new NeedleTrail(s,world,close);
            new WestRide(world.land.West).Build(s,world,close,world.land.Limits);
        }
        Stage Daylight()
        {
            if(day!=null)return day;
            var p=new MountainPath();
            var s=new Studio(transform,chase,false);
            try{
                var world=new Highlands(s,p,true);
                var state=new Stage{Scene=s,Path=p,World=world};
                state.LowForest=s.Layer("Distant cycling trail",()=>BuildTrail(s,world,false));
                // Skip recording the hidden duplicate trees in the flight survey.
                world.trees.Flight=null;
                state.Forest=s.Layer("Detailed undergrowth",()=>BuildTrail(s,world,true));
                world.trees.Flight=world.Flight;
                state.Forest.SetActive(false);
                world.land.Snow.Build(s,world,true);
                var slope=new NorthPiste(world.land.Snow);
                slope.Build(s,true);
                state.Cirques=slope.Landmarks(s,world.land.Soil,true);
                state.Hide();
                day=state;return state;
            }catch{ s.Dispose();throw; }
        }
        void PrepareStages()
        {
            if(provingBuild||RunEvidence.Arg("-altLoad")=="lazy")return;
            double start=Time.realtimeSinceStartupAsDouble;
            Driving(true);
            try{
                Driving(false);Daylight();
            }catch(Exception ex) when(!log.Auto){
                log.Event("preloadFailed",ex.GetType().Name);Debug.LogException(ex);
            }
            log.Event("loaded-world",$"ms={(Time.realtimeSinceStartupAsDouble-start)*1000:F2}");
        }
        void SetStage(Stage desired,int id)
        {
            EndMapView();
            if(current==day&&day!=null&&sport>=Ski&&sport<=Wing&&day.Actors[ActorSlot])
                day.Actors[ActorSlot].SetActive(false);
            if(current!=desired)current?.Hide();
            current=desired;
            studio=desired.Scene;
            valley=desired.World;path=desired.Path;
            vehicle=desired.Vehicle;body=desired.Body;shell=desired.Car;
            rear=desired.Rear;sound=desired.Sound;course=null;
            studio.Enter();
            sport=id;snap=true;loadedFull=LongRoute(id);loadedVariant=AlternateVehicle;
        }
        void LoadRally(bool lab)
        {
            SetStage(Driving(lab),lab?CarLab:Rally);
            car.Coupe=loadedVariant;
            if(!lab){
                if(loadedVariant)current.SecondCar??=new CarModel(studio,vehicle,body,true);
                current.Car.Show(!loadedVariant);
                current.SecondCar?.Show(loadedVariant);
                shell=loadedVariant?current.SecondCar:current.Car;
            }
            if(Full){
                var east=valley.East.Path;
                path=east;
                current.Driver??=new EastDriver(east);
                current.LongRear??=new RearCamera(studio,east,vehicle,body);
                rear=current.LongRear;
            }
            valley?.land.Survey(log);
            if(valley?.East.Audit!=null)log.Event("pass-coverage",valley.East.Audit);
        }
        void LoadSport(int id)
        {
            var state=Daylight();
            SetStage(state,id);
            state.Forest.SetActive(id==Bike);
            state.LowForest.SetActive(id!=Bike);
            valley.land.Survey(log);
            if(id==Air||id==Wing)valley.Flight.Survey(log);
            int slot=ActorSlot;
            if(!state.Actors[slot]){
                bool tour=log.Command.EndsWith("-tour",StringComparison.Ordinal);
                state.Actors[slot]=studio.Layer(Names[id],()=>{
                    state.Sports[slot]=id switch {
                        Ski=>new Skiing(studio,valley,log,tour,Full),
                        Bike=>new Downhill(studio,valley,log,tour,!tour&&Full),
                        Air=>tour?new BushPilot(studio,valley,log,true):new Scout(studio,valley,log,Full,loadedVariant),
                        Wing=>Full?new RidgeWingsuit(studio,valley,log):new Wingsuit(studio,valley,log),
                        _=>throw new ArgumentException("Unavailable sport")
                    };
                });
            }
            state.Actors[slot].SetActive(true);
            if(id==Bike)WestProof.Save(log,state.Forest,state.Actors[slot]);
            course=state.Sports[slot];
            course.Reset(false);snap=true;
        }
        void DisposeStages()
        {
            night?.Mirror?.Dispose();
            night?.Scene.Dispose();day?.Scene.Dispose();practice?.Scene.Dispose();
            current=night=day=practice=null;
        }
    }
}
