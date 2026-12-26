"""Exercise the original 0.1.9 or 0.1.11 scoring and simulation methods. No real preferences."""
import re
import hashlib
import argparse
from pathlib import Path
from arch_review import BASE,REPO,REVISIONS,read as locked,build


def member(text, signature):
    start=text.index('        '+signature)
    end=text.index('\n',start) if '=>' in signature else text.index('\n        }',start)+10
    return text[start:end]+'\n'


def trial(label,version,wall=False):
    revision=REVISIONS[version]
    def read(path):
        return locked(path,revision)
    if wall:
        from wall_score import SOURCE,PIN
        if version!='0.1.11' or SOURCE.resolve()!=SOURCE or hashlib.sha256(SOURCE.read_bytes()).hexdigest()!=PIN:
            raise ValueError('Expected 0.1.11 and the original synthetic digital trace')
    if not re.fullmatch(r'[A-Za-z0-9_-]+',label):
        raise ValueError('expected new evidence label')
    work=REPO/'.work/QA'/label
    output=REPO/'Evidence/QA'/label
    if output.exists() or work.exists():
        raise FileExistsError(label)
    ctrl=read('Core/AltitudeGame.cs')
    trail=read('Core/Trailhead.cs')
    axes='    public struct Axes'+read('Core/RunEvidence.cs').split('    public struct Axes',1)[1].split('\n}',1)[0]
    ids=next(line for line in trail.splitlines() if 'const int Rally=' in line)
    dt=next(line for line in ctrl.splitlines() if 'const float Dt=' in line)
    parts=[
        *[member(ctrl,m) for m in ('float Metres=>','float Velocity=>','float Applied=>','float CourseEnd=>',
          'Axes ReadAxes()','void Step()','void ResetCar()','void FinishRun()')],
        *[member(trail,m) for m in ('bool IsTimed=>','bool NewRecord=>','string ScoreID=>','void LoadBest()','void SaveBest()')],
        member(read('Core/SummitRun.cs'),'void SportStep()')]
    flag=''
    if version=='0.1.11':
        parts.extend(member(ctrl,m) for m in ['float Penalty=>','float Score=>','void Restart(bool countdown=true)'])
        flag='#define BRAKES\n'
    src='namespace Altitude {\n'+axes+'\npublic sealed partial class AltitudeGame {\n'+'\n'.join([ids,dt,*parts])+'\n}}'
    files={'GameMethods.cs':src,'EchoRoute.cs':read('Core/EchoRoute.cs'),'RallyCar.cs':read('Driving/RallyCar.cs'),
        'EchoPilot.cs':read('Driving/EchoPilot.cs'),'WorldBoundary.cs':flag+(BASE/'WorldBoundary.cs').read_text()}
    work.mkdir(parents=True)
    output.mkdir(parents=True)
    with (output/'sources.txt').open('x') as out:
        print('git',revision,file=out)
        if wall:print(PIN,SOURCE.relative_to(REPO),file=out)
        for name,data in files.items():
            (work/name).write_text(data)
            print(hashlib.sha256(data.encode()).hexdigest(),name,file=out)
    build(work,output,files,[str(SOURCE)] if wall else [])


if __name__=='__main__':
    p=argparse.ArgumentParser()
    p.add_argument('label')
    p.add_argument('--version',choices=REVISIONS,default='0.1.9')
    p.add_argument('--wall',action='store_true')
    args=p.parse_args()
    trial(args.label,args.version,args.wall)
