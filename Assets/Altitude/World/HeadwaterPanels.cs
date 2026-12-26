using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Altitude
{
    /// Subdivide only the existing northern horizon edges crossing the channel.
    /// Share each inserted vertex. A five-triangle fan stitches the transition
    /// to an uncut edge. The collision query reads the identical triangles.
    public sealed class HeadwaterPanels
    {
        sealed class Row
        {
            public readonly Vector3[] P;
            public readonly int[] Cut;
            public readonly int Start;
            public Row(int n,int start){P=new Vector3[n];Cut=new int[n];Start=start;}
        }
        readonly int columns;
        readonly List<Row> rows=new List<Row>();
        readonly List<Vector3> inserts=new List<Vector3>();
        readonly List<int> ids=new List<int>();
        bool ready;
        // Left edge slots 0..4, right edge 5..9, in order of increasing Z.
        static readonly byte[][] Pattern={
            new byte[]{0,4,9,0,9,5},
            new byte[]{0,1,5,1,2,5,2,9,5,2,3,9,3,4,9},
            new byte[]{0,4,7,0,6,5,0,7,6,4,8,7,4,9,8},
            new byte[]{0,1,6,0,6,5,1,2,7,1,7,6,2,3,8,2,8,7,3,4,9,3,9,8}
        };
        public HeadwaterPanels(int n){columns=n;}

        /// Call for every north vertex including both corner posts and ring zero.
        /// True means this single quad will be emitted by Append instead.
        public bool Edge(int column,int id,Vector3 p)
        {
            if(column==0)rows.Add(new Row(columns,id));
            int k=rows.Count-1;
            var row=rows[k];
            row.P[column]=p;
            if(k==0)return false;
            var a=rows[k-1].P[column];
            if(p.z-a.z>32&&HeadwaterValley.Near((p.x+a.x)*.5f,(p.z+a.z)*.5f)){
                row.Cut[column]=inserts.Count+1;
                for(int i=1;i<4;i++)inserts.Add(Vector3.LerpUnclamped(a,p,i*.25f));
            }
            return column>0&&(row.Cut[column-1]!=0||row.Cut[column]!=0);
        }
        static int Shape(Row r,int u)=>(r.Cut[u]!=0?1:0)+(r.Cut[u+1]!=0?2:0);
        int Id(int k,int u,int slot)
        {
            if(slot>=5){u++;slot-=5;}
            if(slot==0||slot==4)return rows[k-1+slot/4].Start+u;
            return ids[rows[k].Cut[u]+slot-2];
        }
        Vector3 Vertex(int k,int u,int slot)
        {
            if(slot>=5){u++;slot-=5;}
            if(slot==0||slot==4)return rows[k-1+slot/4].P[u];
            return inserts[rows[k].Cut[u]+slot-2];
        }
        public void Append(Func<Vector3,int> add,Action<int,int,int> triangle,Func<float,float,float> heights)
        {
            if(ready)throw new InvalidOperationException("Panels already emitted");
            for(int i=0;i<inserts.Count;i++){
                var p=inserts[i];p.y=heights(p.x,p.z);
                inserts[i]=p;ids.Add(add(p));
            }
            for(int k=1;k<rows.Count;k++)for(int u=0;u<columns-1;u++){
                int shape=Shape(rows[k],u);
                if(shape==0)continue;
                var t=Pattern[shape];
                for(int j=0;j<t.Length;j+=3)
                    triangle(Id(k,u,t[j]),Id(k,u,t[j+1]),Id(k,u,t[j+2]));
            }
            ready=true;
        }

        public bool TryHeight(float x,float z,out float height)
        {
            height=0;
            int lo=0,hi=rows.Count-1;
            if(!ready||hi<1||z<rows[0].P[0].z||z>rows[hi].P[0].z)return false;
            while(hi-lo>1){int k=(lo+hi)>>1;if(rows[k].P[0].z<z)lo=k;else hi=k;}
            var a=rows[lo].P;var b=rows[hi].P;
            float t=InverseLerp(a[0].z,b[0].z,z);
            float left=Lerp(a[0].x,b[0].x,t),right=Lerp(a[columns-1].x,b[columns-1].x,t);
            if(x<left||x>right)return false;
            int u=Min(columns-2,FloorToInt((x-left)/(right-left)*(columns-1)));
            var tri=Pattern[Shape(rows[hi],u)];
            for(int i=0;i<tri.Length;i+=3){
                var p=Vertex(hi,u,tri[i]);
                var q=Vertex(hi,u,tri[i+1])-p;
                var r=Vertex(hi,u,tri[i+2])-p;
                float inv=1/(q.z*r.x-q.x*r.z);
                float f=((z-p.z)*r.x-(x-p.x)*r.z)*inv;
                float g=((x-p.x)*q.z-(z-p.z)*q.x)*inv;
                if(f<-.0002f||g<-.0002f||f+g>1.0002f)continue;
                height=p.y+q.y*f+r.y*g;return true;
            }
            return false;
        }
    }
}
