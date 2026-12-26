"""Verify exact survival of existing tree placements, and distance to road.
The track uses 0.25 m increments. Each segment has a 0.125 m endpoint cover.
Only XZ coordinates are used. The separate Player checks include terrain Y.
"""
from pathlib import Path
import numpy as np,sys,itertools
from collections import defaultdict
root=Path(__file__).resolve().parents[2]/'Evidence'
def distance(track,coords,limit=65):
    cell=128.
    buckets=defaultdict(list)
    for j,key in enumerate(np.floor(track/cell).astype(int)):buckets[tuple(key)].append(j)
    groups=defaultdict(list)
    for j,key in enumerate(np.floor(coords/cell).astype(int)):groups[tuple(key)].append(j)
    out=np.full(len(coords),limit,dtype=float)
    for (a,b),ids in groups.items():
        road=[j for x,z in itertools.product(range(a-1,a+2),range(b-1,b+2)) for j in buckets.get((x,z),())]
        if not road:continue
        ab=track[road]
        for k in range(0,len(ids),64):
            subset=ids[k:k+64]
            delta=coords[subset,None,:]-ab[None,:,:]
            out[subset]=np.minimum(np.sqrt(np.einsum('ijk,ijk->ij',delta,delta).min(axis=1)),limit)
    return out
def survey(before,after,shelf):
    road=np.fromfile(root/'Shelf'/shelf/'track.bin','<f4').reshape(-1,3)[:,::2].astype(float)
    a,b=(np.fromfile(root/path/'treeline.bin','<f4').reshape(-1,4) for path in (before,after))
    old,new=(set(map(tuple,g)) for g in (a,b))
    assert old.issubset(new) and len(new)==len(b)
    extra=np.array(list(new-old),float)
    assert len(extra)>0
    d=distance(road,extra[:,::2])
    print('prior',len(old),'retained',len(old&new),'added',len(extra),'east of 1125',sum(extra[:,0]>1125))
    print('points',len(road),'nearest sampled road point',round(d.min(),4),'nearest tree',extra[d.argmin()])
    print('road height does not affect this lateral check. Independent full-width clearance in Player events.')
    assert np.max(np.linalg.norm(np.diff(road,axis=0),axis=1))<.251
    assert d.min()>.126+34.0
if __name__=='__main__':survey(*sys.argv[1:])
