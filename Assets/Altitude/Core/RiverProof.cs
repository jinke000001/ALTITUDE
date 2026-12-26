using System.IO;

namespace Altitude
{
    // Save the exact indexed mesh submitted by the daylight world. Ordinary
    // play and performance-only runs neither visit the file nor build a copy.
    static class RiverProof
    {
        static readonly bool record=RunEvidence.Arg("-altGrid")=="1"&&RunEvidence.Arg("-altRun")=="river";
        static readonly string folder=RunEvidence.Arg("-altOut");
        static readonly bool shore=RunEvidence.Arg("-altGrid")=="1"&&RunEvidence.Arg("-altShore")=="1"
            &&!string.IsNullOrEmpty(folder)&&!string.IsNullOrEmpty(RunEvidence.Arg("-altRun"));
        // The river proof is a stable contract for collision audits. Keep the
        // larger, optional scenery sample in its own file, in draw order.
        public static bool Survey(Studio scene)=>shore&&!scene.Night;
        public static void Shore(Studio scene,Geometry mesh,int kind)
        {
            if(!Survey(scene))return;
            string path=Path.Combine(folder,"shore.bin");
            using var w=new BinaryWriter(new FileStream(path,kind==1?FileMode.CreateNew:FileMode.Append,FileAccess.Write,FileShare.Read,1<<16));
            if(kind==1)w.Write(new byte[]{90,72,83,49}); // ZHS1
            mesh.WriteTriangles(w,kind);
        }
        // Keep lamps separate from plaster. A lit or unlit window must never
        // move a cottage, orchard or road cutting in the other lighting state.
        public static void Village(Studio scene,Geometry walls,Geometry trim,Geometry lit)
        {
            if(!shore)return;
            string path=Path.Combine(folder,scene.Night?"town-night.bin":"town-day.bin");
            using var w=new BinaryWriter(new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.Read,1<<16));
            w.Write(new byte[]{90,72,86,49});
            walls.WriteTriangles(w,1);
            trim.WriteTriangles(w,2);
            lit.WriteTriangles(w,3);
        }
        public static void EndSlope(Studio scene,Geometry earth,Geometry rocks)
        {
            if(!Survey(scene)||RunEvidence.Arg("-altPaving")!="1")return;
            using var w=new BinaryWriter(new FileStream(Path.Combine(folder,"pass-mouth.bin"),FileMode.CreateNew));
            earth.WriteTriangles(w,1);
            rocks.WriteTriangles(w,2);
        }
        public static void Transition(Studio scene,Geometry mesh)
        {
            if(!Survey(scene)||RunEvidence.Arg("-altPaving")!="1")return;
            using var w=new BinaryWriter(new FileStream(Path.Combine(folder,"pass-mouth.bin"),FileMode.Append));
            mesh.WriteTriangles(w,3);
        }
        public static void Cut(Studio scene,int station,Geometry face,Geometry shoulder)
        {
            if(!Survey(scene)||RunEvidence.Arg("-altPaving")!="1")return;
            string path=Path.Combine(folder,"cuttings.bin");
            using var w=new BinaryWriter(new FileStream(path,station==-75?FileMode.CreateNew:FileMode.Append,FileAccess.Write,FileShare.Read));
            face.WriteTriangles(w,station);
            shoulder.WriteTriangles(w,station);
        }
        public static void Card(float station,EastSigns.Sign turn,UnityEngine.Vector3 origin,UnityEngine.Vector3 across,UnityEngine.Vector3 up,float lateral)
        {
            if(string.IsNullOrEmpty(folder))return;
            using var w=new BinaryWriter(new FileStream(Path.Combine(folder,"board.bin"),FileMode.Append,FileAccess.Write,FileShare.Read));
            w.Write(station);w.Write(turn.Start-EastRoute.Offset);w.Write(turn.Direction);w.Write(turn.Kph);w.Write(lateral);
            void V(UnityEngine.Vector3 p){w.Write(p.x);w.Write(p.y);w.Write(p.z);}
            V(origin);V(across);V(up);
        }
        public static void Approach(Studio scene,int station,Geometry slab)
        {
            if(!shore||station<1680)return;
            string path=Path.Combine(folder,scene.Night?"approach-night.bin":"approach-day.bin");
            using var w=new BinaryWriter(new FileStream(path,station==1680?FileMode.CreateNew:FileMode.Append,FileAccess.Write,FileShare.Read));
            slab.WriteTriangles(w,station);
        }
        public static void Pavement(string output,System.Collections.Generic.List<Geometry> strips,FlightSurface flight,bool pass=false)
        {
            string path=Path.Combine(output,pass?"flight-pass.bin":"flight-road.bin");
            using var w=new BinaryWriter(new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.Read,1<<16));
            var offset=new float[]{-4.979f,-4.9f,-4.75f,-4.5f,-4.3f,-4,-3.8f,-3.6f,-3,-2,-1,0,
                1,2,3,3.6f,3.8f,4,4.3f,4.5f,4.75f,4.9f,4.979f};
            w.Write(new byte[]{90,72,82,49}); // ZHR1
            w.Write(strips.Count);
            w.Write(offset.Length);
            foreach(float x in offset)w.Write(x);
            foreach(var slab in strips){
                int index=0;
                UnityEngine.Vector3 outer=default;
                slab.Triangles((a,b,c)=>{
                    // Each pair is ABC, ACD for one 0.8 or 2 metre strip.
                    if(index++%2==0){outer=b;return;}
                    for(int j=0;j<4;j++){
                        float u=j*.25f;
                        foreach(float lateral in offset){
                            float v=(lateral+4.98f)/9.96f;
                            var p=v<=u ? a+(outer-a)*(u-v)+(b-a)*v : a+(b-a)*u+(c-a)*(v-u);
                            w.Write(p.x);w.Write(p.y);w.Write(p.z);w.Write(flight.Height(p.x,p.z));
                        }
                    }
                });
                if(index!=(pass?slab.Count-2:400))throw new InvalidDataException("Pavement triangle count "+index);
            }
        }
        public static void Save(Studio studio,Geometry mesh,int kind)
        {
            if(studio.Night||!record||string.IsNullOrEmpty(folder))return;
            string path=Path.Combine(folder,"river-triangles.bin");
            using var file=new FileStream(path,kind==1?FileMode.CreateNew:FileMode.Append,FileAccess.Write,FileShare.Read,1<<16);
            using var w=new BinaryWriter(file);
            if(kind==1)w.Write(new byte[]{90,72,89,49}); // ZHY1
            mesh.WriteTriangles(w,kind);
        }
    }
}
