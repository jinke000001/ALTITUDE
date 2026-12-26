using System;
using System.Linq;
using System.IO;
using Altitude;

static class Groves
{
    static void Main(string[] args)
    {
        int tileCount=63;
        int[][] rows=File.ReadLines(args[0]).Where(l=>l.StartsWith("Grove "))
            .Take(tileCount).Select(l=>l.Split(' ').Skip(1).Select(int.Parse).ToArray()).ToArray();
        if(rows.Length!=tileCount)throw new InvalidDataException("Missing reference observations");
        int[] sizes=rows.Select((r,i)=>r[2]-(i==0?0:rows[i-1][2])).ToArray();
        var reference=new Random(924);
        var expected=sizes.Select(n=>Enumerable.Range(0,n).Select(_=>-2+4*(float)reference.NextDouble()).ToArray()).ToArray();
        int checks=0;
        var stream=new GroveStream();
        void Verify(int i,int delta)
        {
            var r=rows[i];
            stream.Begin(r[0],r[1]);
            for(int j=0;j<sizes[i]+delta;j++){
                float v=stream.Range(-2,2);
                if(v< -2||v>2||j<sizes[i]&&v!=expected[i][j])
                    throw new Exception($"displaced {i}/{j}");
                checks++;
            }
        }
        foreach(int delta in new[]{0,3000,-6000}){
            for(int i=0;i<tileCount;i++)Verify(i,i%7==0||sizes[i]==0?delta:0);
        }
        for(int i=tileCount-1;i>=0;--i)Verify(i,0);
        var saved=new float[10];
        for(int i=0;i<tileCount;i++){
            for(int pass=0;pass<2;pass++){
                Verify(i,0);
                for(int j=0;j<saved.Length;j++){
                    float f=stream.Range(0,1);
                    if(pass==0)saved[j]=f;
                    else if(saved[j]!=f)throw new InvalidDataException("non-repeatable overflow");
                }
            }
        }
        Console.WriteLine($"PASS tiles={tileCount}, draws={checks}, original={sizes.Sum()}, disabled/extended and reverse order, deterministic overflow");
    }
}
