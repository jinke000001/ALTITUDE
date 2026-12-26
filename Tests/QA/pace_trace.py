"""Recheck first crossing times from clean automated ground runs. No Unity preferences."""
import argparse
from bisect import bisect_left,bisect_right
from collections import defaultdict
import csv
import hashlib
import io
import math
from pathlib import Path
import re
import subprocess
import tempfile
from arch_review import BASE,REPO,build
from record_boundary import REVISIONS


def require(ok,reason):
    if not ok:raise ValueError(reason)


def prepare(name,files,report):
    require(re.fullmatch(r'0\.\d+\.\d+/[A-Za-z0-9_-]+',name),'Expected version/run')
    def load(file):
        p=REPO/'Evidence'/name/file
        require(p.resolve()==p and p.is_file(),'Unsafe evidence input')
        data=p.read_bytes()
        report.append(hashlib.sha256(data).hexdigest()+' '+name+'/'+file)
        return list(csv.DictReader(io.StringIO(data.decode('utf-8-sig')),delimiter='\t' if file.endswith('.tsv') else ','))
    events=load('events.tsv')
    axes=defaultdict(list)
    for step in load('axes.csv'):axes[int(step['run'])].append(step)
    require(len(axes)>0 and list(axes)==list(range(1,len(axes)+1)),'Run sequence')
    require([int(e['run']) for e in events if e['type']=='begin']==list(axes),'Begin sequence')
    require([int(e['run']) for e in events if e['type']=='finish']==list(axes),'Finish sequence')
    require(not any(e['type'] in ('partial','seek-metres','reset','incomplete','replay-end') for e in events),'Expected clean continuous runs')
    builds=[e['value'] for e in events if e['type']=='build']
    require(len(builds)==1 and builds[0].startswith(name.split('/')[0]+' / '),'Expected matching build')
    demo=any(e['type']=='local-rival' for e in events)
    prior=None
    for number,rows in axes.items():
        key=name+'#'+str(number)
        def group(kind):return [e for e in events if e['type']==kind and int(e['run'])==number]
        def one(kind):
            e,=group(kind)
            return dict(re.findall(r'(\w+)=([^ ]+)',e['value']))
        start,finish=one('begin'),one('finish')
        sport=start['sport']
        require(sport in ('0','1','2') and finish['sport']==sport,'Ground sport expected')
        route=(sport,start.get('full','False'),start['rules'])
        require((start['mode'],start['kind'],start['profile'])==('timed','auto','test') and start['source'] in ('pilot','replay'),'Expected automated timed trace')
        require(finish['written']==finish['eligible']=='False' and float(finish['previous'])==0,'Unexpected saved record')
        require(float(finish['penalty'])==0 and int(finish['reset'])==0,'Only zero-penalty comparison supported')
        require(all(abs(float(finish[k])-len(rows)/120)<.00055 for k in ('time','score')),'Recorded clock differs from ticks')
        metres=[];frames=[]
        for i,r in enumerate(rows):
            require(int(r['tick'])==i and r['sport']==sport and r['source']==start['source'] and int(r['resets'])==0,'Incomplete trace')
            m=float(r['s_m'])
            require(math.isfinite(m) and 0<=m<20480 and 0<=m-(metres[-1] if metres else 0)<10,'Non-monotone or discontinuous trace')
            metres.append(m)
            frames.append(int(r['frame']))
        require(frames==sorted(frames),'Out of order frame')
        markers=[1+bisect_left(metres,target) for target in range(10,int(metres[-1])+1,10)]
        require(len(markers)>=2,'Too short for comparison')
        compare=bool(demo and prior and prior[0]==route)
        if demo:
            require(start['source']=='pilot','Replay cannot be a local rival')
            expected=len(prior[1]) if compare else 0
            require(one('pace-marks')==dict(loaded=str(expected),demo='True'),'Initial comparison reference')
            require(one('local-rival')==dict(markers=str(len(markers)),finish=str(len(rows)),profile='volatile'),'Finish comparison reference')
            require(int(group('pace-marks')[0]['frame'])==int(group('begin')[0]['frame']),'Reference and start frames')
        for shot in group('shot'):
            tick=bisect_right(frames,int(shot['frame']))
            marker=bisect_right(markers,tick)
            visible=compare and 2<=marker<=len(prior[1]) and tick-markers[marker-1]<=180
            delta=markers[marker-1]-prior[1][marker-1] if visible else None
            if demo:report.append(f"{key} shot={shot['value']} tick={tick} marker={marker} expected_delta_ticks={delta}")
        prior=(route,markers)
        files.append(f"{key} {'compare' if compare else 'alone'}\n"+' '.join(map(str,markers))+'\n'+
                     ''.join(r['s_m']+'\n' for r in rows))


def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('label')
    p.add_argument('sessions',nargs='+')
    p.add_argument('--version',choices=REVISIONS,default='0.1.36')
    args=p.parse_args()
    folder=REPO/'Evidence/QA'/args.label
    require(re.fullmatch(r'[A-Za-z0-9_-]+',args.label) and folder.resolve()==folder,'Use a new QA label')
    pin=REVISIONS[args.version]
    files={'PassTimes.cs':subprocess.check_output(['git','show',pin+':Assets/Altitude/Core/PassTimes.cs'],cwd=REPO,text=True),
           'PaceTrace.cs':(BASE/'PaceTrace.cs').read_text()}
    report=[pin]+[hashlib.sha256(code.encode()).hexdigest()+' '+key for key,code in files.items()]
    inputs=[]
    for session in args.sessions:prepare(session,inputs,report)
    folder.mkdir()
    with (folder/'trace.log').open('x') as out:out.write('\n'.join(report)+'\n')
    with tempfile.TemporaryDirectory(dir=folder) as tmp:
        work=Path(tmp)
        for name,code in files.items():(work/name).write_text(code)
        names=[]
        for i,value in enumerate(inputs):
            names.append(f'input{i}.txt')
            (work/names[-1]).write_text(value)
        build(work,folder,files,names)


if __name__=='__main__':main()
