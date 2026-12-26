using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using AZ_Aircraft;
using Altitude;
using System.Diagnostics;
using System.IO;
using System.Globalization;
using Debug=UnityEngine.Debug;

public static class Trial
{
    static StreamWriter csv;
    static void Case(int version,string input,float hz)
    {
        bool upstream=version!=0;string label=new[]{"original","upstream","warm","retuned","trimmed","angled"}[version];
        var scene=UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene,UnityEditor.SceneManagement.NewSceneMode.Single);
        var space=scene.GetPhysicsScene();
        var obj=new GameObject("Airplane");
        SceneManager.MoveGameObjectToScene(obj,scene);
        Fuselage.Demo(obj.transform);
        var rb=obj.AddComponent<Rigidbody>();
        rb.mass=150;rb.linearDamping=.35f;rb.angularDamping=1;rb.useGravity=true;
        rb.interpolation=RigidbodyInterpolation.None;
        var setup=obj.AddComponent<Aircraft>();
        float dt=1/hz;setup.Demo(dt,version);
        Vector3 p=new Vector3(0,23,-290),v=Vector3.forward*48.34f;
        obj.transform.position=p;rb.position=p;rb.linearVelocity=v;
        if(version==5){
            var initial=Quaternion.Euler(-4.44f,0,0);
            obj.transform.rotation=initial;rb.rotation=initial;
        }
        Physics.SyncTransforms();
        var baseCase=new ValleyFlight();baseCase.Reset(p,v);
        float water=-1,newMin=23,bridgeH=-1,high=p.y;
        var watch=new Stopwatch();
        for(int i=0;i<12*hz;i++){
            float t=i/hz;
            float pitch=input=="pull"&&t>=3&&t<4?1:input=="recover"&&t>=2&&t<2.44f?-.45f:input=="recover"&&t>=2.44f&&t<3?.54f:0;
            float roll=input=="turn"&&t>=2&&t<3?.55f:input=="turn"&&t>=4&&t<5?-.55f:0;
            bool more=input=="power"&&t>=1&&t<4,less=input=="power"&&t>=5&&t<6;
            var prior=p;
            watch.Start();
            if(upstream){
                setup.Bench(-pitch,roll,more,less);
                space.Simulate(dt);
                p=rb.position;v=rb.linearVelocity;
            }else{
                baseCase.Step(dt,pitch,roll,more?1:0,less?1:0);
                p=baseCase.Position;v=baseCase.Velocity;
            }
            watch.Stop();
            if(p.y<1.6f&&water<0)water=t+dt;
            if(prior.z<0&&p.z>=0)bridgeH=p.y;
            if(t<6)newMin=Mathf.Min(newMin,p.y);
            high=Mathf.Max(high,p.y);
            if(i%((int)hz/10)==0)csv.WriteLine(FormattableString.Invariant($"{label},{input},{hz},{t+dt:F4},{p.x:F4},{p.y:F4},{p.z:F4},{v.magnitude:F4},{Mathf.Atan2(v.x,v.z)*Mathf.Rad2Deg:F4},{pitch:F3},{roll:F3}"));
        }
        bool clear=bridgeH>1.6f&&bridgeH<54.7f;
        Debug.Log(FormattableString.Invariant($"BENCH {label} {input} {hz}Hz min6={newMin:F3} ymax={high:F2} waterAt={water:F3} archY={bridgeH:F2} centerInBand={clear} end={p:F2} speed={v.magnitude:F2} CPU(us/step)={watch.Elapsed.TotalMilliseconds*1000/(12*hz):F2}"));
        UnityEngine.Object.DestroyImmediate(obj);
    }
    public static void Run()
    {
        var original=Physics.simulationMode;
        Physics.simulationMode=SimulationMode.Script;
        try{
            using(csv=new StreamWriter("air.csv")){
                csv.WriteLine("version,case,hz,t,x,y,z,speed,bearing,pitch,roll");
                foreach(int rate in new[]{120,60,50})foreach(var input in new[]{"cruise","pull","recover","turn","power"}){
                    for(int version=0;version<6;version++)Case(version,input,rate);
                }
            }
        }finally{Physics.simulationMode=original;}
        Rails.Measure();
        Debug.Log("BENCH DONE");
    }
}
