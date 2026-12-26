#!/usr/bin/env python3
"""Offline model tests only. Keep production source, Unity and previous recordings immutable."""
from pathlib import Path
from hashlib import sha256
import argparse, shutil, os, subprocess, sys, re
root=Path(__file__).resolve().parents[2]
os.chdir(root)
parser=argparse.ArgumentParser()
parser.add_argument('tag')
parser.add_argument('model', nargs='?', choices=['baseline','candidate','live'], default='candidate')
parser.add_argument('--full',action='store_true')
a=parser.parse_args()
if not re.fullmatch('[A-Za-z0-9_-]+',a.tag): raise ValueError('invalid run tag')
test=Path('Tests/BikeB')
work=Path('.work/BikeB')/a.tag
results=Path('Evidence/BikeB')/a.tag
for p in (work,results): p.mkdir(parents=True,exist_ok=False)
stamp='d60e7731b27e96203457069871c860722d2b89f3'
files=['Assets/Altitude/Motion/BikeMotion.cs','Assets/Altitude/Motion/BikePilot.cs',
       'Assets/Altitude/World/CourseLine.cs','Assets/Altitude/World/WestSlope.cs',
       'Tests/Riding/Traverse.cs']
hashes=[]
def source(file,content):
    (work/file.name).write_bytes(content)
    hashes.append(sha256(content).hexdigest()+'  '+str(file))
for f in files:
    p=Path(f)
    if a.model=='candidate' and p.name=='BikeMotion.cs':
        p=test/'Candidate'/p.name
        source(p,p.read_bytes())
    elif a.model=='live':source(p,p.read_bytes())
    else:source(p,subprocess.check_output(['git','show',stamp+':'+f]))
for name in ('run.py','Lab.cs','Checks.cs','Abuse.cs'):
    p=test/name
    source(p,p.read_bytes())
(results/'sha256.txt').write_text('\n'.join(hashes)+'\n')
# Keep the original top-level Traverse entry intact. Compile the lab in the same assembly.
config='''<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType><LangVersion>9</LangVersion>
    <TargetFramework>net10.0</TargetFramework><UseAppHost>false</UseAppHost>
    <RestoreSources>$(MSBuildThisFileDirectory)</RestoreSources>
    <UnityVersion Condition="'$(UnityVersion)' == ''">6000.7.1f1</UnityVersion>
  </PropertyGroup>
  <ItemGroup>
    <Reference Include="UnityEngine.CoreModule">
      <HintPath>/Applications/Unity/Hub/Editor/$(UnityVersion)/Unity.app/Contents/Resources/Scripting/Managed/UnityEngine/UnityEngine.CoreModule.dll</HintPath>
    </Reference>
  </ItemGroup>
</Project>'''
(work/'Rig.csproj').write_text(config)
# Run the untouched official assertions then launch our suite using the same compiled motion source.
tr=work/'Traverse.cs'
content=tr.read_text()
n=content.index('var path')
tr.write_text(content[:n]+'''if(args.Length>1) return Lab.Run(args[0],args[1]=="full");\n'''+content[n:])
sdk=Path('/Users/Shared/Epic Games/UE_5.9/Engine/Binaries/ThirdParty/DotNet/10.0/mac-arm64')
dotnet=shutil.which('dotnet') or str(sdk/'dotnet')
env=dict(os.environ,DOTNET_CLI_HOME=str((work/'home').resolve()),
         DOTNET_CLI_TELEMETRY_OPTOUT='1',DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1',
         DOTNET_GENERATE_ASPNET_CERTIFICATE='false',DOTNET_NOLOGO='1',
         NUGET_PACKAGES=str((work/'nuget').resolve()),DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1')
def invoke(log,cmd):
    proc=subprocess.run([dotnet]+list(map(str,cmd)),env=env,capture_output=True,text=True)
    text=proc.stdout+proc.stderr
    (results/log).write_text(text)
    if log!='build.log' or proc.returncode:print(text,end='')
    return proc.returncode
if invoke('build.log',['build',work/'Rig.csproj','-c','Release','-p:UseSharedCompilation=false']):sys.exit(2)
exe=work/'bin/Release/net10.0/Rig.dll'
traces=work/'traces'
traces.mkdir()
rc=invoke('traverse.log',[exe,traces])
rc|=invoke('matrix.log',[exe,results,'full' if a.full else 'quick'])
sys.exit(rc)
