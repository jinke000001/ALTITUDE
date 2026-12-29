using System;
using System.IO;
using System.Globalization;
using System.Collections.Generic;
using UnityEngine;
namespace Altitude
{
    // Local opt-in 120 Hz input replay. No access from the network or the ordinary player UI.
    public sealed class InputTape
    {
        struct Entry
        {
            public Axes axes;
            public int resets,sector;
            public float applied,metres,offset,speed,hit;
        }
        readonly List<Entry> inputs=new List<Entry>(12000);
        readonly RunEvidence report;
        readonly int playRun;
        int first=-1,largest;
        float ds,dx,dv,da;
        public int Count=>inputs.Count;
        public static InputTape Read(RunEvidence run)
        {
            var file=RunEvidence.Arg("-altReplay");
            return string.IsNullOrEmpty(file)?null:new InputTape(run,file);
        }
        InputTape(RunEvidence run,string file)
        {
            int sport=run.Command switch {
                "rally" or "east"=>0,"ski" or "north"=>1,"bike" or "west"=>2,
                "plane" or "river"=>3,"wing" or "ridge"=>4,"lab"=>6,_=>-1
            };
            if(!run.Auto||sport<0)throw new ArgumentException("Replay requires a race or practice stage");
            if(!Path.IsPathRooted(file)||Path.GetFileName(file)!="axes.csv"||new FileInfo(file).Length>90000000)
                throw new ArgumentException("Expected an absolute path to a local axes.csv");
            report=run; playRun=int.Parse(RunEvidence.Arg("-altReplayRun","1"),CultureInfo.InvariantCulture);
            run.Event("replay-open",$"bytes={new FileInfo(file).Length} selector={playRun}");
            var before=System.Diagnostics.Stopwatch.StartNew();
            int sweeps=GC.CollectionCount(0);
            long cost=0;
            string prefix=playRun.ToString(CultureInfo.InvariantCulture)+",";
            var bytes=File.ReadAllBytes(file);
            double disk=before.Elapsed.TotalMilliseconds;
            string document=System.Text.Encoding.UTF8.GetString(bytes);
            double decode=before.Elapsed.TotalMilliseconds-disk;
            using(var input=new StringReader(document)){
                string header=input.ReadLine();
                header=header?.TrimStart('\ufeff');
                if(header==null||!header.StartsWith("run,tick,source,steer,throttle,brake,pitch,applied,s_m,offset_m,speed_mps,impact",StringComparison.Ordinal))
                    throw new InvalidDataException("Not an input trace");
                int trick=Array.IndexOf(header.Split(','),"trick");
                string line;
                while((line=input.ReadLine())!=null){
                    if(!line.StartsWith(prefix,StringComparison.Ordinal))continue;
                    long entry=System.Diagnostics.Stopwatch.GetTimestamp();
                    var row=line.Split(',');
                    if(row.Length<12)throw new InvalidDataException("Truncated input sample");
                    if(int.Parse(row[0],CultureInfo.InvariantCulture)!=playRun)continue;
                    int n=int.Parse(row[1],CultureInfo.InvariantCulture);
                    if(n!=inputs.Count)throw new InvalidDataException("Non-monotone input trace at "+n);
                    float Get(int index){
                        float f=float.Parse(row[index],CultureInfo.InvariantCulture);
                        if(float.IsNaN(f)||float.IsInfinity(f))throw new InvalidDataException("Not finite");
                        return f;
                    }
                    if(row.Length>=16){
                        if(int.Parse(row[15],CultureInfo.InvariantCulture)!=sport)
                            throw new InvalidDataException("Trace sport does not match selected stage");
                    }else if(sport!=0&&sport!=6)throw new InvalidDataException("Missing sport");
                    var a=new Axes{Turn=Get(3),Gas=Get(4),Brake=Get(5),Pitch=Get(6),
                        Keys=row.Length>=13?row[12]=="1":row[2]=="keys"||run.Command=="lab"&&row[2]=="pilot"};
                    if(trick>=0){
                        if(trick>=row.Length||(row[trick]!="1"&&row[trick]!="0"))
                            throw new InvalidDataException("Invalid trick input at "+n);
                        a.Trick=row[trick]=="1";
                    }
                    var e=new Entry{axes=a,applied=Get(7),metres=Get(8),offset=Get(9),speed=Get(10),hit=Get(11)};
                    if(row.Length>=14)e.resets=int.Parse(row[13],CultureInfo.InvariantCulture);
                    if(row.Length>=15){a.Clear=row[14]=="1";e.axes=a;}
                    e.sector=row.Length>=18?int.Parse(row[17],CultureInfo.InvariantCulture):-1;
                    if(e.resets<0||e.resets>2000||n>0&&e.resets<inputs[n-1].resets)throw new InvalidDataException("Bad reset count");
                    inputs.Add(e);cost+=System.Diagnostics.Stopwatch.GetTimestamp()-entry;
                }
            }
            run.Event("replay-perf",$"totalMS={before.Elapsed.TotalMilliseconds:F3} readMS={disk:F3} decodeMS={decode:F3} parseMS={cost*1000.0/System.Diagnostics.Stopwatch.Frequency:F3} collections={GC.CollectionCount(0)-sweeps}");
            if(inputs.Count==0)throw new InvalidDataException("No rows for run "+playRun);
            run.Event("replay", $"read {Count} steps from run {playRun}");
        }
        public Axes Next(int tick,out int resets)
        {
            resets=inputs[tick].resets;
            return inputs[tick].axes;
        }
        public void Verify(int tick,RallyCar car)=>
            Verify(tick,car.AppliedSteer,car.S,car.Offset,car.Speed,car.Impact,inputs[tick].resets,inputs[tick].sector);
        // Compare the values at the sampling boundary, before an impact or
        // failed flight can send a rider back to the previous safe position.
        public void Verify(int tick,float applied,float metres,float offset,float speed,float hit,int returns,int sector)
        {
            if(tick==0){first=-1;largest=0;ds=dx=dv=da=0;}
            Entry e=inputs[tick];
            ds=Mathf.Max(ds,Mathf.Abs(metres-e.metres));dx=Mathf.Max(dx,Mathf.Abs(offset-e.offset));
            dv=Mathf.Max(dv,Mathf.Abs(speed-e.speed));da=Mathf.Max(da,Mathf.Abs(applied-e.applied));
            largest=Math.Max(largest,tick+1);
            if(first<0&&(!(ds<=.0005f&&dx<=.0005f&&dv<=.0005f&&da<=.0001f&&Mathf.Abs(hit-e.hit)<=.0001f)
                ||e.resets!=returns||e.sector>=0&&e.sector!=sector))first=tick;
        }
        public void End(int samples)
        {
            bool pass=samples==Count&&largest==Count&&first<0;
            string s=$"same={pass} steps={samples}/{Count} first={first} max_s={ds:R} max_x={dx:R} max_v={dv:R} max_axis={da:R}";
            report.Event("replay-check",s);Debug.Log("ALTITUDE REPLAY "+s);
        }
    }
}
