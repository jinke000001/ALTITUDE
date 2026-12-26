"""Compare actual road triangles and the village footprints. No app launch."""
import sys,numpy as np,json,struct
from village import root,lots,read
from footing import sample

def approach(d,period='day'):
    paths=[]
    with (d/('approach-'+period+'.bin')).open('rb') as f:
        for k in (1680,1840):
            n,v,bits=struct.unpack('<3i',f.read(12))
            assert n==k and v==402 and bits==1200
            v=np.fromfile(f,'<f4',v*3).reshape(-1,2,3)
            t=np.fromfile(f,'<i4',bits).reshape(-1,2,3)
            assert (t==np.arange(len(t))[:,None,None]*2+np.array([[[0,2,3],[0,3,1]]])).all()
            if paths:assert np.array_equal(paths[-1][-1],v[0])
            paths.append(v)
        assert not f.read()
    return np.concatenate((paths[0][:-1],paths[1])).astype(float)

def parcels(v):
    i=0
    while i<len(v):
        b=v[i:i+24].astype(float)
        height=np.ptp(b[:,1])-8
        assert 2.99<=height<=7.71
        center=b[:4].mean(axis=0)
        center[1]-=height
        foot=v[i+24:i+28].astype(float)
        yield center,height,foot
        i+=198+24*(height>5.28)
    assert i==len(v)

def check(d,base):
    road=approach(d)
    assert np.array_equal(road,approach(d,'night'))
    points=road.mean(axis=1)
    original=list(parcels(read(base,'day')[1][0]))
    fixed=list(parcels(read(d,'day')[1][0]))
    summary=[]
    for j,(p,h,foot) in enumerate(fixed):
        delta=points[:,[0,2]]-p[[0,2]]
        axis=(foot[[3,1]]-foot[0])[:,[0,2]]
        half=np.linalg.norm(axis,axis=1)*.5
        dxy=abs(delta@(axis/half[:,None]).T*.5)-half
        dist=np.linalg.norm(np.maximum(dxy,0),axis=1)-4.98
        k=dist.argmin()
        old=original[j][0]
        key=round((-old[0]-185)/20)+round((old[2]+125)/25)*9
        summary.append(dict(id=key,idx=j,centre=p.tolist(),h=h,width=(2*half).tolist(),gap=round(float(dist[k]),2),
            station=round(float(1680+k*.8),2),rise=round(float(foot[0,1]-points[k,1]),2)))
    if (d/'shore-trees.tsv').is_file():
        import csv
        with (d/'shore-trees.tsv').open() as f:
            trees=[list(map(float,(r['x'],r['z']))) for r in csv.DictReader(f,delimiter='\t') if r['batch']=='Orchard']
        rootGap=np.linalg.norm(points[:,None,[0,2]]-np.array(trees),axis=2).min(axis=0)-4.98
        closest=round(float(rootGap.min()),2)
        offenders=[(i,trees[i]) for i in range(len(trees)) if rootGap[i]<1]
    else:closest=None;offenders=[]
    return dict(name=d.parent.name,total=len(fixed),lots=summary,margin=min(k['gap'] for k in summary),orchard=closest,intrusions=offenders)
if __name__=='__main__':
    folder=root/'Evidence'
    case=check(folder/sys.argv[1],folder/'0.1.126/survey-day')
    print(json.dumps(case))
    if case['margin']<1 or case['intrusions']:raise SystemExit(1)
