using System;
using System.Collections.Generic;
using UnityEngine;
using static Altitude.Geometry;

namespace Altitude
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class CarModel
    {
        readonly Transform[] wheels=new Transform[4];
        readonly Quaternion[] zero=new Quaternion[4];
        readonly Vector3[] wheelBase=new Vector3[4];
        readonly Transform flame,model;
        float spin,rearSpin;
        static readonly Dictionary<string,int> colors=new Dictionary<string,int>{
            {"Ivory",0xF3EEDF},{"Stripe",0xED4711},{"Glass",0x131D2E},{"Gasket",0x131722},
            {"Trim",0x2E323A},{"Carbon",0x1F242E},{"Alu",0xB6B9C1},{"Shadow",0x050709},
            {"Brake",0xFF370C},{"BrakeLens",0x86201B},{"Stop",0xFF1703},{"Filament",0xFF6225},{"Claret",0x541416},{"Indicator",0xF87B14},
            {"Lens",0xD8EAFF},{"Steel",0x5A6878},{"Tyre",0x17191D},{"Mud",0xCC3522},
            {"Wheel",0xD2D7E0},{"Decal",0xE6DDD0},{"Seat",0x42454C}
        };
        public static Transform Import(Studio studio, Transform pivot,string file)
        {
            var asset=Resources.Load<GameObject>(file);
            if(!asset)throw new InvalidOperationException("Missing model: "+file);
            var model=UnityEngine.Object.Instantiate(asset,pivot,false).transform;
            // Share one dry enamel across the wing, fuselage and moving surfaces.
            // The rally clearcoat also draws splash dirt and rear lamp spill.
            var airframe=file=="Actors/Falcon"?studio.Finish("Lansun enamel",.16f):null;
            foreach(var mf in model.GetComponentsInChildren<MeshFilter>()){
                var renderer=mf.GetComponent<MeshRenderer>();
                var mesh=mf.mesh;
                var materials=renderer.sharedMaterials;
                var vertexColor=new Color32[mesh.vertexCount];
                var sub=new Dictionary<Material,List<int>>();
                for(int i=0;i<mesh.subMeshCount;i++){
                    string label=materials[i].name.Split('.')[0];
                    Material paint=studio.matte;
                    switch(label){
                        case "Stripe": case "Ivory": case "A_126266": paint=studio.paint;break;
                        case "Glass": paint=studio.glass;break;
                        case "Alu": case "Wheel": case "Steel": paint=studio.metal;break;
                        case "Brake": case "BrakeLens": case "Filament": case "Stop":paint=studio.tail;break;
                        case "Lens":paint=studio.amber;break;
                    }
                    if(!colors.TryGetValue(label,out var value)){
                        if(label.StartsWith("A_"))value=Convert.ToInt32(label.Substring(2,6),16);
                        else{ Debug.LogWarning(file+" Unknown finish: "+label);value=0xCB7431; }
                    }
                    if(airframe){
                        switch(label){
                            case "A_F3F5F3": case "A_142E4C": case "A_F17A29": case "A_EA531D": case "Stripe":
                                paint=airframe;break;
                            case "Glass": value=0x345771;break;
                            // The brake shader forces red. Use the marker's actual vertex colour.
                            case "Stop": case "A_00E79B": paint=studio.amber;break;
                            case "Filament": paint=studio.amber;value=0xFFF7EA;break;
                        }
                    }
                    int[] tri=mesh.GetTriangles(i);
                    var color=(Color32)C(value);
                    if(label=="Brake"||label=="BrakeLens")color.a=0;
                    // On enamel only, alpha selects the lower R2 lamp housing.
                    if(file=="Models/R2"&&paint==studio.paint)color.a=0;
                    foreach(int p in tri)vertexColor[p]=color;
                    if(!sub.TryGetValue(paint,out var dst)){
                        dst=new List<int>();sub.Add(paint,dst);
                    }
                    dst.AddRange(tri);
                }
                mesh.colors32=vertexColor;
                mesh.subMeshCount=sub.Count;
                List<Material> groups=new List<Material>();
                foreach(var kv in sub){
                    mesh.SetTriangles(kv.Value,groups.Count);groups.Add(kv.Key);
                }
                renderer.sharedMaterials=groups.ToArray();
                // Only the optional Player inspection needs the inflated arch.
                bool trace=file=="Gliders/Chute"&&RunEvidence.Arg("-altLensLog")=="1";
                mesh.UploadMeshData(!trace);
            }
            return model;
        }
        public CarModel(Studio studio,Transform vehicle,Transform body,bool coupe=false)
        {
            model=Import(studio,body,coupe?"Models/R2":"Models/ZY4");
            var transforms=model.GetComponentsInChildren<Transform>();
            int i=0;
            foreach(string name in new[]{"WheelFL","WheelFR","WheelRL","WheelRR"}){
                wheels[i++]=Array.Find(transforms,tr=>tr.name==name);
            }
            if(body.InverseTransformPoint(wheels[0].position).z<body.InverseTransformPoint(wheels[2].position).z)
                model.Rotate(Vector3.up,180,Space.Self);
            var axle=body.InverseTransformPoint(wheels[0].position);
            float length=Vector3.Distance(wheels[0].position,wheels[2].position);
            Debug.Log($"ALTITUDE chassis front={axle:F3} wheelbase={length:F3}");
            if(Mathf.Abs(length-2.57f)>.01f)model.localScale*=2.57f/length;
            var rearR=body.InverseTransformPoint(wheels[3].position);
            float rightSign=rearR.x>=0?1:-1;
            var pop=new Geometry();
            float spacing=coupe?.507f:.060f;
            foreach(float dx in new[]{-spacing,spacing}){
                var tip=new Vector3(dx,0,-.06f);
                pop.Box(tip,new Vector3(.052f,.052f,.14f),C(0xFF8B2E),Quaternion.identity);
                pop.Box(tip-Vector3.forward*.06f,new Vector3(.030f,.030f,.10f),C(0xFFE39E),Quaternion.identity);
            }
            var popGo=pop.Spawn(body,"ExhaustPop",studio.amber,false);
            flame=popGo.transform;
            flame.localPosition=coupe?new Vector3(0,.261f,-2.11f):new Vector3(rightSign*.428f,.241f,rearR.z-.675f);
            flame.gameObject.SetActive(false);
            for(i=0;i<4;i++){
                wheels[i].SetParent(vehicle,true);
                zero[i]=wheels[i].localRotation;
                wheelBase[i]=wheels[i].localPosition;
            }
        }
        public void Show(bool active)
        {
            model.gameObject.SetActive(active);
            foreach(var wheel in wheels)wheel.gameObject.SetActive(active);
            if(!active)flame.gameObject.SetActive(false);
        }
        public void Pose(RallyCar car,float dt)
        {
            float travel=car.Speed*dt*.99f/.349f*Mathf.Rad2Deg;
            spin=Mathf.Repeat(spin+travel,360);
            if(!car.Handbrake)rearSpin=Mathf.Repeat(rearSpin+travel,360);
            float steerDeg=car.VisualWheelAngle*Mathf.Rad2Deg;
            for(int i=0;i<4;i++){
                wheels[i].localPosition=wheelBase[i]+Vector3.up*car.WheelOffset(i);
                wheels[i].localRotation=Quaternion.Euler(i<2?spin:rearSpin,i<2?steerDeg:0,0)*zero[i];
            }
            if(flame){
                bool on=car.Backfire>.12f;
                if(flame.gameObject.activeSelf!=on)flame.gameObject.SetActive(on);
                if(on){
                    float s=.45f+.85f*car.Backfire;
                    flame.localScale=new Vector3(s,s,.6f+1.1f*car.Backfire);
                }
            }
        }
    }
}
