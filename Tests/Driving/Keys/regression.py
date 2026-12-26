"""Run the original unmodified driving and collision probes on a candidate car copy."""
from pathlib import Path
import os, subprocess, sys
sys.dont_write_bytecode=True
from variants import ROOT,BASE,SRC,ROUTE,LAB,DOT,select
def regress(group,name,stress):
    out=(LAB/group/name).resolve()
    out.mkdir(parents=True,exist_ok=False)
    (out/'RallyCar.cs').write_text(select(name))
    files=[ROUTE,Path('Assets/Altitude/Driving/EchoPilot.cs')]+sorted(Path('Tests/Driving').glob('*.cs'))
    links='\n'.join(f'    <Compile Include="{p.resolve()}" Link="{p.name}" />' for p in files)
    proj=out/'Check.csproj'
    proj.write_text(f'''<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework>
    <UseAppHost>false</UseAppHost><LangVersion>9</LangVersion>
    <RestoreSources>{out}</RestoreSources>
  </PropertyGroup>
  <ItemGroup>
{links}
  </ItemGroup>
</Project>''')
    cmd=[str(Path(DOT).resolve()),'run','--project',str(proj),'-c','Release']
    results=[]
    for suffix,args in [('regression',[]),('stress',['--no-build','--','--stress',str(stress)])]:
        if suffix=='stress' and not stress:continue
        log=out/(suffix+'.txt')
        with log.open('w') as fd:
            result=subprocess.run(cmd+args,cwd=out,stdout=fd,stderr=fd)
        print(name,suffix,'exit',result.returncode)
        for line in log.read_text().splitlines():
            if line.startswith(('FAIL','checks=','response curve=B type=keys','seeds=','mode=full-','mode=early-','mode=late-','mode=straight-','escape v0=40 side=1','lab end=1.690 t=6.0')):print(line)
        results.append(result.returncode)
    return max(results)
if __name__=='__main__':
    group,stress,*names=sys.argv[1:]
    fail=0
    for name in names:fail=max(fail,regress(group,name,int(stress)))
    sys.exit(fail)
