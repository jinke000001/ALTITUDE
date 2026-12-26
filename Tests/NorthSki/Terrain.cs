using UnityEngine;
using Altitude;
using System;
using System.IO;
using System.Diagnostics;
using static UnityEngine.Mathf;
using static System.Console;

partial class Probe
{
    // Exact existing near mesh and polar far mesh topology, including their
    // different winding. No native Perlin call or additional horizon cuts.
    sealed class Ground
    {
        readonly int x0,z0,n,depth,step;
        readonly float[] near;
        readonly float[,] west,north;
        readonly float[] extents=new float[116];
        readonly float backdrop;
        public int sampled;
        public long elapsed;
        public Ground(float high)
        {
            backdrop=high;
            using var reader=new BinaryReader(File.OpenRead(Path.Combine(Survey,"surface.bin")));
            x0=reader.ReadInt32();z0=reader.ReadInt32();n=reader.ReadInt32();depth=reader.ReadInt32();step=reader.ReadInt32();
            Require(x0==-1125&&z0==-900&&n==451&&depth==569&&step==5,"terrain export");
            near=new float[n*depth];for(int i=0;i<near.Length;i++)near[i]=reader.ReadSingle();
            west=new float[116,depth];north=new float[116,n];
            var sw=Stopwatch.StartNew();
            for(int j=0;j<depth;j++)for(int i=0;i<n;i++){
                int id=i+j*n;
                near[id]=NorthPiste.Sculpt(x0+i*step,z0+j*step,near[id]);sampled++;
            }
            for(int k=0;k<extents.Length;k++){
                float e=extents[k]=k==0?0:extents[k-1]+Min(127,5+.053f*k*k);
                for(int j=0;j<depth;j++){
                    float x=x0-e,z=z0+j*step;
                    z+=e*(z/(z>0?1940:-z0));
                    west[k,j]=k==0?near[j*n]:NorthPiste.Sculpt(x,z,high);sampled++;
                }
                for(int i=0;i<n;i++){
                    float z=1940+e,x=x0+i*step;
                    x+=e*(x/-x0);
                    north[k,i]=k==0?near[(depth-1)*n+i]:NorthPiste.Sculpt(x,z,high);sampled++;
                }
            }
            sw.Stop();elapsed=sw.ElapsedTicks;
        }
        public float Height(float x,float z)
        {
            float e=Max(x0-x,z-1940);
            if(e<=0){
                float a=(x-x0)/step,b=(z-z0)/step;
                int i=Min((int)a,n-2),j=Min((int)b,depth-2);a-=i;b-=j;
                int l=j*n+i;
                return (1-Max(a,b))*near[l]+Min(a,b)*near[l+n+1]+(a>=b?(a-b)*near[l+1]:(b-a)*near[l+n]);
            }
            int lo=0,hi=extents.Length-1;
            while(hi-lo>1){int m=(lo+hi)>>1;if(extents[m]<e)lo=m;else hi=m;}
            float t=InverseLerp(extents[lo],extents[hi],e);
            bool nw=x0-x>z-1940;
            float v=nw?(z/(1+e/1940)-z0)/step:(x/(1+e/-x0)-x0)/step;
            int u=Clamp((int)v,0,(nw?depth:n)-2);
            float w=(v-u)*(1+e/(nw?1940:-x0));
            float a0=1+extents[lo]/(nw?1940:-x0),a1=1+extents[hi]/(nw?1940:-x0);
            var map=nw?west:north;
            if(w<=t*a1)return (1-t)*map[lo,u]+(t-w/a1)*map[hi,u]+w/a1*map[hi,u+1];
            float frac=(w-t*a1)/a0;
            return (1-t-frac)*map[lo,u]+frac*map[lo,u+1]+t*map[hi,u+1];
        }
    }
    static void Terrain()
    {
        using var marks=CSV("ground","s,min,offset,minMarginX,minMarginZ,centreClear,nearLeft,nearRight,bed,background");
        foreach(float h in new[]{100,2300}){
            var surface=new Ground(h);
            float worst=1e9f,best=-1e9f,location=0,x=0;
            int failures=0,count=0;
            for(int k=0;k<=Long.Prefix*2;k++){
                float s=k*.5f;
                float Bound(float d){var q=Long.At(s,d);return q.y-surface.Height(q.x,q.z);}
                float least=1e9f,side=0;
                for(int j=-25;j<=25;j++){
                    float gap=Bound(j);
                    if(gap<least){least=gap;side=j;}
                    if(gap<.14f)failures++;
                    worst=Min(worst,gap);best=Max(best,gap);count++;
                    if(gap==worst){location=s;x=j;}
                }
                var q=Long.At(s,side);
                if(k%10==0||least<.14f)marks.WriteLine($"{s},{least:F3},{side},{q.x},{q.z},{Bound(0):F3},{Bound(-42):F3},{Bound(42):F3},{Bound(100):F3},{h}");
            }
            Require(failures==0&&worst>.25f,"terrain crossed piste");
            WriteLine($"base={h} samples={surface.sampled} {surface.elapsed*1e3/Stopwatch.Frequency:F2}ms. {failures}/{count} too close. min {worst:F3}m at {location},{x}, max {best:F3}");
        }
    }
}
