using System.IO;
using UnityEngine;

namespace Altitude
{
    // Query the exact triangles after Unity has populated the visible layer.
    // In particular the rocks use Unity's native Euler rotations.
    static class WestProof
    {
        public static void Save(RunEvidence report,GameObject trail,GameObject choice)
        {
            if(!report.Auto||(report.Command!="west"&&report.Command!="bike")||RunEvidence.Arg("-altGrid")!="1")return;
            string path=Path.Combine(report.Folder,"west-triangles.bin");
            if(File.Exists(path))return;
            using var w=new BinaryWriter(new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.Read,1<<16));
            w.Write(0x57535431);
            w.Write(report.Command);
            int sections=0,count=0;
            foreach(var layer in new[]{trail,choice})foreach(var filter in layer.GetComponentsInChildren<MeshFilter>(true)){
                string name=filter.name,parent=filter.transform.parent.name;
                bool bank=parent.StartsWith("Stream bank ",System.StringComparison.Ordinal);
                int kind=name.StartsWith("Till ",System.StringComparison.Ordinal)?1:
                    name=="Roots"?(bank?2:3):name=="Saddle gate"?4:
                    name=="Cedar supports"?5:name=="Snow creek"?6:
                    name=="雪溪栈道"?7:bank?8:name.StartsWith("Moraine ",System.StringComparison.Ordinal)?9:0;
                if(kind==0)continue;
                var mesh=filter.sharedMesh;
                var points=mesh.vertices;var indices=mesh.triangles;
                var matrix=filter.transform.localToWorldMatrix;
                w.Write(kind);w.Write(parent+"/"+name);
                w.Write(points.Length);w.Write(indices.Length);
                foreach(var loc in points){
                    var p=matrix.MultiplyPoint3x4(loc);
                    w.Write(p.x);w.Write(p.y);w.Write(p.z);
                }
                foreach(var i in indices)w.Write(i);
                sections++;count+=indices.Length/3;
            }
            w.Write(0);
            report.Event("west-mesh",$"sections={sections} triangles={count}");
        }
    }
}
