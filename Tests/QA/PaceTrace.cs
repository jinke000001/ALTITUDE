// Raw distance and expected crossing tick only. No Unity, profile or file persistence.
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Altitude;
static class PaceTrace {
    static void Require(bool valid,string problem){
        if(!valid)throw new InvalidDataException(problem);
    }
    static void Main(string[] traces){
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        string saved=null;
        int prior=0;
        foreach(string file in traces){
            using var input=new StreamReader(file);
            var tag=input.ReadLine().Split(' ');
            string name=tag[0];
            bool usePrior=tag[1]=="compare";
            int[] crossings=input.ReadLine().Split(' ').Select(int.Parse).ToArray();
            float[] distance=input.ReadToEnd().Split('\n',StringSplitOptions.RemoveEmptyEntries).Select(float.Parse).ToArray();
            int finish=distance.Length;
            var times=new PassTimes();
            times.Start(usePrior?prior:0,usePrior?saved:"");
            Require(times.Total==(usePrior?crossings.Length:0),name+" initial reference length");
            int marker=0;
            for(int tick=1;tick<=finish;tick++){
                float m=distance[tick-1];
                times.StepTo(m,tick);
                if(marker<crossings.Length&&tick==crossings[marker])marker++;
                Require(times.Count==marker,name+" marker index");
                bool visible=times.Delta(m,tick,out int delta);
                if(!usePrior)Require(!visible,name+" no valid reference");
                else if(marker>=2&&tick==crossings[marker-1]){
                    int before=BitConverter.ToInt32(Convert.FromBase64String(saved),4*(marker+2));
                    Require(visible&&delta==tick-before,name+" in-race delta");
                }
            }
            prior=finish;
            saved=times.Encode(finish);
            byte[] raw=Convert.FromBase64String(saved);
            Require(raw.Length==4*(crossings.Length+3)&&BitConverter.ToInt32(raw,4)==finish&&
                    BitConverter.ToInt32(raw,8)==crossings.Length,name+" record size");
            for(int i=0;i<crossings.Length;i++)
                Require(BitConverter.ToInt32(raw,12+4*i)==crossings[i],name+" crossing "+(i+1));
            // Replay the very same captured path on both sides of a one-step record.
            foreach(int shift in new[]{-1,0,1,120}){
                times.Start(finish,saved);
                for(int i=0;i<crossings.Length;i++){
                    int t=crossings[i]+shift;
                    float m=distance[crossings[i]-1];
                    times.StepTo(m,t);
                    bool shown=times.Delta(m,t,out int delta);
                    Require(i==0?!shown:shown&&delta==shift,name+" lead/lag "+shift);
                    Require(!times.Delta(m,t+181,out _),name+" stale delta");
                }
            }
            Console.WriteLine($"{name} ticks={finish} markers={marker} liveComparison={usePrior} OK");
        }
    }
}
