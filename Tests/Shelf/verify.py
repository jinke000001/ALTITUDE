#!/usr/bin/env python3
"""Offline check of the east tessellation using actual Unity vector types.
Only XZ topology is under test. The Player audits the final heights separately."""
from pathlib import Path
import sys, os, subprocess, re, json, hashlib
base=Path(__file__).resolve().parents[2]
out=base/'Evidence/Shelf'
label=sys.argv[1]
if not re.fullmatch('[a-zA-Z0-9.-]+',label) or '..' in label: raise ValueError(label)
revision=sys.argv[2] if len(sys.argv)>2 else None
if revision and not re.fullmatch('[a-zA-Z0-9.-]+',revision):raise ValueError(revision)
work=base/'.work/Shelf'/label
out=out/label
for d in (work,out):d.mkdir(parents=True,exist_ok=False)
files=['World/MountainPath','World/EastShelf','World/EastPanels','World/PassSurface',
       'Core/EchoRoute','Driving/EastPath','Driving/EastRoute']
channel='Assets/Altitude/World/HeadwaterPanels.cs'
river=(base/channel).is_file() if not revision else subprocess.run(
    ['git','cat-file','-e',revision+':'+channel],cwd=base,stderr=subprocess.DEVNULL).returncode==0
if river: files+=['World/Headwater'+item for item in ('Line','Valley','Panels')]
meta={}
for src in files:
    key='Assets/Altitude/'+src+'.cs'
    a=subprocess.check_output(['git','show',revision+':'+key],cwd=base) if revision else (base/key).read_bytes()
    meta[key]=hashlib.sha256(a).hexdigest()
    data=a.decode().replace('Mathf.PerlinNoise(','Valley.Flat(')
    if src=='World/HeadwaterValley' and 'SaddleStation.' in data:
        station='Assets/Altitude/World/SaddleStation.cs'
        source=subprocess.check_output(['git','show',revision+':'+station],cwd=base) if revision else (base/station).read_bytes()
        meta[station]=hashlib.sha256(source).hexdigest()
        # The marking of the shelf affects the outer subdivision. Include
        # the original terrain methods, strip only visual construction.
        terrain,mark,_=source.decode().partition('public static void Build(')
        assert mark and 'bool AtShelf(' in terrain and 'float Shelf(' in terrain
        (work/'SaddleStation.cs').write_text(terrain+'}\n}\n')
    (work/Path(key).name).write_text(data)
proof=Path(__file__).with_name('Survey.cs')
(work/'Survey.cs').write_bytes(proof.read_bytes())
meta['survey']=hashlib.sha256(proof.read_bytes()).hexdigest()
(out/'inputs.json').write_text(json.dumps(meta,indent=2))
editor=(base/'ProjectSettings/ProjectVersion.txt').read_text().splitlines()[0].split()[-1]
engine=Path('/Applications/Unity/Hub/Editor')/editor/'Unity.app/Contents/Resources/Scripting/Managed/UnityEngine/UnityEngine.CoreModule.dll'
assert engine.exists()
(work/'Shelf.csproj').write_text(f"""<Project Sdk="Microsoft.NET.Sdk">
<PropertyGroup><DefineConstants>{"HEADWATERS" if river else ""}</DefineConstants><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework>
<UseAppHost>false</UseAppHost><RestoreSources>$(MSBuildProjectDirectory)</RestoreSources></PropertyGroup>
<ItemGroup><Reference Include="UnityEngine.CoreModule"><HintPath>{engine}</HintPath></Reference></ItemGroup>
</Project>""")
with (out/'results.log').open('x') as log:
    p=subprocess.run([base/'Tools/dotnet.sh','run','--configuration','Release'],cwd=work,
                     stdout=log,stderr=subprocess.STDOUT,timeout=60)
print((out/'results.log').read_text()[:1300])
if not p.returncode:
    (out/'track.bin').write_bytes((work/'track.bin').read_bytes())
sys.exit(p.returncode)
