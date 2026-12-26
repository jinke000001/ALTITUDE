using UnityEngine;
using static UnityEngine.Mathf;
namespace Altitude
{
    /// Orthographic height mask for small scenery above the terrain. Only built
    /// during a flight. The hollow bridge is deliberately tested separately.
    public sealed class FlightSurface
    {
        const int West=-963,South=-861,Width=1285,Rows=2208;
        const float Step=1.5f;
        readonly float[] surface=new float[Width*Rows];
        readonly Valley land;
        // A rounded tree centre and a rounded wing tip can move towards one
        // another by two half-cells. On a road shelf that turns a high maple
        // into a solid wall in front of the visible rock. Keep those crowns
        // sparse, and evaluate their radii in unrounded world coordinates.
        readonly struct Crown
        {
            public readonly Vector3 Root;
            public readonly float Height,Radius;
            readonly int species;
            public Crown(Vector3 root,float h,int species){
                Root=root;Height=h;Radius=Clamp(h*.171f,.6f,9);
                this.species=species;
            }
            public float Top(float x,float z,float ceiling)
            {
                // A crown on a steep bank can extend over empty air. The
                // lowest vertex of its crossed cards is 7.5% below the foot.
                if(ceiling<Root.y-Height*.075f)return float.NegativeInfinity;
                float dx=x-Root.x,dz=z-Root.z;
                float t=(dx*dx+dz*dz)/(Radius*Radius);
                if(t>1)return float.NegativeInfinity;
                if(species==1||species==2){
                    // Alpha at the bottom of the larch and maple sheets is
                    // a trunk. Blend to the existing envelope as branches start.
                    float uv=(ceiling-Root.y)/Height+.075f;
                    float spread=species==1?InverseLerp(.185f,.245f,uv):InverseLerp(.245f,.410f,uv);
                    float reach=Lerp(.019f*Height,Radius,spread);
                    if(dx*dx+dz*dz>reach*reach)return float.NegativeInfinity;
                }
                return Root.y+Height*(.93f-.56f*t);
            }
        }
        readonly System.Collections.Generic.Dictionary<int,System.Collections.Generic.List<Crown>> ledges=new();
        // An opt-in replay audit only. Hold real submitted strips until all
        // landing surfaces are built, then query the same path as the sports.
        readonly System.Collections.Generic.List<Geometry> strips=
            Application.isBatchMode&&RunEvidence.Arg("-altPaving")=="1" ?
                new System.Collections.Generic.List<Geometry>(13):null;
        readonly System.Collections.Generic.List<Geometry> eastStrips;
        readonly PassSurface channel=new PassSurface();
        public void IncludeApproach(Geometry deck)
        {
            eastStrips?.Add(deck);
            // Both branches of the aircraft course and both wing routes end
            // eastward at x <= 1300. Keep another 20 m for wingtip probes.
            deck.Triangles((a,b,c)=>{
                if(Min(a.x,Min(b.x,c.x))<=1320)channel.IncludeTop(a,b,c);
            });
        }
        public void River(Geometry g,bool solid=false)=>channel.IncludeSheet(g,solid);
        public FlightSurface(Valley valley)
        {
            land=valley;
            if(strips!=null)eastStrips=new System.Collections.Generic.List<Geometry>(67);
        }
        public float Height(float x,float z)=>HeightBelow(x,z,float.PositiveInfinity);
        public float HeightBelow(float x,float z,float ceiling)
        {
            int a=RoundToInt((x-West)/Step),b=RoundToInt((z-South)/Step);
            float top=0;
            if(a>=0&&b>=0&&a<Width&&b<Rows){
                int cell=a+b*Width;
                top=surface[cell];
                if(ledges.TryGetValue(cell,out var local))
                    for(int k=0;k<local.Count;k++)top=Max(top,local[k].Top(x,z,ceiling));
            }
            top=Max(top,channel.Height(x,z));
            float ground=z<=1940?land.Triangle(x,z):
                (land.Northern.TryHeight(x,z,out var h)?h:Valley.Backcountry(x,z));
            return Max(top,ground);
        }
        public void Survey(RunEvidence report)
        {
            if(!report.Auto||string.IsNullOrEmpty(report.Folder)||RunEvidence.Arg("-altGrid")!="1")return;
            if(strips!=null&&strips.Count>0){
                RiverProof.Pavement(report.Folder,eastStrips,this,true);
                eastStrips.Clear();
                RiverProof.Pavement(report.Folder,strips,this);
                strips.Clear();
            }
            string file=System.IO.Path.Combine(report.Folder,"obstacles.bin");
            if(System.IO.File.Exists(file))return;
            using var w=new System.IO.BinaryWriter(System.IO.File.Open(file,System.IO.FileMode.CreateNew));
            w.Write(West);w.Write(South);w.Write(Width);w.Write(Rows);w.Write(Step);
            var bytes=new byte[surface.Length*4];
            System.Buffer.BlockCopy(surface,0,bytes,0,bytes.Length);
            w.Write(bytes);
        }
        public void LedgeTree(Vector3 p,float h,int species=-1)
        {
            var crown=new Crown(p,h,species);
            int x0=Max(0,FloorToInt((p.x-crown.Radius-West)/Step));
            int x1=Min(Width-1,CeilToInt((p.x+crown.Radius-West)/Step));
            int z0=Max(0,FloorToInt((p.z-crown.Radius-South)/Step));
            int z1=Min(Rows-1,CeilToInt((p.z+crown.Radius-South)/Step));
            for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){
                int key=z*Width+x;
                if(!ledges.TryGetValue(key,out var list))ledges.Add(key,list=new System.Collections.Generic.List<Crown>(2));
                list.Add(crown);
            }
        }
        public void Tree(Vector3 p,float h)
        {
            int x=RoundToInt((p.x-West)/Step),z=RoundToInt((p.z-South)/Step);
            int radius=Clamp(RoundToInt(h*.171f/Step),1,6);
            if(x<radius||z<radius||x>=Width-radius||z>=Rows-radius)return;
            int centre=x+z*Width;
            for(int k=-radius;k<=radius;k++)for(int j=-radius;j<=radius;j++){
                float ds=(float)(k*k+j*j)/(radius*radius);
                if(ds>1)continue;
                int index=centre+k+j*Width;
                surface[index]=Max(surface[index],p.y+h*(.93f-.56f*ds));
            }
        }
        public void Include(Geometry geo)=>geo.Triangles(Triangle);
        public void IncludeHighway(Geometry slab,float begin,float end)
        {
            strips?.Add(slab);
            // Redbow is open beneath the arch and has its own 3D collision.
            // Only the two slabs crossing the abutments need filtering.
            if(end<=EchoRoute.BridgeStart||begin>=EchoRoute.BridgeEnd){slab.Triangles(Paved);return;}
            if(begin>=EchoRoute.BridgeStart&&end<=EchoRoute.BridgeEnd)return;
            const float half=(EchoRoute.BridgeEnd-EchoRoute.BridgeStart)*.5f;
            slab.Triangles((a,b,c)=>{
                if(Abs(a.x+b.x+c.x)>=3*half)Paved(a,b,c);
            });
        }
        void Paved(Vector3 a,Vector3 b,Vector3 c)
        {
            // Preserve the coarse safety margin, but don't let a probe between
            // 1.5 m grid cells sink through the camber or the edge of a lane.
            Triangle(a,b,c);
            channel.IncludeTop(a,b,c);
        }
        void Triangle(Vector3 p,Vector3 q,Vector3 r)
        {
            // Conservative sampling of upward-facing triangles. This keeps narrow
            // crests and the tips of the rocky islets out of the aircraft's path.
            Vector3 a=q-p,b=r-p;
            float area=a.z*b.x-a.x*b.z;
            if(area<.003f)return;
            float inv=1/area;
            int left=Max(0,CeilToInt((Min(p.x,Min(q.x,r.x))-West)/Step));
            int right=Min(Width-1,FloorToInt((Max(p.x,Max(q.x,r.x))-West)/Step));
            int near=Max(0,CeilToInt((Min(p.z,Min(q.z,r.z))-South)/Step));
            int far=Min(Rows-1,FloorToInt((Max(p.z,Max(q.z,r.z))-South)/Step));
            for(int z=near;z<=far;z++)for(int x=left;x<=right;x++){
                float dx=West+x*Step-p.x,dz=South+z*Step-p.z;
                float u=(dz*b.x-dx*b.z)*inv,v=(dx*a.z-dz*a.x)*inv;
                if(u<0||v<0||u+v>1)continue;
                int index=x+z*Width;
                surface[index]=Max(surface[index],p.y+u*a.y+v*b.y);
            }
        }
    }
}
