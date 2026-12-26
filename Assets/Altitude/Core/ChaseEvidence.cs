using System;
using System.IO;
using System.Text;
using System.Globalization;
using UnityEngine;
namespace Altitude
{
    // Optional, local telemetry from the actual Player view. Includes the
    // car's corners and aircraft extremities. Records no other windows.
    public sealed class ChaseEvidence:IDisposable
    {
        readonly StreamWriter stream;
        // A banking arch has two large empty corners. Measure its actual
        // vertices once deployed. All other articulated parts use the local
        // corners, which conservatively enclose the animated pieces.
        readonly System.Collections.Generic.Dictionary<MeshRenderer,Vector3[]> fabric=new();
        static void Silhouette(Camera cam,MeshRenderer part,Vector3[] points,
            ref float a,ref float b,ref float c,ref float d)
        {
            var view=cam.worldToCameraMatrix*part.localToWorldMatrix;
            var projection=cam.projectionMatrix*view;
            float near=cam.nearClipPlane;
            for(int i=0;i<points.Length;i++){
                var p=points[i];
                if(-(view.m20*p.x+view.m21*p.y+view.m22*p.z+view.m23)<=near){
                    a=c=-1;b=d=2;return;
                }
                var q=projection.MultiplyPoint(p);
                if(i==0){
                    var screen=cam.WorldToViewportPoint(part.localToWorldMatrix.MultiplyPoint3x4(p));
                    if(Mathf.Abs(screen.x-.5f*(q.x+1))>.0003f||Mathf.Abs(screen.y-.5f*(q.y+1))>.0003f)
                        throw new InvalidOperationException("Lens projection changed");
                }
                a=Mathf.Min(a,.5f*(q.x+1));b=Mathf.Max(b,.5f*(q.x+1));
                c=Mathf.Min(c,.5f*(q.y+1));d=Mathf.Max(d,.5f*(q.y+1));
            }
        }
        Transform lastRig;
        MeshRenderer[] rig;
        void RigEnvelope(Camera cam,Transform root,ref float a,ref float b,ref float c,ref float d)
        {
            if(lastRig!=root||rig==null){
                lastRig=root;
                fabric.Clear();
                var harness=root.Find("Harness");
                if(harness){
                    foreach(var part in harness.GetComponentsInChildren<MeshRenderer>(true)){
                        var mesh=part.GetComponent<MeshFilter>().sharedMesh;
                        if(!mesh.isReadable||mesh.vertexCount==0)throw new InvalidOperationException("Chute inspection failed");
                        fabric.Add(part,mesh.vertices);
                        Debug.Log($"ALTITUDE silhouette {part.name} vertices={mesh.vertexCount}");
                    }
                    if(fabric.Count<2)throw new InvalidOperationException("Missing canopy or suspension");
                }
                rig=root.GetComponentsInChildren<MeshRenderer>(true);
                if(rig.Length==0)throw new InvalidOperationException("Missing rider renderers");
            }
            foreach(var part in rig){
                if(!part.enabled||!part.gameObject.activeInHierarchy)continue;
                if(fabric.TryGetValue(part,out var points)){
                    Silhouette(cam,part,points,ref a,ref b,ref c,ref d);
                    continue;
                }
                var box=part.localBounds;
                var m=part.localToWorldMatrix;
                for(int k=0;k<8;k++){
                    var size=box.extents;
                    var corner=box.center+new Vector3((k&1)!=0?size.x:-size.x,
                        (k&2)!=0?size.y:-size.y,(k&4)!=0?size.z:-size.z);
                    Vector3 q=cam.WorldToViewportPoint(m.MultiplyPoint3x4(corner));
                    if(q.z<=cam.nearClipPlane){a=c=-1;b=d=2;return;}
                    a=Mathf.Min(a,q.x);b=Mathf.Max(b,q.x);c=Mathf.Min(c,q.y);d=Mathf.Max(d,q.y);
                }
            }
        }
        // Enduro axle centres and a conservative swept tread profile. Cache
        // these local coordinates for the optional QA trace only.
        static Vector3[] Tyres()
        {
            const int count=20;
            var points=new Vector3[4*count];
            float radius=.377f/Mathf.Cos(Mathf.PI/count);
            for(int i=0;i<points.Length;i++){
                float angle=(i%count)*2*Mathf.PI/count;
                points[i]=new Vector3((i/count%2==0?1:-1)*.042f,.37f+radius*Mathf.Cos(angle),
                    (i<2*count?.62f:-.62f)+radius*Mathf.Sin(angle));
            }
            return points;
        }
        static readonly Vector3[] tyreProfile=Tyres();
        public static ChaseEvidence Begin(RunEvidence log){
            return log.Auto&&!string.IsNullOrEmpty(log.Folder)&&RunEvidence.Arg("-altLensLog")=="1"
                ?new ChaseEvidence(log.Folder):null;
        }
        ChaseEvidence(string folder)
        {
            stream=new StreamWriter(new FileStream(Path.Combine(folder,"view.csv"),
                FileMode.CreateNew,FileAccess.Write,FileShare.Read,65536),new UTF8Encoding(false),65536);
            stream.WriteLine("frame,sport,tick,phase,engine_dt,update_dt,visual_dt,screen_x,screen_y,depth,min_x,max_x,min_y,max_y,relative_yaw,eye_x,eye_y,eye_z,heading,hill_time,engine_time");
        }
        public void Record(Camera cam,Transform root,int sport,int tick,string phase,
                           float engine,float update,float pose,float heading)
        {
            if(!root)return;
            var p=cam.WorldToViewportPoint(root.position+Vector3.up*(sport==0?.78f:0f));
            var eye=root.InverseTransformPoint(cam.transform.position);
            float a=p.x,b=a,c=p.y,d=c;
            void Include(float x,float y,float z)
            {
                var q=cam.WorldToViewportPoint(root.TransformPoint(x,y,z));
                a=Mathf.Min(q.x,a);b=Mathf.Max(q.x,b);c=Mathf.Min(q.y,c);d=Mathf.Max(q.y,d);
            }
            if(sport==0||sport==6){
                for(int i=0;i<8;i++)
                    Include((i&1)==0?-1:1,(i&2)==0?0:1.53f,(i&4)==0?-2.14f:2.14f);
            }else if(sport==1||sport==4){
                RigEnvelope(cam,root,ref a,ref b,ref c,ref d);
            }else if(sport==2){
                foreach(Vector3 vertex in tyreProfile)Include(vertex.x,vertex.y,vertex.z);
            }else if(sport==3){
                Include(0,-1.45f,0);Include(0,1.24f,0);Include(0,0,2.66f);Include(0,1.52f,-4.32f);
                for(int side=-1;side<=1;side+=2){
                    Include(5.69f*side,.55f,0);Include(2.04f*side,.62f,-3.77f);
                }
            }
            var angle=Vector3.SignedAngle(cam.transform.forward,root.forward,Vector3.up);
            stream.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "{0},{1},{2},{3},{4:F6},{5:F6},{6:F6},{7:F5},{8:F5},{9:F3},{10:F5},{11:F5},{12:F5},{13:F5},{14:F3},{15:F3},{16:F3},{17:F3},{18:F4},{19:F6},{20:F6}",
                Time.frameCount,sport,tick,phase,engine,update,pose,p.x,p.y,p.z,a,b,c,d,angle,eye.x,eye.y,eye.z,heading,Shader.GetGlobalFloat("_HillTime"),Time.timeAsDouble));
            if(Time.frameCount%120==0)stream.Flush();
        }
        public void Dispose(){stream.Dispose();}
    }
}
