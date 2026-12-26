using UnityEngine;
using static Altitude.Geometry;
namespace Altitude
{
    public sealed class Canopy
    {
        static readonly string[] Species={"Fir","Larch","Maple","LarchSpray","PineSpray","LarchSprayB","PineSprayB","Fern","FernRust","Bilberry","Tuft","Sedge"};
        readonly Studio studio;
        public FlightSurface Flight;
        public System.Func<Vector3,bool> CanPlant;
        readonly System.Collections.Generic.List<(Vector3 p,float height,int species)> samples;
        readonly System.Collections.Generic.List<(int end,string batch)> batches;
        public void Project(Camera eye,string file)
        {
            if(samples==null)return;
            using var text=new System.IO.StreamWriter(file,false);
            text.WriteLine("batch,x,y,z,h,px,py,depth,peak_x,peak_y");
            int b=0;
            var forward=eye.transform.forward;
            var origin=eye.transform.position;
            for(int i=0;i<samples.Count;i++){
                while(b<batches.Count&&i>=batches[b].end)b++;
                var root=samples[i];
                Vector3 p=root.p;
                if(Vector3.Dot(p-origin,forward)<65)continue;
                var pt=eye.WorldToScreenPoint(p);
                if(pt.x<0||pt.x>Screen.width||pt.y<Screen.height*.46f||pt.y>Screen.height)continue;
                var peak=eye.WorldToScreenPoint(p+Vector3.up*root.height);
                var name=b<batches.Count?batches[b].batch:"other";
                text.WriteLine(System.FormattableString.Invariant($"{name},{p.x:F3},{p.y:F3},{p.z:F3},{root.height:F1},{pt.x:F1},{Screen.height-pt.y:F1},{pt.z:F1},{peak.x:F1},{Screen.height-peak.y:F1}"));
            }
        }
        readonly Material[] materials=new Material[Species.Length];
        readonly Geometry[] batch=new Geometry[Species.Length];
        Geometry trunks=new Geometry();
        public Canopy(Studio studio)
        {
            this.studio=studio;
            if(RiverProof.Survey(studio)||studio.Night&&RunEvidence.Arg("-altRoots")=="1"){
                samples=new System.Collections.Generic.List<(Vector3,float,int)>();
                batches=new System.Collections.Generic.List<(int,string)>();
            }
            for(int i=0;i<batch.Length;i++)batch[i]=new Geometry();
        }
        public void ShoreTrees()
        {
            if(!RiverProof.Survey(studio))return;
            using var stream=new System.IO.FileStream(System.IO.Path.Combine(RunEvidence.Arg("-altOut"),"shore-trees.tsv"),System.IO.FileMode.CreateNew);
            using var output=new System.IO.StreamWriter(stream);
            const string header="batch\tx\ty\tz\th";
            output.WriteLine(header);
            using var pass=RunEvidence.Arg("-altPaving")=="1"?
                new System.IO.StreamWriter(new System.IO.FileStream(System.IO.Path.Combine(RunEvidence.Arg("-altOut"),"pass-trees.tsv"),System.IO.FileMode.CreateNew)):null;
            pass?.WriteLine(header+"\tspecies");
            int group=0;
            for(int i=0;i<samples.Count;i++){
                while(group<batches.Count&&i>=batches[group].end)group++;
                var tree=samples[i];
                var p=tree.p;
                if(p.z< -920||p.z>1700)continue;
                var target=Mathf.Abs(p.x)<=540?output:p.x<1350&&p.x>540?pass:null;
                if(target==null)continue;
                string label=group<batches.Count?batches[group].batch:"other";
                var row=System.FormattableString.Invariant($"{label}\t{p.x:R}\t{p.y:R}\t{p.z:R}\t{tree.height:R}");
                target.WriteLine(target==pass?row+"\t"+tree.species:row);
            }
        }
        Material LeafMaterial(int i)
        {
            if(!materials[i]){
                var m=studio.Material("Forest",Species[i]);
                m.SetTexture("_BaseMap",Resources.Load<Texture2D>("Canopy/"+Species[i]));
                materials[i]=m;
            }
            return materials[i];
        }
        public void Tree(Vector3 p,float h,int species,float turn,float tone,int planes=2,bool ledge=false)
        {
            if(StoneLine.Clearing(p.x,p.z)||StoneCreek.Flooded(p)||CanPlant!=null&&!CanPlant(p))return;
            if(ledge)Flight?.LedgeTree(p,h,species);else Flight?.Tree(p,h);
            samples?.Add((p,h,species));
            var g=batch[species];
            Color c=Color.Lerp(new Color(.56f,.58f,.61f),new Color(1,1,.9f),tone);
            if(species==1) c.g*=.8f+tone*.2f;
            p.y-=h*.075f;
            for(int k=0;k<planes;k++){
                float yaw=turn+Mathf.PI*k/planes;
                var side=new Vector3(Mathf.Sin(yaw),0,Mathf.Cos(yaw))*h*.375f;
                g.Quad(p-side,p-side+Vector3.up*h,p+side+Vector3.up*h,p+side,c);
            }
        }
        public void Near(Vector3 p,float h,int seed,bool gold)
        {
            if(StoneLine.Clearing(p.x,p.z)||StoneCreek.Flooded(p)||CanPlant!=null&&!CanPlant(p))return;
            Flight?.Tree(p,h);
            samples?.Add((p,h,-1));
            var rng=new System.Random(seed);
            float Range(float a,float b)=>a+(float)rng.NextDouble()*(b-a);
            Vector3 up=new Vector3(Range(-.048f,.048f),1,Range(-.045f,.045f));
            Vector3 foot=p-up*1.43f;
            float r=h*Range(.012f,.018f);
            trunks.Tube(foot,p+up*h,r*1.2f,r*.11f,C(0xE8DCCC),10,true,.34f);
            for(int i=0;i<7;i++){
                var v=new Vector3(Mathf.Sin(i*.9f),0,Mathf.Cos(i*.9f));
                trunks.Tube(p+up*r*2,p+v*r*4-Vector3.up*.31f,r*.68f,r*.083f,C(0x958460),5);
            }
            int count=rng.Next(57,83);
            float start=Range(.16f,.42f);
            for(int i=0;i<count;i++){
                float part=(float)i/count;
                float t=start+part*(.994f-start);
                float yaw=i*2.4f+seed;
                Vector3 dir=new Vector3(Mathf.Sin(yaw),0,Mathf.Cos(yaw));
                var right=Vector3.Cross(dir,Vector3.up);
                var a=p+up*h*t;
                var length=(1.12f-.93f*part)*h*Range(.163f,.258f);
                var b=a+(dir+Vector3.up*(part*.59f+Range(-.29f,.25f)))*length;
                if(part<.78f)trunks.Tube(a,Vector3.Lerp(a,b,.68f),.036f,.008f,C(0x594A37),4,false);
                var span=right*length*Range(.256f,.36f);
                var top=Vector3.Cross(right,b-a)*.231f+right*(Range(-.091f,.092f)*length);
                float tint=Range(.69f,1);
                var color=gold?new Color(tint,tint*Range(.69f,1),tint*.82f):new Color(tint,tint,tint);
                int index=(gold?3:4)+(i%3==0?2:0);
                var g=batch[index];
                g.Quad(a-span,b-span,b+span,a+span,color);
                g.Quad(a-top,b-top,b+top,a+top,color);
            }
        }
        // The first trees on an exposed shelf reach out for the light.
        // Use actual forked limbs near the chase camera, tied into the rock.
        public void ShelfLarch(Vector3 foot,Vector3 outwards,float h,int seed)
        {
            var random=new System.Random(seed);
            float Range(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());
            var up=Vector3.up;
            var side=Vector3.Cross(up,outwards).normalized;
            float bend=Range(-.13f,.18f);
            var root=foot-up*.57f;
            var fork=foot+(up*.37f+outwards*.12f+side*bend)*h;
            var lean=fork+(up*.34f+outwards*.085f-side*bend*.33f)*h;
            var tip=lean+(up*.265f+side*.071f)*h;
            void Log(Vector3 a,Vector3 b,float size,float end)
            {
                var axis=(b-a).normalized;
                trunks.Tube(a-axis*.067f,b+axis*.034f,size*h,end*h,C(0xC1AEA5),7,true,.59f);
            }
            Log(root,fork,.033f,.022f);Log(fork,lean,.023f,.013f);Log(lean,tip,.014f,.003f);
            Flight?.LedgeTree(foot,h);
            Flight?.LedgeTree(fork,.64f*h);
            samples?.Add((foot,h,-1));
            for(int j=0;j<21;j++){
                float f=j/21f;
                var basePoint=f<.52f?Vector3.Lerp(fork,lean,f/.52f):Vector3.Lerp(lean,tip,(f-.52f)/.48f);
                var angle=j*2.39f+Range(-.21f,.21f);
                var dir=outwards*Mathf.Cos(angle)+side*Mathf.Sin(angle);
                float len=Range(.27f,.48f)*(1-.67f*f);
                var elbow=basePoint+(dir*len*.43f+outwards*.059f+up*Range(-.09f,.13f))*h;
                var end=elbow+(dir*len*.57f+up*(.081f+.12f*f))*h;
                Log(basePoint,elbow,.009f,.006f);Log(elbow,end,.006f,.0014f);
                var sweep=Vector3.Cross(up,dir);
                for(int k=0;k<13;k++){
                    float t=Range(.06f,.99f);
                    var a=t<.47f?Vector3.Lerp(basePoint,elbow,t/.47f):Vector3.Lerp(elbow,end,(t-.47f)/.53f);
                    float scale=h*Range(.064f,.161f)*(1-.46f*f);
                    var b=a+scale*(dir*.63f+up*Range(-.48f,1.03f)+sweep*Range(-.94f,.99f));
                    var right=(sweep+up*Range(-.61f,.65f)).normalized*(.42f*scale);
                    Vector3 tilt=Vector3.Cross(b-a,right).normalized*(scale*.38f);
                    float tone=Range(.31f,.91f)*(.77f+.3f*f);
                    var tint=new Color(tone,tone*Range(.39f,.74f),.56f*tone);
                    var spray=batch[(j+k)%3==0?5:3];
                    spray.Quad(a-right,b-right,b+right,a+right,tint);
                    spray.Quad(a-tilt,b-tilt,b+tilt,a+tilt,tint);
                }
            }
            if(RunEvidence.Arg("-altGrid")=="1")
                Debug.Log(System.FormattableString.Invariant($"LARCH {seed} {foot.x:R} {foot.y:R} {foot.z:R} {h:R} {tip.x:R} {tip.y:R} {tip.z:R}"));
        }
        // Lightweight 3D autumn cliff tree for Echo Highway rock ledges (s >= 50).
        // Tapered bark trunk, leaning forked boughs, and multi-angle gold/crimson foliage sprays.
        public void CliffTree(Vector3 foot,Vector3 outwards,float h,int seed,bool crimson)
        {
            var random=new System.Random(seed);
            float Range(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());
            var up=Vector3.up;
            var side=Vector3.Cross(up,outwards).normalized;
            float bend=Range(-.14f,.16f);
            float reach=Range(.12f,.24f);
            var root=foot-up*.72f;
            var fork=foot+(up*.36f+outwards*reach+side*bend)*h;
            var lean=fork+(up*.35f+outwards*(reach*.75f)-side*bend*.35f)*h;
            var tip=lean+(up*.27f+side*Range(-.08f,.08f))*h;
            void Log(Vector3 a,Vector3 b,float size,float end)
            {
                var axis=(b-a).normalized;
                trunks.Tube(a-axis*.05f,b+axis*.03f,size*h,end*h,C(crimson?0x8F7E74:0xB4A194),6,true,.52f);
            }
            Log(root,fork,.031f,.020f);Log(fork,lean,.021f,.012f);Log(lean,tip,.013f,.003f);
            Flight?.LedgeTree(foot,h,crimson?2:1);
            samples?.Add((foot,h,crimson?2:1));
            int limbs=13;
            for(int j=0;j<limbs;j++){
                float f=(float)j/limbs;
                var basePoint=f<.5f?Vector3.Lerp(fork,lean,f/.5f):Vector3.Lerp(lean,tip,(f-.5f)/.5f);
                float angle=j*2.399f+Range(-.24f,.24f);
                var dir=outwards*Mathf.Cos(angle)+side*Mathf.Sin(angle);
                float len=Range(.28f,.50f)*(1-.62f*f);
                var elbow=basePoint+(dir*len*.46f+outwards*.08f+up*Range(-.06f,.14f))*h;
                var end=elbow+(dir*len*.54f+up*(.06f+.13f*f))*h;
                Log(basePoint,elbow,.009f,.0055f);Log(elbow,end,.0055f,.0016f);
                var sweep=Vector3.Cross(up,dir);
                for(int k=0;k<8;k++){
                    float t=Range(.12f,.98f);
                    var a=t<.48f?Vector3.Lerp(basePoint,elbow,t/.48f):Vector3.Lerp(elbow,end,(t-.48f)/.52f);
                    float scale=h*Range(.082f,.178f)*(1-.40f*f);
                    var b=a+scale*(dir*.64f+up*Range(-.42f,.98f)+sweep*Range(-.88f,.92f));
                    var right=(sweep+up*Range(-.55f,.58f)).normalized*(.46f*scale);
                    Vector3 tilt=Vector3.Cross(b-a,right).normalized*(scale*.42f);
                    float tone=Range(.44f,.96f)*(.78f+.28f*f);
                    var tint=crimson
                        ? new Color(tone*1.04f,tone*Range(.22f,.42f),tone*.20f)
                        : new Color(tone*1.02f,tone*Range(.52f,.78f),tone*.28f);
                    var spray=batch[(j+k)%3==0?5:3];
                    spray.Quad(a-right,b-right,b+right,a+right,tint);
                    spray.Quad(a-tilt,b-tilt,b+tilt,a+tilt,tint);
                }
            }
        }
        public void Underbrush(Vector3 foot,float h,float yaw,int plant,float light)
        {
            if(h<.085f)return;
            var g=batch[plant+7];
            float half=plant<2?.87f:.72f;
            int blades=plant==2?3:2;
            var p=foot-Vector3.up*(.046f*h);
            for(int i=0;i<blades;i++){
                float angle=yaw+i*Mathf.PI/blades;
                var axis=new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle));
                var side=axis*(half*h);
                var tip=p+h*(Vector3.up+Vector3.Cross(axis,Vector3.up)*.21f);
                var col=new Color(light,.95f*light,.87f*light);
                g.Quad(p-side,tip-side,tip+side,p+side,col);
                h*=.95f;
            }
        }
        public void Flush(string name,bool shadows=false)
        {
            batches?.Add((samples.Count,name));
            var node=Node(studio.Root,name);
            for(int i=0;i<batch.Length;i++){
                if(batch[i].Count<=0)continue;
                batch[i].Spawn(node,Species[i],LeafMaterial(i),shadows);
                batch[i]=new Geometry();
            }
            trunks.Spawn(node,"Roots",studio.bark,shadows);
            trunks=new Geometry();
        }
    }
}
