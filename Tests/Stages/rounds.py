"""Audit repeated fixed-60Hz logic and camera results. Not a frame-rate test."""
import sys, csv, numpy as np, json, argparse
from pathlib import Path
from hashlib import sha256
from collections import defaultdict
root=Path(__file__).resolve().parents[2]/'Evidence'
routes='rally ski bike plane wing east north west river ridge'.split()

def fields(r):
    return dict(x.split('=',1) for x in r.split() if '=' in x)

def audit(p,r,cycles,shots):
    i=routes.index(r); sport=i%5
    assert (p/'logic.csv').exists() and not (p/'frames.csv').exists(),'offscreen only'
    def records(name,sep=','):
        with (p/name).open() as handle:
            yield from csv.DictReader(handle,delimiter=sep)
    ev=list(records('events.tsv','\t'))
    assert any(row['type']=='offscreen' for row in ev)
    assert ev[0]['value'].split(' ')[0]==p.parent.name
    def events(k,n):
        return [a for a in ev if a['type']==k and int(a['run'])==n]
    seq=list(range(1,cycles+1))
    assert [int(a['run']) for a in ev if a['type']=='begin']==seq
    groups=defaultdict(list)
    for row in records('axes.csv'):
        n=int(row.pop('run'))
        assert row['source']=='pilot' and int(row['sport'])==sport
        assert int(row['tick'])==len(groups[n])
        row.pop('frame')
        groups[n].append(','.join(row.values()))
    assert sorted(groups)==seq
    cameras=[]
    phases=[]
    result=[]
    frames=[]
    for n in seq:
        begin=fields(events('begin',n)[0]['value'])
        assert begin['full']==str(i>=5) and int(begin['sport'])==sport and begin['profile']=='test'
        marks=events('phase',n)
        assert [a['value'] for a in marks]==[f'{k} {sport}' for k in ['countdown','play','result']]
        phases.append([int(x['frame']) for x in marks])
        end=events('finish',n)
        assert len(end)==1
        info=fields(end[0]['value'])
        assert info['written']==info['eligible']=='False'
        ticks=len(groups[n])
        assert abs(ticks/120-float(info['time']))<.0006
        splits=[fields(v['value']) for v in events('split',n)]
        assert len(splits)==2 and 0<int(splits[0]['tick'])<int(splits[1]['tick'])<ticks
        flags=['hits','reset','penalty','misses','posts']
        assert not any(float(info.get(k,0)) for k in flags) and info.get('landed','True')=='True',info
        shotsForRun=[row['value'].split()[0] for row in events('shot',n)]
        if n==1:assert shotsForRun
        if shots:
            lenses=[q['value'].split() for q in events('sight',n)]
            assert [u[0] for u in lenses]==shotsForRun
            assert all(name.startswith('r%02d-'%n) and (p/name).is_file() for name in shotsForRun)
            cameras.append([(u[0][4:],[float(t) for t in u[1:]]) for u in lenses])
        if shots and frames:assert len(shotsForRun)==frames[0]
        frames.append(len(shotsForRun))
        result.append((info,splits,sha256('\n'.join(groups[n]).encode()).hexdigest()))
    assert all(x==cameras[0] for x in cameras),'repeat screenshot timing or lens differs'
    assert all(x==result[0] for x in result),'restart changed result or input'
    # Column four (phase) is text. All other fields are numeric.
    numeric=[0,1,2,*range(4,21)]
    views=np.genfromtxt(p/'view.csv',delimiter=',',names=True,usecols=numeric)
    assert np.isfinite(np.stack([views[k] for k in views.dtype.names])).all()
    columns='tick screen_x screen_y depth min_x max_x min_y max_y relative_yaw eye_x eye_y eye_z heading'.split()
    poses=[]
    for _,a,b in phases:
        v=views[(views['frame']>=a)&(views['frame']<b)]
        assert len(v)==b-a and np.all(np.diff(v['frame'])==1) and (v['sport']==sport).all()
        poses.append(np.column_stack([v[k] for k in columns]))
    report=dict(route=r,loops=cycles,seconds=float(info['time']),ticks=ticks,same_axes=result[0][2][:12],shots=frames)
    if all(x.shape==poses[0].shape for x in poses):
        d=np.max(np.abs(np.array(poses)-poses[0]),axis=(0,1))
        report.update(changes={k:round(float(z),6) for k,z in zip(columns,d) if z>0})
    else:report.update(lens_length=[len(a) for a in poses])
    v=np.concatenate(poses)
    report['anchor_xy_bounds']=[[float(v[:,j].min()),float(v[:,j].max())] for j in (1,2)]
    report['behind_or_outside']=int(((v[:,3]<=0)|(v[:,1]<0)|(v[:,1]>1)|(v[:,2]<0)|(v[:,2]>1)).sum())
    assert not report['behind_or_outside'] and not report.get('changes') and not report.get('lens_length'),report
    return report
if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('version')
    parser.add_argument('--prefix',default='repeat-')
    parser.add_argument('--cycles',type=int,default=3)
    parser.add_argument('--all-shots',action='store_true')
    parser.add_argument('--routes',nargs='+',default=routes,choices=routes)
    a=parser.parse_args()
    errors=[]
    for r in a.routes:
        try:print(json.dumps(audit(root/a.version/(a.prefix+r),r,a.cycles,a.all_shots)),flush=True)
        except Exception as e:
            errors.append(r)
            import traceback
            traceback.print_exc(limit=2)
    if errors:sys.exit('failed: '+', '.join(errors))
