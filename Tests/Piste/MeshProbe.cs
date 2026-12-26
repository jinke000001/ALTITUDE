// Offline in-memory mesh sink. No hardware, rendering, engine or shader.
using UnityEngine;
namespace UnityEngine.Rendering { public enum ShadowCastingMode {Off,On} }
namespace UnityEngine {
    public struct Bounds { public Bounds(Vector3 p,Vector3 scale){} }
    public struct Vector2 { public Vector2(float a,float b){} }
    public struct Color32 { public Color32(byte r,byte g,byte b,byte a){} }
    public struct Color { public Color(float r,float g,float b,float a){} }
    public class Material { public void SetColor(string key,Color color){} }
    public sealed partial class Transform { public readonly GameObject gameObject=new(); }
    public class Camera { public Transform transform=new(); }
    public class Mesh {
        public string name;
        public void MarkDynamic(){}
        public static int live,uploads;
        public Vector3[] vertices {
            set {
                if(name=="Thrown powder"){
                    uploads++;live=0;
                    for(int k=0;k<value.Length;k+=4){
                        float size=(value[k]-value[k+2]).sqrMagnitude;
                        if(!float.IsFinite(size)) throw new System.Exception("Nonfinite particles");
                        if(size>1e-8f) live++;
                    }
                }
            }
        }
        public Bounds bounds;
        public Vector2[] uv;
        public Color32[] colors32;
        public int[] triangles;
    }
    public class GameObject { public T AddComponent<T>() where T:new()=>new T(); }
    public class MeshFilter { public Mesh sharedMesh; }
    public class MeshRenderer {public Material sharedMaterial; public Rendering.ShadowCastingMode shadowCastingMode;}
}
namespace Altitude {
    public class Geometry { public static Transform Node(Transform root,string label)=>new(root); }
}
