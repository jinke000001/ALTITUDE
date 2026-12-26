"""Offline geometry on the exact shared 0.1.9 and 0.1.11 route. No editor, app, network or preferences."""
import hashlib
import json
import os
from pathlib import Path
import subprocess
import argparse
import re

BASE=Path(__file__).resolve().parent
REPO=BASE.parents[1]
FIXED='1b8f922a1a6d0210b9a652883e1ff62b975baec7'
REVISIONS={'0.1.9':FIXED,'0.1.11':'3523de1b6725581d687a882fb4670dbc3737fc51'}
CANDIDATE=REPO/'.work/Driving/keys/release/r24/axes.csv'
DIGEST='8bd5a75c36f96589526f4c814fc713bb7345317ea0978154d47108ff223fddab'


def read(path,revision=FIXED):
    if revision not in REVISIONS.values():
        raise ValueError('Unknown commit')
    return subprocess.check_output(['git','show',revision+':Assets/Altitude/'+path],cwd=REPO,text=True)


def instrumentation(label,parse,version='0.1.9',wall=None):
    revision=REVISIONS[version]
    if wall:
        from wall_score import SOURCE as trace,PIN as digest
        parse=True
    else:
        trace,digest=CANDIDATE,DIGEST
    if not re.fullmatch(r'[A-Za-z0-9_-]+',label):
        raise ValueError('expected new evidence label')
    work=REPO/'.work/QA'/label
    output=REPO/'Evidence/QA'/label
    if parse and (trace.resolve()!=trace or hashlib.sha256(trace.read_bytes()).hexdigest()!=digest):
        raise ValueError('expected a fixed digital trace')
    if output.exists() or work.exists():
        raise FileExistsError(label)
    work.mkdir(parents=True)
    output.mkdir(parents=True)
    shim=(BASE.parent/'Reuse/Mountain/MathShim.cs').read_text().replace('public static class Mathf {','''public static class Mathf {
        public static int Clamp(int v,int lo,int hi)=>Math.Clamp(v,lo,hi);
        public static int CeilToInt(float v)=>(int)MathF.Ceiling(v);
    ''').replace('public struct Vector3(float x,float y,float z) {','''public struct Vector3(float x,float y,float z) {
        public static Vector3 LerpUnclamped(Vector3 a,Vector3 b,float t)=>a+(b-a)*t;
    ''')
    flight=read('Motion/BushPilot.cs',revision)
    survey=flight.split('survey=new CourseLine(',1)[1].split(');',1)[0]
    redbow=read('World/Redbow.cs',revision)
    soffit=redbow.split('public static float Soffit(float x)=>',1)[1].split(';',1)[0]
    deck=read('World/MountainPath.cs',revision).split('public const float Deck=',1)[1].split(';',1)[0]
    src='using UnityEngine;namespace Altitude{static class Source {\n'+(
        'public static CourseLine Line()=>new CourseLine('+survey+');\n'+
        'const float Y='+deck+';public static float Soffit(float x)=>'+soffit+';\n}}')
    files={'Source.cs':src,'CourseLine.cs':read('World/CourseLine.cs',revision),'InputTape.cs':read('Core/InputTape.cs',revision),
           'Shim.cs':shim,'FixedArch.cs':(BASE/'FixedArch.cs').read_text()}
    with (output/'sources.txt').open('x') as out:
        print('git',revision,file=out)
        for name,data in files.items():
            (work/name).write_text(data)
            print(hashlib.sha256(data.encode()).hexdigest(),name,file=out)
        if parse:print(digest,trace.relative_to(REPO),file=out)
    build(work,output,files,[str(trace),str(wall or 3),str([0,9932,9738,9709,9569][wall or 1])] if parse else [])


def build(work,output,files,args):
    net=Path(os.environ.get('DOTNET_ROOT','/Users/Shared/Epic Games/UE_5.9/Engine/Binaries/ThirdParty/DotNet/10.0/mac-arm64'))
    v='10.0.7'
    libs=sorted((net/'packs/Microsoft.NETCore.App.Ref'/v/'ref/net10.0').glob('*.dll'))
    env=dict(os.environ,DOTNET_ROOT=str(net),DOTNET_CLI_HOME=str(work),TMPDIR=str(work),
             DOTNET_GENERATE_ASPNET_CERTIFICATE='false',DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1',
             DOTNET_NOLOGO='1',DOTNET_CLI_TELEMETRY_OPTOUT='1')
    def run(args,name):
        with (output/name).open('x') as out:
            subprocess.run([str(net/'dotnet'),*args],cwd=work,env=env,timeout=40,stdout=out,
                        stderr=subprocess.STDOUT,check=True)
    run([str(net/'sdk/10.0.203/Roslyn/bincore/csc.dll'),'-noconfig','-nostdlib','-nologo','-optimize+',
        '-out:arch.dll',*['-r:'+str(x) for x in libs],*files],'build.log')
    (work/'arch.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':
            {'tfm':'net10.0','framework':{'name':'Microsoft.NETCore.App','version':v}}}))
    run(['arch.dll',*args],'results.log')
    print((output/'results.log').read_text())


if __name__=='__main__':
    p=argparse.ArgumentParser()
    p.add_argument('label')
    p.add_argument('--version',choices=REVISIONS,default='0.1.9')
    inputs=p.add_mutually_exclusive_group()
    inputs.add_argument('--parse-trace',action='store_true')
    inputs.add_argument('--wall-group',type=int,choices=range(1,5))
    a=p.parse_args()
    instrumentation(a.label,a.parse_trace,a.version,a.wall_group)
