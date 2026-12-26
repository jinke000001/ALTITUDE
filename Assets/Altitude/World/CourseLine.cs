using UnityEngine;
using System.Collections.Generic;
namespace Altitude
{
    /// Hermite through survey points. Resample by distance so jumps and tight corners
    /// have the same tick spacing. Extrapolate past endpoints for chase cameras.
    public sealed class CourseLine
    {
        const int Rate=4;
        readonly Vector3[] positions;
        readonly float resolution;
        public readonly float Length;
        public CourseLine(bool horizontal,params Vector3[] points)
        {
            float Metric(Vector3 a){if(horizontal)a.y=0;return a.magnitude;}
            var dense=new List<Vector3>{points[0]};
            var distance=new List<float>{0f};
            float total=0;
            for(int i=1;i<points.Length;i++){
                Vector3 a=points[i-1], b=points[i], ab=b-a;
                var prev=i>1?points[i-2]:a-ab;
                var next=i+1<points.Length?points[i+1]:b+ab;
                float len=Metric(ab);
                var m=(b-prev)*(len/(len+Metric(a-prev)));
                var n=(next-a)*(len/(len+Metric(next-b)));
                int slices=Mathf.CeilToInt(len*6);
                for(int j=1;j<=slices;j++){
                    float t=j/(float)slices,u=1-t;
                    var p=a+ab*(t*t*(3-2*t))+m*(u*u*t)-n*(u*t*t);
                    total+=Metric(p-dense[dense.Count-1]);
                    dense.Add(p);distance.Add(total);
                }
            }
            int count=Mathf.CeilToInt(total*Rate);
            positions=new Vector3[count+1];Length=total;resolution=count/total;
            int seg=1;
            for(int j=0;j<=count;j++){
                float s=j/resolution;
                while(seg+1<distance.Count&&distance[seg]<s)seg++;
                float t=Mathf.InverseLerp(distance[seg-1],distance[seg],s);
                positions[j]=Vector3.LerpUnclamped(dense[seg-1],dense[seg],t);
            }
        }
        public Vector3 At(float s)
        {
            float f=s*resolution;
            int i=Mathf.Clamp((int)f,0,positions.Length-2);
            return Vector3.LerpUnclamped(positions[i],positions[i+1],f-i);
        }
        public Vector3 Direction(float s,float span=.75f)=>(At(s+span)-At(s-span)).normalized;
        public Vector3 Side(float s)=>Vector3.Cross(Vector3.up,Direction(s)).normalized;
        public float Curvature(float s,float span=2)
        {
            var a=Side(s-span);
            var b=Side(s+span);
            return (a.z*b.x-a.x*b.z)/(2*span);
        }
        public float Grade(float s,float span=1)=>(At(s+span).y-At(s-span).y)/(2*span);
    }
}
