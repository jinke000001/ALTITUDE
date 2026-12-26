using UnityEngine;
using static UnityEngine.Mathf;
namespace Altitude
{
    // The sun never moves during a run. Trace to the horizon on the survey
    // once, then reuse the visibility in the rock, vegetation and lake passes.
    public sealed class RidgeLight
    {
        // The near survey ends where the river and snow routes start. Rasterise
        // the indexed ridges once, so distant cliffs can shadow the opposite
        // bank. Keep the fine grid for the village and forest.
        public static void Outer(Studio scene,Geometry rock,float[] central,int span,int rows,int step,int x0,int z0)
        {
            string mode=RunEvidence.Arg("-altShade");
            if(scene.Night||mode=="off"||mode=="near")return;
            const int n=961,west=-7200,south=-2250,pitch=15;
            var heights=new float[n*n];
            for(int j=0;j<rows;j+=pitch/step)
                for(int i=0;i<span;i+=pitch/step)
                    heights[(j*step+z0-south)/pitch*n+(i*step+x0-west)/pitch]=central[j*span+i];
            rock.Triangles((p,q,r)=>{
                int left=Max(0,CeilToInt((Min(p.x,Min(q.x,r.x))-west)/pitch));
                int right=Min(n-1,FloorToInt((Max(p.x,Max(q.x,r.x))-west)/pitch));
                if(left>right)return;
                int first=Max(0,CeilToInt((Min(p.z,Min(q.z,r.z))-south)/pitch));
                int last=Min(n-1,FloorToInt((Max(p.z,Max(q.z,r.z))-south)/pitch));
                if(first>last)return;
                var a=q-p;var b=r-p;
                float area=a.z*b.x-a.x*b.z;
                if(Abs(area)<.00005f)return;
                float inv=1/area;
                for(int z=first;z<=last;z++)for(int x=left;x<=right;x++){
                    float dx=west+x*pitch-p.x,dz=south+z*pitch-p.z;
                    float u=(dz*b.x-dx*b.z)*inv,v=(dx*a.z-dz*a.x)*inv;
                    if(u>=-.0001f&&v>=-.0001f&&u+v<=1.0001f)
                        heights[z*n+x]=p.y+u*a.y+v*b.y;
                }
            });
            Bake(scene,heights,n,n,pitch,west,south,true);
        }
        public static void Bake(Studio s,float[] y,int n,int depth,int pitch,int x0,int z0,bool outer=false)
        {
            if(s.Night||RunEvidence.Arg("-altShade")=="off")return;
            var sun=-s.Sun.transform.forward;
            float run=1f/Sqrt(sun.x*sun.x+sun.z*sun.z);
            var pixels=new Color32[y.Length];
            const int steps=24;
            var u=new int[steps];var v=new int[steps];var rise=new float[steps];
            for(int k=0;k<steps;k++){
                float d=k<9?2+k:11+(k-9)*(k-6)*.48f;
                u[k]=RoundToInt(sun.x*run*d);v[k]=RoundToInt(sun.z*run*d);
                rise[k]=sun.y*run*d*pitch;
            }
            for(int j=0;j<depth;j++)for(int i=0;i<n;i++){
                int idx=j*n+i;
                float value=y[idx],shadow=0,occlusion=0;
                for(int k=0;k<steps;k++){
                    int a=i+u[k],b=j+v[k];
                    if(a<0||a>=n||b<0||b>=depth)break;
                    shadow=Max(shadow,y[b*n+a]-rise[k]-value);
                }
                if(i>14&&j>14&&i<n-15&&j<depth-15){
                    for(int k=4;k<=14;k+=10){
                        int row=n*k;
                        float level=Max(0,y[idx+k]+y[idx-k]-2*value)+Max(0,y[idx+row]+y[idx-row]-2*value);
                        occlusion+=Clamp01(level/(pitch*k*2.82f))*.5f;
                    }
                }
                int raw=Clamp(RoundToInt((value+512)*16),0,65535);
                pixels[idx]=new Color32((byte)Clamp(RoundToInt(shadow*.9f),0,255),(byte)RoundToInt(255*occlusion),(byte)(raw>>8),(byte)(raw&255));
            }
            var map=new Texture2D(n,depth,TextureFormat.RGBA32,false,true){name=outer?"Distant ridges":"Ridge visibility",wrapMode=TextureWrapMode.Clamp};
            map.SetPixels32(pixels);map.Apply(false,true);
            s.SetRidge(map,new Vector4(x0-pitch*.5f,z0-pitch*.5f,1f/(n*pitch),1f/(depth*pitch)),outer);
        }
    }
}
