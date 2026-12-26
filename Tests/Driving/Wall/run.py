"""Build a local, offline probe. The Unity project and fixed keyboard benchmark stay read-only."""
from pathlib import Path
import os, sys, subprocess, hashlib, re
sys.dont_write_bytecode=True
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Keys'))
from variants import ROOT,SRC,ROUTE,select,DOT,VARIANTS
# Test-only variants. Dissipate excess tangential speed only during
# significant impacts. All low-speed dynamics, controls and unhit runs stay unchanged.
ANCHOR='double friction = Min((.32 + .018*along) * impulse * Unit(along/9), along);'
for label,fraction in [('soft','.45'),('firm','.8'),('strong','1')]:
    VARIANTS[label]=[(ANCHOR,ANCHOR+'\n            friction += Max(0, along - friction - 8) * Unit((closing - 1.5)/5) * '+fraction+';')]
for label,amount in [('shed','10'),('shed20','20')]:
    VARIANTS[label]=[('resistance += 17 * scrub * Unit(u/15);','resistance += 17 * scrub * Unit(u/15) + '+amount+' * scrub * Unit((u - 10)/5);')]

def digest(file):
    return hashlib.sha256(file.read_bytes()).hexdigest()

def launch(name, mode, car='r24', *args):
    assert re.fullmatch(r'[A-Za-z0-9_-]+',name)
    out=(Path('.work/Driving/wall')/name).resolve()
    out.mkdir(parents=True,exist_ok=False)
    driver=Path('Tests/Driving/Keys/KeyBench.cs')
    assert digest(driver)=='f9266733909a80a33367ec9e8805dee424a4ad3d733f0c59ec2e4a2b159ad35e'
    # Reuse the exact same observations, digital keys, look-ahead and style policies.
    original=driver.read_text().split('    sealed class Lap')[0]
    head=original.replace('static class KeyBench','static partial class KeyBench')
    (out/'Observer.cs').write_text(head+'}\n#endif\n')
    assert digest(ROUTE)=='bda23011e751ea8feedff5cdead3388375034797ac0cdbdde378e55f0c634253'
    (out/'EchoRoute.cs').write_bytes(ROUTE.read_bytes())
    (out/'RallyCar.cs').write_text(select(car))
    (out/'WallProbe.cs').write_bytes(Path('Tests/Driving/Wall/WallProbe.cs').read_bytes())
    (out/'Wall.csproj').write_text('''<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework>
    <UseAppHost>false</UseAppHost><LangVersion>9</LangVersion>
    <DefineConstants>KEY_BENCH;WALL_BENCH</DefineConstants>
    <RestoreSources>$(MSBuildThisFileDirectory)</RestoreSources>
  </PropertyGroup>
</Project>''')
    (out/'input.sha256').write_text(''.join(f'{digest(f)}  {f.name}\n' for f in sorted(out.iterdir())))
    print(name,mode,car,digest(out/'RallyCar.cs'),flush=True)
    with (out/'run.log').open('w') as f:
        subprocess.run([str(Path(DOT).resolve()),'run','--project','Wall.csproj','-c','Release','--',mode,*args],
                       cwd=out,check=True,stdout=f,stderr=f)
    print((out/'run.log').read_text(),flush=True)
if __name__=='__main__':launch(*sys.argv[1:])
