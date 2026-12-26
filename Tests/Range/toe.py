"""Measure effective ground beneath shoulder extensions and compare fixed tracks.
Grid samples are centres only. Air tests use complete in-game clearance records.
"""
import numpy as np, struct, sys, json
from pathlib import Path
from flight import check
root=Path(__file__).resolve().parents[2]/'Evidence'
def grid(d,field):
    src=d/'basin'/(field+'.bin')
    with src.open('rb') as f:
        x,z,w,h,step=struct.unpack('<iiii'+('i' if field=='surface' else 'f'),f.read(20))
        return x,z,step,np.fromfile(f,'<f4').reshape(h,w)
def compare(a,b,runs):
    x0,z0,h0,y0=grid(a,'surface')
    x,z,h,y=grid(a,'obstacles')
    x1,z1,h1,y1=grid(b,'surface')
    x2,z2,h2,y2=grid(b,'obstacles')
    assert (x0,z0,h0)==(x1,z1,h1) and np.array_equal(y0,y1)
    assert (x,z,h)==(x2,z2,h2) and y.shape==y2.shape and np.isfinite(y2).all()
    k,l=np.nonzero(y!=y2)
    xx=x+l*h
    zz=z+k*h
    # Valley.Triangle interpolation. The zero in a sparse object layer means
    # no object recorded; the terrain still contributes to the final height.
    A=(xx-x0)/h0;B=(zz-z0)/h0
    i=A.astype(int);j=B.astype(int)
    assert (i>=0).all() and (i+1<y0.shape[1]).all() and (j>=0).all() and (j+1<y0.shape[0]).all()
    u=A-i;v=B-j
    bed=(1-np.maximum(u,v))*y0[j,i]+np.minimum(u,v)*y0[j+1,i+1]+np.maximum(u-v,0)*y0[j,i+1]+np.maximum(v-u,0)*y0[j+1,i]
    old=np.maximum(bed,y[k,l])
    new=np.maximum(bed,y2[k,l])
    delta=new-old
    stats=dict(surface='same',cells=len(xx),effective_1cm=int((abs(delta)>.01).sum()),
               min_change=round(float(delta.min(initial=0)),4),max_change=round(float(delta.max(initial=0)),4),flights={})
    for run in runs:
        z=check(a/run,b/run)
        assert z['match'],z
        assert all('replay-check\tsame=True' in (s/run/'events.tsv').read_text() for s in (a,b))
        xyz=np.loadtxt(b/run/'fly.csv',delimiter=',',skiprows=1,usecols=(3,4,5))
        dist=1e8
        if len(xx):
            keep=(xyz[:,0]>=xx.min()-1200)&(xyz[:,0]<=xx.max()+1200)&(xyz[:,2]>=zz.min()-1200)&(xyz[:,2]<=zz.max()+1200)
            p=xyz[keep]
            for start in range(0,len(p),1024):
                q=p[start:start+1024]
                dist=min(dist,float(np.sqrt(((q[:,0:1]-xx)**2+(q[:,2:3]-zz)**2).min())))
        stats['flights'][run]=dict(ticks=z['ticks'],nearest_changed_cell_xz=round(dist,2) if dist<=1200 else None)
    return stats
if __name__=='__main__':
    print(json.dumps(compare(root/sys.argv[1],root/sys.argv[2],sys.argv[3:]),indent=2))
