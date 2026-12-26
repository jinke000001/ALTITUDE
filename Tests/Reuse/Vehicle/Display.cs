using UnityEditor;
using UnityEngine;
using System.Collections.Generic;
using System.IO;
using UnityObject=UnityEngine.Object;

namespace Altitude.Reuse
{
    // Common model/camera, simple diagnostic materials if rendering.
    sealed class Display : System.IDisposable
    {
        readonly Transform root,vehicle,body;
        readonly Camera camera;
        readonly RearCamera rear;
        readonly Transform[] hubs=new Transform[4];
        readonly Quaternion[] initial=new Quaternion[4];
        float spin;
        static readonly Dictionary<int,Material> paints=new Dictionary<int,Material>();
        public static Material Paint(int hex)
        {
            if(paints.TryGetValue(hex,out var old))return old;
            var m=new Material(Shader.Find("Standard"));
            m.color=new Color32((byte)(hex>>16),(byte)(hex>>8),(byte)hex,255);
            paints[hex]=m;
            return m;
        }
        public static void Cleanup()
        {
            foreach(var m in paints.Values)UnityObject.DestroyImmediate(m);
            paints.Clear();
        }
        public Display(TrialRoad road,bool render)
        {
            root=new GameObject("Diagnostic camera fixture").transform;
            Transform Child(string name,Transform parent){
                var tr=new GameObject(name).transform;tr.SetParent(parent,false);return tr;
            }
            vehicle=Child("Rally",root);body=Child("Suspension",vehicle);
            camera=Child("Follow",root).gameObject.AddComponent<Camera>();
            camera.enabled=false;camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=new Color(.15f,.23f,.32f);camera.nearClipPlane=.05f;
            var fbx=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ZY4.fbx");
            if(!fbx)throw new System.Exception("ZY4 FBX missing");
            var model=UnityObject.Instantiate(fbx,body,false).transform;
            var nodes=model.GetComponentsInChildren<Transform>();
            int j=0;
            foreach(string name in new[]{"WheelFL","WheelFR","WheelRL","WheelRR"}){
                var wheel=System.Array.Find(nodes,t=>t.name==name);
                if(!wheel)throw new System.Exception("Missing ZY4 wheel "+name);
                hubs[j++]=wheel;
            }
            if(body.InverseTransformPoint(hubs[0].position).z<body.InverseTransformPoint(hubs[2].position).z)
                model.Rotate(Vector3.up,180,Space.Self);
            var length=Vector3.Distance(hubs[0].position,hubs[2].position);
            if(Mathf.Abs(length-2.57f)>.01f)model.localScale*=2.57f/length;
            for(int i=0;i<4;i++){hubs[i].SetParent(vehicle,true);initial[i]=hubs[i].localRotation;}
            rear=new RearCamera(camera,road,vehicle,body);
            if(!render)return;
            foreach(var r in vehicle.GetComponentsInChildren<MeshRenderer>()){
                var mats=r.sharedMaterials;
                for(int i=0;i<mats.Length;i++){
                    var key=mats[i]?mats[i].name.Split('.')[0]:"";
                    mats[i]=Paint(Palette.Get(key));
                }
                r.sharedMaterials=mats;
            }
            var light=Child("Key",root).gameObject.AddComponent<Light>();
            light.type=LightType.Directional;light.intensity=1.23f;
            light.transform.rotation=Quaternion.Euler(50,35,0);
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight=new Color(.39f,.42f,.46f);
        }
        public void Update(Pose p,ArcadeProbe arcade,bool snap)
        {
            rear.Place(p,Probe.Dt,snap);
            if(arcade!=null){
                vehicle.SetPositionAndRotation(arcade.Position,arcade.Rotation);
                body.localRotation=Quaternion.identity;
            }
            spin=Mathf.Repeat(spin+p.Speed*Probe.Dt*.99f/.349f*Mathf.Rad2Deg,360);
            for(int i=0;i<4;i++)hubs[i].localRotation=Quaternion.Euler(spin,i<2?p.WheelAngle*Mathf.Rad2Deg:0,0)*initial[i];
        }
        public void Capture(string path)
        {
            const int w=1280,h=720;
            var target=RenderTexture.GetTemporary(w,h,24);
            var tex=new Texture2D(w,h,TextureFormat.RGB24,false);
            var old=RenderTexture.active;
            try{
                camera.targetTexture=target;camera.Render();RenderTexture.active=target;
                tex.ReadPixels(new Rect(0,0,w,h),0,0);tex.Apply();
                File.WriteAllBytes(path,tex.EncodeToPNG());
            }finally{
                camera.targetTexture=null;RenderTexture.active=old;
                UnityObject.DestroyImmediate(tex);RenderTexture.ReleaseTemporary(target);
            }
        }
        public void Dispose()=>UnityObject.DestroyImmediate(root.gameObject);
    }
}
