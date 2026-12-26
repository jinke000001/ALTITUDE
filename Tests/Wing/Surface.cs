using System;
using System.IO;
using UnityEngine;
using static System.MathF;
sealed class Surface
{
    readonly int x0,z0,n,depth,step;
    readonly float[] h;
    public Surface(string path)
    {
        using var r=new BinaryReader(File.OpenRead(path));
        x0=r.ReadInt32();z0=r.ReadInt32();n=r.ReadInt32();depth=r.ReadInt32();step=r.ReadInt32();
        if(n<2||depth<2||step<1||r.BaseStream.Length!=20L+4L*n*depth)throw new Exception("invalid grid");
        h=new float[n*depth];for(int i=0;i<h.Length;i++)h[i]=r.ReadSingle();
    }
    static float Smooth(float x,float l,float r)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(l,r,x));
    static float Water(float z)=>14*Smooth(z,198,216)+21*Smooth(z,275,300)+30*Smooth(z,394,415)+Max(0,z-415)*.128f;
    public float Ground(Vector3 p,Vector3 landing,bool graded=true)
    {
        float x=(p.x-x0)/step,z=(p.z-z0)/step;
        int i=Math.Clamp((int)x,0,n-2),j=Math.Clamp((int)z,0,depth-2);
        float a=Math.Clamp(x-i,0,1),b=Math.Clamp(z-j,0,1);
        int k=j*n+i;
        float y=a>=b?(1-a)*h[k]+(a-b)*h[k+1]+b*h[k+n+1]:(1-b)*h[k]+(b-a)*h[k+n]+a*h[k+n+1];
        float d=Sqrt((p.x-landing.x)*(p.x-landing.x)+(p.z-landing.z)*(p.z-landing.z));
        if(graded)y=Mathf.Lerp(landing.y,y,Smooth(d,47,81));
        return Max(Water(p.z),y);
    }
}
