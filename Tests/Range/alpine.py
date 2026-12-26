"""Bound terrain changes beneath the fixed long ski course.
Compare Player terrain vertex sets. The original station survey is sampled
every five metres. Inflate the playable half-width by a further 8 m in *both*
axes, then flag even an AABB overlap with a changed triangle for review.
"""
from pathlib import Path
import sys,numpy as np,hashlib
from survey import mesh,root
def main(ref,case):
    base=root/'Evidence'/ref;candidate=root/'Evidence'/case
    for f in ['surface.bin','obstacles.bin']:
        same=(base/f).read_bytes()==(candidate/f).read_bytes()
        print(f,'exact',same)
        assert same
    kind,a,t=next(mesh(base));q,b,u=next(mesh(candidate))
    if kind!=1 or q!=1 or not np.array_equal(t,u) or not np.array_equal(a[:,::2],b[:,::2]):
        raise ValueError('Different triangulation: project onto both grids separately')
    moved=a[:,1]!=b[:,1]
    affected=t[moved[t].any(axis=1)]
    near=b[affected,::2]
    low,high=near.min(axis=1),near.max(axis=1)
    p=root/'Evidence/Headwaters/ski-balance32/spine.csv'
    print('survey',hashlib.sha256(p.read_bytes()).hexdigest())
    spine=np.loadtxt(p,delimiter=',',skiprows=1)
    print('moved vertices',moved.sum(),'triangles',len(affected),'survey points',len(spine))
    assert spine[0,0]==0 and spine[-1,0]==6410 and max(np.diff(spine[:,0]))<=5
    assert np.abs(np.diff(spine[:,[1,3]],axis=0)).max()<5.1
    # Use a conservative square plus 8 m for deflection between samples.
    border=34
    overlaps=0;minimum=1e5
    for station,x,_,z,*_ in spine:
        d=np.maximum(np.maximum(low[:,0]-x,x-high[:,0]),np.maximum(low[:,1]-z,z-high[:,1]))
        minimum=min(minimum,d.min())
        if d.min()<border:
            overlaps+=1
            if overlaps<=3:print('review',station,x,z,d.min())
    print('nearest square bound',round(float(minimum),2),'threshold',border,'overlap count',overlaps)
    assert overlaps==0
if __name__=='__main__':main(*sys.argv[1:])
