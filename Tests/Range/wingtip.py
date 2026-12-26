"""Airframe probes against the actual east road cutting. Positions in metres."""
import numpy as np,sys,struct,json,csv
from pathlib import Path
from pavement import root

def cuttings(d,first=True):
    with (d/'cuttings.bin').open('rb') as f:
        for station in range(-75,1900,100):
            for surface in ('face','shoulder'):
                k,n,m=struct.unpack('<iii',f.read(12))
                assert k==station and m%3==0 and n>=0
                v=np.fromfile(f,'<f4',n*3).reshape(n,3)
                t=np.fromfile(f,'<i4',m).reshape(-1,3)
                if m:assert t.min()>=0 and t.max()<n
                yield k,surface,v[t].astype(float)
            if first:return
        assert not f.read()

def project(tris,p):
    a,b,c=tris.transpose(1,0,2)
    u=b-a;v=c-a
    area=u[:,2]*v[:,0]-u[:,0]*v[:,2]
    dx=p[0]-a[:,0];dz=p[2]-a[:,2]
    with np.errstate(divide='ignore',invalid='ignore'):
        s=(dz*v[:,0]-dx*v[:,2])/area;t=(dx*u[:,2]-dz*u[:,0])/area
        ok=(s>=-3.2e-5)&(t>=-3.2e-5)&(s+t<=1.000032)&(area>.00005)
    h=a[ok,1]+s[ok]*u[ok,1]+t[ok]*v[ok,1]
    return float(h.max()) if len(h) else 0.

def distance(tris,p):
    # Project onto each facet, clamping to its closest edge if outside.
    a,b,c=tris.transpose(1,0,2)
    u=b-a;v=c-a
    d2=lambda v:(v*v).sum(axis=-1)
    n=np.cross(u,v)
    valid=d2(n)>1e-12
    n=n/np.maximum(np.linalg.norm(n,axis=1),1e-15)[:,None]
    gap=((p-a)*n).sum(axis=-1)
    q=p-n*gap[:,None]
    result=np.full(len(n),1e8)
    for start,end in ((a,b),(b,c),(c,a)):
        edge=end-start
        t=np.clip(((p-start)*edge).sum(axis=-1)/np.maximum(d2(edge),1e-12),0,1)
        result=np.minimum(result,d2(p-start-t[:,None]*edge))
        valid&=(np.cross(edge,q-start)*n).sum(axis=1)>=-1e-8
    result[valid]=gap[valid]**2
    return float(np.sqrt(result.min()))

def profile(d):
    faces=next(cuttings(d))[2]
    if not (d/'pass-mouth.bin').is_file():return faces
    groups=[faces]
    with (d/'pass-mouth.bin').open('rb') as f:
        for k in (1,2,3):
            tag,n,m=struct.unpack('<iii',f.read(12))
            assert k==tag
            v=np.fromfile(f,'<f4',n*3).reshape(-1,3)
            t=np.fromfile(f,'<i4',m).reshape(-1,3)
            if m:
                assert t.min()>=0 and t.max()<n
                triangles=v[t].astype(float)
                if k==3:
                    a,b,c=triangles.transpose(1,0,2)
                    assert np.linalg.norm(np.cross(b-a,c-a),axis=1).min()>1e-5
                groups.append(triangles)
        assert not f.read()
    return np.concatenate(groups,axis=0)

def run(d):
    faces=profile(d)
    row=np.genfromtxt(d/'fly.csv',delimiter=',',names=True)
    assert len(row) in range(239,244) and (row['tick']==np.arange(len(row))).all()
    log=(d/'events.tsv').read_text()
    assert 'inspection\teast pass descent' in log and 'partial\trequested=2' in log and '\tfinish\t' not in log
    hits=np.flatnonzero((row['flags'].astype(int)&8)>0)
    resets=np.flatnonzero((row['flags'].astype(int)&1)>0)
    assert np.array_equal(resets,hits+1) and log.count('\treset\t')==len(hits)
    if len(resets):assert np.hypot(row[resets[0]]['x']-7,row[resets[0]]['z']+692)<2
    n=hits[0]+1 if len(hits) else len(row)
    p=np.column_stack([row[k] for k in ('x','y','z')])[:n]
    v=np.column_stack([row[k] for k in ('vx','vy','vz')])[:n]
    unit=lambda m:m/np.linalg.norm(m,axis=1)[:,None]
    v=unit(v)
    right=unit(np.column_stack([v[:,2],v[:,0]*0,-v[:,0]]))
    assert not np.any(row['bank'][:n])
    tip=p+np.cross(v,right)*.55+right*5.48
    # Discard triangles more than 7 m along either horizontal axis.
    bounds=faces[:,:,::2];lo=bounds.min(axis=1);hi=bounds.max(axis=1)
    nearest=[];room=[]
    for q in tip:
        pick=faces[(((lo-q[::2])<7)&((q[::2]-hi)<7)).all(axis=1)]
        nearest.append(distance(pick,q) if len(pick) else 999)
        room.append(q[1]-.21-project(pick,q))
    k=int(np.argmin(nearest))
    crowns=np.full(n,np.inf)
    trees=d/'pass-trees.tsv'
    if trees.is_file():
        with trees.open() as f:
            for tree in csv.DictReader(f,delimiter='\t'):
                if tree['batch']!='Maples -75':continue
                x,y,z,h=[float(tree[k]) for k in ('x','y','z','h')]
                ds=((x-tip[:,0])**2+(z-tip[:,2])**2)/min(9,max(.6,h*.171))**2
                crowns=np.minimum(crowns,np.where(ds<=1,tip[:,1]-.21-y-h*(.93-.56*ds),np.inf))
    return dict(name=d.name,ticks=len(p),hit=len(hits),right_xyz=tip[-1].tolist(),
                canopy_overlap=next((i for i,v in enumerate(crowns) if v<=0),None),
                rock_overlap=next((i for i,v in enumerate(room) if v<=0),None),
                closest_canopy_m=round(float(crowns.min()),5) if np.isfinite(crowns.min()) else None,
                min_dist=round(min(nearest),4),closest_tick=k,gap=round(float(min(room)),4),
                first_overlap=next((i for i,d in enumerate(nearest) if d<.21),None),
                contact=round(float(row['clearance'][n-1]),5))
if __name__=='__main__':
    passed=[]
    for key in sys.argv[2:]:
        r=run(root/'Evidence'/sys.argv[1]/('seam-'+key))
        print(json.dumps(r))
        if key in ('verge','over','low'):
            passed.append(r['hit']==0 and r['min_dist']>.21 and r['canopy_overlap']==r['rock_overlap']==None)
        elif key=='hit':passed.append(r['hit']==1 and r['contact']<0)
        elif key in ('maple','rock'):
            first=r['rock_overlap' if key=='rock' else 'canopy_overlap']
            passed.append(r['hit']==1 and first==r['ticks']-1)
        else:raise ValueError(key)
    assert len(passed)>0 and all(passed),passed
