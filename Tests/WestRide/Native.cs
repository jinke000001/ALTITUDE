using UnityEngine;
using Altitude;
using System;
using System.IO;
using System.Collections.Generic;
using static UnityEngine.Mathf;
using static System.Console;

partial class Probe
{
#if LIVE_FORK
    static Dictionary<int,Geometry> native;
    static Geometry Native(int kind)
    {
        if(native==null){
            native=new Dictionary<int,Geometry>();
            string folder=Environment.GetEnvironmentVariable("WEST_TRIANGLES")??
                throw new ArgumentException("Set WEST_TRIANGLES to the independent Mac Player survey.");
            using var bin=new BinaryReader(File.OpenRead(Path.Combine(folder,"west-triangles.bin")));
            Require(bin.ReadInt32()==0x57535431,"west mesh header");
            string route=bin.ReadString();
            Require(route=="west"||route=="bike","west command");
            int n=0;
            using var totals=CSV("captured","kind,batch,vertices,triangles");
            while(true){
                int id=bin.ReadInt32();
                if(id==0)break;
                Require(id>0&&id<10,"west section");
                string name=bin.ReadString();
                int v=bin.ReadInt32(),t=bin.ReadInt32();
                Require(v>0&&v<5000000&&t%3==0&&t>0&&t<15000000,"index bounds");
                totals.WriteLine($"{id},{name},{v},{t/3}");
                if(!native.TryGetValue(id,out var g))native[id]=g=new Geometry();
                var offset=g.Count;
                for(int j=0;j<v;j++){
                    var p=new Vector3(bin.ReadSingle(),bin.ReadSingle(),bin.ReadSingle());
                    Require(float.IsFinite(p.sqrMagnitude),"non-finite vertex");
                    g.V(p,Color.white);
                }
                int Index(){
                    var index=bin.ReadInt32();Require(index>=0&&index<v,"bad triangle");return index+offset;
                }
                for(int j=0;j<t;j+=3)g.T(Index(),Index(),Index());
                n+=t/3;
            }
            Require(bin.BaseStream.Position==bin.BaseStream.Length,"extra bytes");
            WriteLine($"Player survey {route} {n} triangles. Live braces, stone and tree roots.");
            var gate=new Cover();gate.Add(native[4]);
            WestRide sign=route=="west"?PathLong:Short;
            var blocked=route=="west"?Short:PathLong;
            int columns=0;
            for(int k=100;k<=520;k++){
                float s=k*.1f;
                for(int j=-11;j<=11;j++){
                    Vector3 on=sign.Point(s,j*.22f),off=blocked.Point(s,j*.12f);
                    Require(gate.Top(on)<on.y,"gate on active path");
                    if(gate.Top(off)>off.y+.25f)columns++;
                }
            }
            Require(columns>0,"missing entrance marker");
            WriteLine($"Gate only on other line ({columns} intersections)");
        }
        return native[kind];
    }
    static void Creek()
    {
        var deck=new Cover();var supports=new Cover();var stream=new Cover();
        deck.Add(Native(7));supports.Add(Native(5));stream.Add(Native(6));
        int cells=0,submerged=0,raised=0,seams=0,unsupported=0;
        float top=-1e5f,edge=-1e5f;
        for(int i=0;i<3300;i++){
            float s=WestRide.Creek+19+.02f*i;
            for(int col=-7;col<=7;col++){
                var p=PathLong.Point(s,PathLong.WoodLine(s)+col*.2f);
                var y=deck.Top(p);
                if(y<=0)seams++;
                float wet=stream.Top(p)-p.y;
                if(wet>-.48f)submerged++;
                float high=supports.Top(p)-p.y;
                if(high>.038f)raised++;
                top=Max(top,wet);edge=Max(edge,high);cells++;
            }
        }
        WriteLine($"Creek {cells} samples, wet planks {submerged}, closest {-top:F3}m, visible hardware above {raised} peak {edge:F3}m, narrow board gaps {seams}.");
        for(int i=0;i<226;i+=12){
            float s=WestRide.Creek+19+66f*i/226;
            foreach(int side in new[]{-1,1}){
                var p=PathLong.Point(s,PathLong.WoodLine(s)+side*.98f);
                if(supports.Top(p)<p.y-.17f)unsupported++;
            }
        }
        Require(submerged==0&&raised==0&&unsupported==0,"deck clearance");
    }
#endif
}
