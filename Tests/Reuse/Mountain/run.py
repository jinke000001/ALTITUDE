"""Isolated .NET compilation of a fixed selection of reviewed files. No NuGet or build scripts."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import subprocess
import sys
sys.dont_write_bytecode=True
from inputs import generate

BASE=Path(__file__).resolve().parent
REPO=BASE.parents[2]
WORK=REPO/'.work/Reuse/Mountain'
EVIDENCE=REPO/'Evidence/Reuse/Mountain'
PINNED={'Air/WingsuitPhysics.cs':'23644464c73189aa34a317cf7c67a10b31dc1a76',
        'Player/SkiPhysics.cs':'9cd8b0bcaf3ee50638a4b9fbc241fdb6fcea2e78',
        'Player/SkiSettings.cs':'c3838ae7b29ed763ad6874ff13a58438659f6568',
        'Player/SnowConditions.cs':'b84b7e737ad3f9160a22f58b923cd930882dcc40',
        'World/SnowConditions.Realism.cs':'b84d11c0e82c016d02bf6bcd58a08994f782690d'}

MODELS={'a':'28e2980a30d0894a1b1fc3780c32295ede73f86f55a6c009e7e0e566e2a8308d',
        'b':'176befa1e01c81bac1295a2c3b2bc19d60e96e4d9f91393c34d94f0bd75ce10c'}

VAL={'Stage.cs':'69b454eae48ecc765bc5225c9c05a4be915d3cff','Ghost.cs':'0eb3ee9e3a588559abc406dbbc89e3124f8406a1'}

def launch(name,model):
    if not name or not all(c.isalnum() or c in '_-' for c in name):raise ValueError('invalid label')
    output=EVIDENCE/name
    scratch=WORK/name
    if output.exists() or scratch.exists():
        raise FileExistsError('A new evidence label is required')
    if model=='ghost':
        source=[BASE/'GhostProbe.cs']
        for key,sha in VAL.items():
            f=BASE/'ValRally/ValRally.Core'/key
            data=f.read_bytes()
            if hashlib.sha1(b'blob '+str(len(data)).encode()+b'\0'+data).hexdigest()!=sha:
                raise ValueError(f'Source changed: {key}')
            source.append(f)
    else:
        source=[BASE/'MathShim.cs',BASE/'Probe.cs']
        for key,sha in PINNED.items():
            f=BASE/'Upstream/Assets/Game/Scripts'/key
            data=f.read_bytes()
            if hashlib.sha1(b'blob '+str(len(data)).encode()+b'\0'+data).hexdigest()!=sha:
                raise ValueError(f'Source changed: {key}')
            source.append(f)
        own=BASE/'Local'/('SkiRun-'+MODELS[model][:8]+'.cs')
        if hashlib.sha256(own.read_bytes()).hexdigest()!=MODELS[model]:
            raise ValueError('Unreviewed comparison model')
        source.append(own)
    controls=EVIDENCE/'input-v1.csv'
    if not controls.exists():
        generate(controls)
    if hashlib.sha256(controls.read_bytes()).hexdigest()!='45eafa0d64ab737755d5c945913aea3844df9cb1d881928b4350184a02b0adfb':
        raise ValueError('Regenerate the reviewed ski controls')
    net=Path(os.environ.get('DOTNET_ROOT','/Users/Shared/Epic Games/UE_5.9/Engine/Binaries/ThirdParty/DotNet/10.0/mac-arm64'))
    version='10.0.7'
    compiler=net/'sdk/10.0.203/Roslyn/bincore/csc.dll'
    libs=sorted((net/'packs/Microsoft.NETCore.App.Ref'/version/'ref/net10.0').glob('*.dll'))
    env=dict(os.environ,DOTNET_ROOT=str(net),DOTNET_CLI_HOME=str(WORK/'home'),
             DOTNET_CLI_TELEMETRY_OPTOUT='1',DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1',DOTNET_NOLOGO='1',
             DOTNET_GENERATE_ASPNET_CERTIFICATE='false',TMPDIR=str(scratch))
    scratch.mkdir(parents=True)
    output.mkdir(parents=True)
    def invoke(cmd,log):
        with (output/log).open('x') as fp:
            subprocess.run([str(net/'dotnet'),*cmd],cwd=scratch,env=env,check=True,timeout=45,stdout=fp,stderr=subprocess.STDOUT)
    with (output/'snapshot.sha256').open('x') as log:
        for f in [*source,controls,BASE/'inputs.py',Path(__file__).resolve()]:
            print(hashlib.sha256(f.read_bytes()).hexdigest(),f.relative_to(REPO),file=log)
    invoke([str(compiler),'-noconfig','-nostdlib','-nologo','-optimize+','-out:probe.dll',
            *['-r:'+str(x) for x in libs],*map(str,source)],'build.log')
    (scratch/'probe.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':
            {'tfm':'net10.0','framework':{'name':'Microsoft.NETCore.App','version':version}}}))
    invoke([str(scratch/'probe.dll'),str(controls),str(output)],'run.log')
    print((output/'run.log').read_text())

if __name__=='__main__':
    p=argparse.ArgumentParser()
    p.add_argument('new_evidence_label')
    p.add_argument('--model',choices=[*MODELS,'ghost'],default='b')
    args=p.parse_args()
    launch(args.new_evidence_label,args.model)
