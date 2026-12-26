"""A two-second Player excursion along the last straight of the East Pass.
Independently interpolate the road at the moving belly probe. Include a
continuous low pass and a descending contact followed by real recovery.
"""
import sys, json, numpy as np
from pathlib import Path
from pavement import root
def route(d,approach):
    with (d/('flight-'+approach+'.bin')).open('rb') as f:
        assert f.read(4)==b'ZHR1'
        n,m=np.fromfile(f,'<i4',2)
        x=np.fromfile(f,'<f4',m)
        assert len(x)==23 and x[11]==0
        v=np.fromfile(f,'<f4').reshape(-1,m,4)
        return v[:,11,:3].astype(float)
def audit(folder,hit):
    echo=route(folder,'road')
    prefix=route(folder,'pass')
    row=np.genfromtxt(folder/'fly.csv',delimiter=',',names=True)
    assert len(row) in range(239,244) and (row['tick']==np.arange(len(row))).all()
    log=(folder/'events.tsv').read_text()
    assert 'inspection\teast pass descent' in log and 'partial\trequested=2' in log and '\tfinish\t' not in log
    marks=row['flags'].astype(int)
    impacts=np.flatnonzero((marks&8)>0)
    resets=np.flatnonzero((marks&1)>0)
    assert len(impacts)==len(resets)==int(hit),(impacts,resets)
    if hit:
        assert resets[0]==impacts[0]+1 and log.count('\treset\t')==1
        assert np.hypot(row[resets[0]]['x']-7,row[resets[0]]['z']+692)<2
        row=row[:resets[0]]
    else:assert not '\treset\t' in log
    p=np.column_stack([row[k] for k in ('x','y','z')])
    v=np.column_stack([row[k] for k in ('vx','vy','vz')])
    norm=lambda a:np.linalg.norm(a,axis=1)[:,None]
    f=v/norm(v)
    lateral=np.column_stack([f[:,2],f[:,0]*0,-f[:,0]])
    belly=p-np.cross(f,lateral/norm(lateral))*1.11
    assert abs(row['bank']).max()<.001
    line=np.vstack([prefix[-120:],echo[:300]])
    s=np.r_[np.arange(-120,0)*.5,np.arange(300)*.2]+12690
    assert (np.diff(line[:,0])<0).all()
    roadY=np.interp(-belly[:,0],-line[:,0],line[:,1])
    roadZ=np.interp(-belly[:,0],-line[:,0],line[:,2])
    station=np.interp(-belly[:,0],-line[:,0],s)
    assert abs(roadZ-belly[:,2]).max()<.01
    gap=belly[:,1]-roadY-.34
    actual=row['clearance']
    assert np.array_equal(np.where(gap<=0)[0],impacts)
    diff=gap-actual
    answer=dict(run=folder.name,ticks=len(row),resets=len(resets),hits=len(impacts),
        closest_xy_m=float(np.hypot(belly[:,0]-604,belly[:,2]+285).min()),
        first_station=float(station[0]),last_station=float(station[-1]),min_clearance_m=float(actual.min()),
        max_early_collision_m=float(diff.max()),max_overlook_m=float(max(-diff.min(),0)),end_xyz=belly[-1].tolist())
    print(json.dumps(answer))
    assert diff.min()>-.001 and diff.max()<.11
    assert abs(station[-1]-12684)<2 if hit else station[-1]>12722
    assert answer['closest_xy_m']<2
    if not hit:assert .58<actual.min()<.9
if __name__=='__main__':
    for hit,key in [(False,'low'),(True,'hit')]:audit(root/'Evidence'/sys.argv[1]/('seam-'+key),hit)
