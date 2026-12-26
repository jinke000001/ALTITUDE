using UnityEngine;
using UnityEditor;
using UnityEngine.Splines;
using System.Collections.Generic;
using Altitude;
using RoadGenerator;
using RobProductions.OpenSplinePlacer.Runtime;
using System.Diagnostics;
using Debug=UnityEngine.Debug;
using Unity.Mathematics;

public static class Rails
{
    const int start=1212,end=1452,spacing=24;
    static MountainPath curve;
    static void Open()
    {
        var manual=new GameObject("Hand-placed outside auto group");
        var holder=new GameObject("Auto rails only");
        var container=holder.AddComponent<SplineContainer>();
        var s=new Spline();
        for(int m=start;m<=end;m+=spacing)s.Add(new BezierKnot((float3)curve.Point(m,4.93f,.6f)),TangentMode.AutoSmooth);
        container.Spline=s;
        var go=GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.transform.localScale=new Vector3(.11f,.38f,4);
        var asset=PrefabUtility.SaveAsPrefabAsset(go,"Assets/Marker.prefab");
        var placer=holder.AddComponent<OSPSplinePlacer>();
        var post=ScriptableObject.CreateInstance<OSPSplineObject>();
        post.spawningParams.baseSpawnReference=new OSPSplineObject.SplineObjectSpawnReference{prefabObject=asset};
        post.spawningParams.visualSplinePositions=new OSPSplineObject.SplineObjectVisualSplinePosition[0];
        post.placementParams.objectLengthZ=4;
        post.placementParams.possibleRotations=new OSPSplineObject.SplineObjectWeightedDiscreteRotation[0];
        var table=ScriptableObject.CreateInstance<OSPSplineObjectSet>();
        table.spawningParams.splineObjectContainers=new[]{new OSPSplineObjectSet.SplineObjectContainer{splineObject=post}};
        table.spawningParams.objectPadding=0;
        placer.splineObjectSet=table;
        var canary=new GameObject("Disposable test child").transform;
        canary.SetParent(holder.transform);
        for(int pass=1;pass<=2;pass++){
            var clock=Stopwatch.StartNew();
            placer.UserGenerateSplineObjects();clock.Stop();
            float biggest=0,mean=0;
            for(int i=1;i<holder.transform.childCount;i++){
                var a=holder.transform.GetChild(i-1);var b=holder.transform.GetChild(i);
                float gap=(a.position+2*a.forward-b.position+2*b.forward).magnitude;
                mean+=gap;
                biggest=Mathf.Max(biggest,gap);
            }
            float m=mean/Mathf.Max(1,holder.transform.childCount-1);
            Debug.Log($"BENCH OpenSplinePlacer {pass} spacing4m n={holder.transform.childCount} intactOutside={manual!=null} intactInside={canary!=null} endpointGapMax={biggest:F3} mean={m:F4} timeMs={clock.Elapsed.TotalMilliseconds:F3}");
            var point=container.Spline[3];point.Position+=new float3(2,1,0);container.Spline[3]=point;
        }
    }
    static void Road()
    {
        var node=new GameObject("Trial road");
        var road=node.AddComponent<Road>();
        road.RC_Curves=new List<RoadCurve>();
        for(int k=start;k<end;k+=spacing){
            road.AddCurve();
            var c=road.RC_Curves[road.RC_Curves.Count-1];
            var a=curve.Point(k);var b=curve.Point(k+spacing);
            c.SetControlPoint(0,a);c.SetControlPoint(3,b);
            c.SetControlPoint(1,a+curve.Rotation(k)*Vector3.forward*(spacing/3));
            c.SetControlPoint(2,b-curve.Rotation(k+spacing)*Vector3.forward*(spacing/3));
        }
        var tile=new Mesh();
        tile.vertices=new[]{new Vector3(-4.9f,0,-3.5f),new Vector3(-4.9f,0,3.5f),new Vector3(4.9f,0,3.5f),new Vector3(4.9f,0,-3.5f)};
        tile.triangles=new[]{0,1,2,0,2,3};tile.uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right};tile.RecalculateNormals();
        var sw=Stopwatch.StartNew();
        road.GetRoadPoints(60,out var p,out var q,false);
        var generated=RoadMesh.GetRoadMesh(tile,p,q);
        sw.Stop();
        float biggest=0;int duplicates=0,collapsed=0,invalid=0;
        var v=generated.vertices;var tri=generated.triangles;
        for(int i=1;i<p.Length;i++){
            if((p[i]-p[i-1]).sqrMagnitude<.0001f)duplicates++;
            biggest=Mathf.Max(biggest,(v[4*i-3]-v[4*i]).magnitude);
            biggest=Mathf.Max(biggest,(v[4*i-2]-v[4*i+3]).magnitude);
        }
        foreach(var pt in v)if(!float.IsFinite(pt.sqrMagnitude))invalid++;
        for(int j=0;j<tri.Length;j+=3){
            var a=v[tri[j]];var b=v[tri[j+1]];var c=v[tri[j+2]];
            if(Vector3.Cross(b-a,c-a).sqrMagnitude<1e-8f)collapsed++;
        }
        Debug.Log($"BENCH procedural-roads tile7m n={p.Length} verts={generated.vertexCount} repeated={duplicates} invalid={invalid} zeroArea={collapsed} endMismatch={biggest:F3} timeMs={sw.Elapsed.TotalMilliseconds:F3}");
    }
    static void Ours()
    {
        var sw=Stopwatch.StartNew();
        var road=new Geometry();
        road.Ribbon(curve,start,end,-4.98f,4.98f,0,0,Color.white,.8f);
        var rail=new Geometry();
        rail.Ribbon(curve,start,end,4.93f,5.02f,.43f,.68f,Color.white,.8f);
        for(int m=start;m<end;m+=4)rail.Box(curve.Point(m,4.93f,.34f),new Vector3(.126f,.85f,.145f),Color.white,curve.Rotation(m));
        var top=road.Mesh("Surface");var barrier=rail.Mesh("Barrier");
        sw.Stop();
        var tri=top.triangles;int seams=0;
        for(int i=0;i+7<tri.Length;i+=6)if(tri[i+1]!=tri[i+6])seams++;
        Debug.Log($"BENCH Altitude Ribbon verts={top.vertexCount}+{barrier.vertexCount} disconnectedEdges={seams} batches=2 timeMs={sw.Elapsed.TotalMilliseconds:F3}");
    }
    public static void Measure()
    {
        curve=new MountainPath();
        foreach(System.Action work in new System.Action[]{Ours,Open,Road}){
            try{work();}catch(System.Exception ex){Debug.LogError("BENCH "+work.Method.Name+" "+ex);}
        }
    }
}
