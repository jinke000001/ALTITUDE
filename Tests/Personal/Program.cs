using System;
using System.IO;
using System.Globalization;
using Altitude;

static class Program
{
    static int checks;
    static void Verify(bool success,string label)
    {
        if(!success)throw new InvalidOperationException(label);
        checks++;
    }
    static void Fixture(string path)
    {
        var watch=new PassTimes();
        int score=0,expected=0,hits=0,checkedDelta=0;
        var text=File.ReadAllLines(path);
        void Record(int shift,bool compare){
            watch.Start(shift!=0?score:0,shift!=0?watch.Encode(score):"");
            score=0;expected=hits=0;
            if(compare)Verify(watch.Total>0,"load times");
            for(int i=1;i<text.Length;i++){
                var sample=text[i].Split(',');
                if(sample[0]!="1")break;
                float x=float.Parse(sample[8],CultureInfo.InvariantCulture);
                var impact=float.Parse(sample[11],CultureInfo.InvariantCulture);
                if(impact>.04f)hits++;
                score=1+int.Parse(sample[1])+shift+hits*120;
                watch.StepTo(x,score);
                expected=Math.Max(expected,(int)(x/PassTimes.Step));
                if(compare&&watch.Delta(x,score,out int d)){
                    Verify(d==shift,"different time gap");
                    checkedDelta++;
                }
            }
            Verify(expected==watch.Count,"lost crossing");
        }
        Record(0,false);
        int first=score;
        var save=watch.Encode(first);
        Record(120,true);
        Verify(checkedDelta>720,"delta updates");
        Console.WriteLine($"{Path.GetDirectoryName(path)} score={first} marks={expected} sample_checks={checkedDelta} bytes={save.Length}");
        foreach(var invalid in new[]{null,"","0",save.Substring(0,save.Length-4),new string('x',50000),"AAAA"+save.Substring(4)}){
            watch.Start(first,invalid);
            Verify(watch.Total==0,"wrongly accepted damaged data");
        }
        watch.Start(first+1,save);
        Verify(watch.Total==0,"accepted a mismatched time");
        watch.Start(first,save);
        watch.StepTo(55,42);
        Verify(watch.Encode(first)=="","seeked run should not save");
    }
    static void Main(string[] args){
        var a=new PassTimes();
        a.Start(0,"");
        a.StepTo(9.999f,10);a.StepTo(10,11);a.StepTo(20,22);a.StepTo(30,33);
        a.StepTo(12,40);a.StepTo(26,50);a.StepTo(31,68);
        Verify(a.Count==3,"rewind");
        a.Start(70,a.Encode(70));
        Verify(a.Total==3,"rewind load");
        a.StepTo(11,11);a.StepTo(20,21);
        Verify(a.Delta(20,21,out int d)&&d== -1,"faster");
        a.StepTo(30,153);
        Verify(a.Delta(30,153,out d)&&d==120,"penalty");
        Verify(!a.Delta(24,154,out _),"behind latest checkpoint");
        Verify(!a.Delta(34,500,out _),"stopped too long");
        for(int n=1;n<=500;n++){
            a.Start(0,null);
            int tick=0;
            for(int j=1;j<=n;j++){
                tick+=j%3==0?225:120;
                a.StepTo(j*10,tick);
                a.StepTo(j*10-5,tick+1);
            }
            int finish=tick+15;
            a.Start(finish,a.Encode(finish));
            Verify(a.Total==(n==1?0:n),"round-trip");
            a.StepTo(float.PositiveInfinity,1);
            a.StepTo(float.NaN,2);
            a.StepTo(-5,3);
            Verify(a.Count==0,"invalid input");
        }
        foreach(var path in args)Fixture(path);
        Console.WriteLine($"Passed {checks} personal pace checks");
    }
}
