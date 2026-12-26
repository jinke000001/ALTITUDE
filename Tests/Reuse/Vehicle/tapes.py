"""Produce literal, run-length encoded key states. No runtime or route-aware driver in the Unity project."""
import os, sys, subprocess, csv, hashlib
from itertools import groupby
from pathlib import Path
sys.dont_write_bytecode=True
here=Path(__file__).resolve().parent
keys=here.parents[1]/'Driving/Keys'
sys.path.insert(0,str(keys))
from variants import ROOT, ROUTE, DOT, select
work=ROOT/'.work/Reuse/Vehicle/inputs'
work.mkdir(exist_ok=True,parents=True)
dest=here/'Inputs'
dest.mkdir(exist_ok=True)
def compress(source,label,which=3):
    target=dest/(label+'.csv')
    with source.open() as f:
        rows=[r for r in csv.DictReader(f) if int(r['run'])==which]
    assert len(rows)>1000
    pulses=[]
    for i,row in enumerate(rows):
        assert i==int(row['tick']) and row['digital']=='1' and row['resets']=='0'
        pulses.append(tuple(int(row[k]) for k in ('steer','throttle','brake')))
    packed=[','.join(str(x) for x in (len(list(span)),*command)) for command,span in groupby(pulses)]
    assert all(int(pulse.split(',')[0])>=12 for pulse in packed[:-1])
    content='ticks,turn,gas,brake\n'+'\n'.join(packed)+'\n'
    if target.exists():assert target.read_text()==content
    else:target.write_text(content)
    print(label,len(rows),'ticks',len(packed),'pulses','finish',rows[-1]['s_m'],'m',hashlib.sha256(content.encode()).hexdigest())
for label,variant in [('A','current'),('B','r24')]:
    root=work/variant
    root.mkdir(exist_ok=True)
    (root/'Car.cs').write_text(select(variant))
    (root/'Route.cs').write_bytes(ROUTE.read_bytes())
    source=(keys/'KeyBench.cs').read_text()
    source=source.replace('        car.Reset();\n        if(!car.Progressive)', '        car.Reset(1190);\n        if(!car.Progressive)')
    source=source[:source.index('    static int Main(')]+'''    static int Main(string[] args)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        using var tape=new StreamWriter(args[0]);
        tape.WriteLine("run,tick,source,steer,throttle,brake,pitch,applied,s_m,offset_m,speed_mps,impact,digital,resets,clear");
        var lap=Drive(Style.Brake,16,12,.62,.65,0,0,tape,null,3);
        Console.WriteLine(lap.Csv());
        return lap.Finish?0:1;
    }
}
#endif
'''
    assert source.count('car.Reset(1190)')==1
    (root/'Driver.cs').write_text(source)
    project=root/'Input.csproj'
    project.write_text('''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>
    <OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework>
    <LangVersion>9</LangVersion><UseAppHost>false</UseAppHost><DefineConstants>KEY_BENCH</DefineConstants>
    <RestoreSources>$(MSBuildThisFileDirectory)</RestoreSources>
    </PropertyGroup></Project>''')
    out=root/'pair.csv'
    subprocess.run([DOT,'run','--project',str(project),'-c','Release','--',str(out)],check=True)
    compress(out,'pair'+label)
    compress(ROOT/'.work/Driving/keys/release'/variant/'axes.csv','route'+label)
