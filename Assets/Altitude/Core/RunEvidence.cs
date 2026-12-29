using System;
using System.IO;
using System.Text;
using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Altitude
{
    // Deliberately opt in. Normal launches never record controls, QR payloads or a local network address.
    public sealed class RunEvidence : IDisposable
    {
        public static string Arg(string key,string fallback="")
        {
            string[] args=Environment.GetCommandLineArgs();
            int i=Array.IndexOf(args,key);
            return i>=0 && i+1<args.Length?args[i+1]:fallback;
        }
        public readonly string Folder,Command=Arg("-altRun"),Quality=Arg("-altQuality","native");
        public readonly int Loops;
        public bool Auto => !string.IsNullOrEmpty(Command);
        public readonly bool StudioRun;
        public int Run=1;
        internal InputTape Replay;
        readonly StreamWriter frames,events,inputs;
        StreamWriter flight;
        readonly bool recordSteps;
        int w,h;
        double last;
        readonly CultureInfo culture=CultureInfo.InvariantCulture;
        public RunEvidence()
        {
            int.TryParse(Arg("-altLoops","1"),out var count);Loops=Mathf.Clamp(count,1,400);
            StudioRun=Application.isBatchMode&&Auto&&Arg("-altOffscreen")=="1";
            Folder=Arg("-altOut");
            if(string.IsNullOrEmpty(Folder))return;
            Directory.CreateDirectory(Folder);
            if(File.Exists(Path.Combine(Folder,"frames.csv"))||File.Exists(Path.Combine(Folder,"logic.csv"))) {
                Folder=Path.Combine(Folder,DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff"));
                Directory.CreateDirectory(Folder);
            }
            StreamWriter New(string file)=>new StreamWriter(new FileStream(Path.Combine(Folder,file),FileMode.CreateNew,FileAccess.Write,FileShare.Read,1<<16),new UTF8Encoding(false),1<<16);
            frames=New(StudioRun?"logic.csv":"frames.csv");
            frames.WriteLine("frame,unix_ms,realtime_s,dt_ms,sport,distance_m,speed_mps,run,input,phase,output_w,output_h,internal_w,internal_h");
            events=New("events.tsv");events.AutoFlush=true;
            events.WriteLine("unix_ms\tframe\trun\ttype\tvalue");
            recordSteps=Arg("-altRecord")=="1";
            if(recordSteps){
                inputs=New("axes.csv");
                inputs.WriteLine("run,tick,source,steer,throttle,brake,pitch,applied,s_m,offset_m,speed_mps,impact,digital,resets,clear,sport,frame,sector,trick");
            }
            Event("build",Application.version+" / Unity "+Application.unityVersion+" / "+SystemInfo.operatingSystem+" / "+SystemInfo.graphicsDeviceName+" / "+SystemInfo.graphicsDeviceType+" / "+Quality+" / "+Screen.width+"x"+Screen.height+" / "+Screen.currentResolution+" / "+Screen.fullScreenMode);
        }
        public void Size(int x,int y){w=x;h=y;}
        public static double Unix => (DateTime.UtcNow.Ticks-621355968000000000L)*.0001;
        public void Event(string type,string value)
        {
            events?.WriteLine(string.Format(culture,"{0:F3}\t{1}\t{2}\t{3}\t{4}",Unix,Time.frameCount,Run,type,value));
        }
        public void Frame(int sport,float distance,float speed,string source,string phase)
        {
            if(frames==null)return;
            double now=Time.realtimeSinceStartupAsDouble;
            frames.WriteLine(string.Format(culture,"{0},{1:F3},{2:F6},{3:F3},{4},{5:F3},{6:F3},{7},{8},{9},{10},{11},{12},{13}",
                Time.frameCount,Unix,now,last>0?(now-last)*1000:0,sport,distance,speed,Run,source,phase,Screen.width,Screen.height,w>0?w.ToString():"",h>0?h.ToString():""));
            last=now;
            if(Time.frameCount%120==0)frames.Flush();
        }
        public void Sample(int tick,string source,Axes axes,RallyCar c,int resets,int sport,int sector)=>Sample(tick,source,axes,resets,c.AppliedSteer,c.S,c.Offset,c.Speed,c.Impact,sport,sector);
        public void Sample(int tick,string source,Axes axes,int resets,float applied,float distance,float offset,float speed,float hit,int sport,int sector)
        {
            Replay?.Verify(tick,applied,distance,offset,speed,hit,resets,sector);
            if(!recordSteps)return;
            inputs.WriteLine(string.Format(culture,"{0},{1},{2},{3:R},{4:R},{5:R},{6:R},{7:R},{8:R},{9:R},{10:R},{11:R},{12},{13},{14},{15},{16},{17},{18}",
                Run,tick,source,axes.Turn,axes.Gas,axes.Brake,axes.Pitch,applied,distance,offset,speed,hit,axes.Keys?1:0,resets,axes.Clear?1:0,sport,Time.frameCount,sector,axes.Trick?1:0));
        }
        public void Flight(int tick,int sport,Vector3 p,Vector3 v,float bank,float clearance,int next,int flags)
        {
            if(!recordSteps)return;
            if(flight==null){
                flight=new StreamWriter(new FileStream(Path.Combine(Folder,"fly.csv"),FileMode.CreateNew,FileAccess.Write,FileShare.Read,1<<16),new UTF8Encoding(false),1<<16);
                flight.WriteLine("run,tick,sport,x,y,z,vx,vy,vz,bank,clearance,next,flags");
            }
            flight.WriteLine(string.Format(culture,"{0},{1},{2},{3:R},{4:R},{5:R},{6:R},{7:R},{8:R},{9:R},{10:R},{11},{12}",
                Run,tick,sport,p.x,p.y,p.z,v.x,v.y,v.z,bank,clearance,next,flags));
        }
        public void Checkpoint()
        {
            inputs?.Flush();flight?.Flush();
            frames?.Flush();
        }
        public void Dispose()
        {
            frames?.Dispose();events?.Dispose();inputs?.Dispose();flight?.Dispose();
        }
    }

    public struct Axes
    {
        public float Turn, Gas, Brake, Pitch;
        public bool Keys,Clear,Trick;
    }
}
