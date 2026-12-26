using UnityEngine;
using UnityEngine.Rendering;
using static Altitude.Geometry;

namespace Altitude
{
    /// Two pooled meshes. Soft plumes and small bright grains share an existing
    /// radial alpha shader. Snow already thrown stays in world space as we turn.
    sealed class SkiWake
    {
        const int Count=624,Trail=32;
        struct Flake { public Vector3 pos,v; public float size,time,life,angle,aspect; }
        struct Stamp { public Vector3 left,right,width; }
        readonly Flake[] chips=new Flake[Count];
        readonly Stamp[] track=new Stamp[Trail];
        readonly Vector3[] points=new Vector3[Count*4],marks=new Vector3[Trail*4];
        readonly Mesh mist,furrows;
        readonly Transform camera;
        readonly System.Random dice=new System.Random(4186);
        int last,steps;
        float credit,decay;
        float R(float a,float b)=>a+(b-a)*(float)dice.NextDouble();
        public SkiWake(Studio studio)
        {
            camera=studio.Cam.transform;
            mist=Buffer(studio,"Thrown powder",points,Count,new Color(1.24f,1.292f,1.337f,1),true);
            furrows=Buffer(studio,"Passing edges",marks,Trail,new Color(.047f,.091f,.172f,.45f),false);
        }
        static Mesh Buffer(Studio studio,string label,Vector3[] positions,int count,Color color,bool spray)
        {
            var node=Node(studio.Root,label);
            var m=new Mesh{name=label};
            m.MarkDynamic();
            var ids=new int[spray?6*count:12*(count-1)];
            var tint=new Color32[positions.Length];
            var uv=new Vector2[positions.Length];
            void Quad(int i,int a,int b,int c,int d)
            {
                ids[i]=a;ids[i+1]=b;ids[i+2]=c;
                ids[i+3]=a;ids[i+4]=c;ids[i+5]=d;
            }
            for(int k=0;k<count;k++){
                int p=k*4;
                if(spray){
                    Quad(k*6,p,p+1,p+2,p+3);
                    uv[p]=new Vector2(0,0);uv[p+1]=new Vector2(1,0);
                    uv[p+2]=new Vector2(1,1);uv[p+3]=new Vector2(0,1);
                    var shade=new Color32(255,252,246,(byte)(k%3==0?31:221));
                    tint[p]=tint[p+1]=tint[p+2]=tint[p+3]=shade;
                }else{
                    if(k>0){
                        Quad(12*(k-1),p-4,p-3,p+1,p);
                        Quad(12*(k-1)+6,p-2,p-1,p+3,p+2);
                    }
                    uv[p]=uv[p+2]=new Vector2(0,.5f);
                    uv[p+1]=uv[p+3]=new Vector2(1,.5f);
                    var shade=new Color32(255,255,255,(byte)(215*(1-k/(float)(count-1))));
                    tint[p]=tint[p+1]=tint[p+2]=tint[p+3]=shade;
                }
            }
            m.vertices=positions;m.colors32=tint;m.uv=uv;m.triangles=ids;
            node.gameObject.AddComponent<MeshFilter>().sharedMesh=m;
            var r=node.gameObject.AddComponent<MeshRenderer>();
            var material=studio.Material("Mist",label);
            material.SetColor("_MistColor",color);
            r.sharedMaterial=material;r.shadowCastingMode=ShadowCastingMode.Off;
            return m;
        }
        public void Reset()
        {
            System.Array.Clear(chips,0,chips.Length);
            System.Array.Clear(points,0,points.Length);
            System.Array.Clear(marks,0,marks.Length);
            mist.vertices=points;furrows.vertices=marks;
            credit=decay=last=steps=0;
        }
        void StampTrail(Vector3 pos,Vector3 right,float width,float half,bool inSnow)
        {
            if(!inSnow)steps=0;
            if(inSnow){
                steps=Mathf.Min(steps+1,Trail);
                for(int i=steps-1;i>0;i--)track[i]=track[i-1];
                track[0]=new Stamp{left=pos-right*half,right=pos+right*half,width=right*width};
            }else track[0]=new Stamp{left=pos,right=pos};
            for(int k=0;k<Trail;k++){
                var p=track[Mathf.Clamp(k,0,Mathf.Max(0,steps-1))];
                int j=4*k;
                marks[j]=p.left-p.width;marks[j+1]=p.left+p.width;
                marks[j+2]=p.right-p.width;marks[j+3]=p.right+p.width;
            }
            furrows.vertices=marks;
            furrows.bounds=new Bounds(pos,Vector3.one*42);
        }
        public void Spray(float dt,Vector3 ground,Quaternion q,float speed,float snow,float lean,float load,float brake,float hit)
        {
            // Keep airborne snow moving after the skis leave the ground
            // or finish braking. Stop uploading once the last 380 ms have elapsed.
            if(snow>0)decay=.4f;
            else if(decay<=0)return;
            else decay-=dt;
            var r=q*Vector3.right;var up=q*Vector3.up;var f=q*Vector3.forward;
            float power=Mathf.Clamp01(1.07f*load+brake*.46f+hit);
            float half=.166f+.082f*brake;
            StampTrail(ground-f*.69f+up*.013f,r,.048f+.043f*power,half,snow>.07f);
            credit+=dt*snow*(274+1700*power);
            while(credit>=1){
                credit-=1;
                float sign=R(-1,1)<Mathf.Clamp(-lean*.037f,-.86f,.86f)?1:-1;
                bool fog=last%3==0;
                var pos=ground+r*(sign*half)-f*R(.28f,.78f)+up*.029f;
                var v=r*(sign*R(1.24f,5.65f)*(.53f+.91f*power))+up*(R(.75f,4.09f)*(.58f+1.07f*power));
                v+=f*(speed*R(.37f,.93f));
                var life=R(.16f,.38f);
                float radius=(fog?R(.10f,.24f):R(.006f,.023f))*(.52f+.86f*power);
                chips[last]=new Flake{pos=pos,v=v,life=life,time=0,size=radius,angle=R(-.31f,.24f)+.24f*sign,aspect=fog?R(.29f,.66f):R(.59f,1.07f)};
                last=(last+1)%Count;
            }
            var across=camera.right;var rise=camera.up;
            for(int i=0;i<Count;i++){
                ref var c=ref chips[i];int j=i*4;
                if(c.time>=c.life){points[j]=points[j+1]=points[j+2]=points[j+3]=ground;continue;}
                c.pos+=c.v*dt;
                c.v=c.v*Mathf.Exp(-dt*2.1f)+Vector3.down*(dt*9.81f);
                c.time+=dt;
                float age=Mathf.Clamp01(c.time/c.life);
                float radius=c.size*(1-age)*(i%3==0?1.12f+2.49f*age:1);
                var x=(across+rise*c.angle)*(radius*(i%3==0?1.71f:1));
                var y=(rise-across*c.angle)*(radius*c.aspect);
                points[j]=c.pos-x-y;points[j+1]=c.pos+x-y;
                points[j+2]=c.pos+x+y;points[j+3]=c.pos-x+y;
            }
            mist.vertices=points;
            mist.bounds=new Bounds(ground,Vector3.one*38);
        }
    }
}
