"""Survey the exact daytime player geometry. Does not include decals, actors,
bridge, cuttings, the occluding part of each leaf texture or fine water ripples.
Use 'sample' to trace normalized screenshot coordinates back to terrain groups
and 'wet' to find trunks emerging through an exposed sheet of water.
"""
from pathlib import Path
import numpy as np, csv, json, sys, struct, argparse
from sight import lens,clip,root

kinds=['none','horizon','lake','shore','rapids','creek','creek-bank','saddle','land']
def ground(folder):
    # Survey() is the central 5 m grid in Valley.Patch. Shore type 1 is
    # Horizon(), the surrounding rings only. Match Geometry.Q's exact diagonal.
    with (folder/'surface.bin').open('rb') as f:
        x,z,w,d,h=struct.unpack('<5i',f.read(20))
        y=np.fromfile(f,'<f4').reshape(d,w)
    assert w>1 and d>1 and h>0 and np.isfinite(y).all()
    xx,zz=np.meshgrid(x+h*np.arange(w),z+h*np.arange(d))
    v=np.column_stack((xx.ravel(),y.ravel(),zz.ravel()))
    k=np.arange(w*d,dtype=np.int32).reshape(d,w)[1:,1:].ravel()
    t=np.stack((k-w-1,k-1,k,k-w-1,k,k-w),axis=1).reshape(-1,3)
    return 8,v,t

def blocks(folder):
    yield ground(folder)
    with (folder/'shore.bin').open('rb') as f:
        if f.read(4)!=b'ZHS1':raise ValueError('unknown shore data')
        while head:=f.read(12):
            k,n,t=struct.unpack('<3i',head)
            assert 0<k<len(kinds) and n>=0 and t>=0 and t%3==0
            v=np.fromfile(f,'<f4',n*3).reshape(n,3)
            tri=np.fromfile(f,'<i4',t).reshape(-1,3)
            assert tri.size==t and np.isfinite(v).all()
            if t:
                assert tri.min()>=0 and tri.max()<n
                yield k,v,tri

def forest(folder):
    with (folder/'shore-trees.tsv').open() as f:
        rows=list(csv.DictReader(f,delimiter='\t'))
    v=np.array([[float(r[k]) for k in ['x','y','z','h']] for r in rows])
    assert np.isfinite(v).all() and v[:,3].min()>0
    return [r['batch'] for r in rows], v

def intersect(q,points):
    # For every triangle q[i,0:3,:] find the height at points[i,:2].
    a=q[:,0]
    b=q[:,1]-a
    c=q[:,2]-a
    uv=points-a[:,:2]
    d=b[:,0]*c[:,1]-b[:,1]*c[:,0]
    ok=abs(d)>1e-12
    d=np.where(ok,d,1.)
    u=(uv[:,0]*c[:,1]-uv[:,1]*c[:,0])/d
    v=(b[:,0]*uv[:,1]-b[:,1]*uv[:,0])/d
    ok &= (u>=-1e-6)&(v>=-1e-6)&(u+v<=1+1e-6)
    return ok, np.column_stack((1-u-v,u,v))

def sample(folder,key,pixels,sz):
    name,eye=lens(folder,key)
    print(name)
    pts=np.array(pixels)/np.array(sz)
    assert (pts>=0).all() and (pts<=1).all() and eye[9]>0
    best=[(1e9,'sky',None) for p in pts]
    count={}
    for k,v,t in blocks(folder):
        num=count.get(k,0)
        count[k]=num+1
        xy=clip(eye,v)
        tri=xy[t]
        low,high=tri.min(axis=1),tri.max(axis=1)
        front=(low[:,2]>.2)&(low[:,2]<eye[11])
        for i,p in enumerate(pts):
            idx=np.flatnonzero(front&(low[:,0]<=p[0])&(low[:,1]<=p[1])&(high[:,0]>=p[0])&(high[:,1]>=p[1]))
            if not len(idx): continue
            ok,w=intersect(tri[idx],p)
            if not ok.any(): continue
            linear=w[ok]/tri[idx[ok],:,2]
            depth=1./linear.sum(axis=1)
            a=np.argmin(depth)
            if depth[a]>=best[i][0]:continue
            pos=(linear[a]*depth[a])@v[t[idx[ok][a]]]
            best[i]=(depth[a],kinds[k]+' '+str(num),pos.round(2).tolist())
    labels,r=forest(folder)
    base=r[:,:3]
    tip=base+np.array([0,1,0])*r[:,3:4]
    projection=clip(eye,(base+tip)*.5)
    foot,top=clip(eye,base),clip(eye,tip)
    extent=abs(top[:,1]-foot[:,1])
    for pt,p,(d,s,pos) in zip(pixels,pts,best):
        delta=(projection[:,:2]-p)*[eye[10],1]
        around=(np.square(delta/[.41,.57]).sum(axis=1)<=extent*extent)&(foot[:,2]>1)&(top[:,2]>1)&(projection[:,2]<d+6)
        print(*pt,s,pos,'near trees',int(around.sum()))
        for i in np.flatnonzero(around)[:5]:print('   ',labels[i],r[i].round(2).tolist())

def height(points,chunks):
    # Sparse vertical intersection. Walk point and triangle indices sorted by
    # Z to avoid the product of tree count and triangle count.
    order=np.argsort(points[:,2])
    z=points[order,2]
    h=np.full(len(points),-1e9)
    for k,v,t in chunks:
        q=v[t][:,:,[0,2,1]]
        start=np.searchsorted(z,q[:,:,1].min(axis=1))
        end=np.searchsorted(z,q[:,:,1].max(axis=1),side='right')
        n=end-start
        hits=np.repeat(np.arange(len(n)),n)
        if not len(hits):continue
        pi=order[np.arange(len(hits))+np.repeat(end-n.cumsum(),n)]
        low,high=q[:,:,0].min(axis=1),q[:,:,0].max(axis=1)
        keep=(points[pi,0]>=low[hits])&(points[pi,0]<=high[hits])
        a,b=hits[keep],pi[keep]
        valid,weights=intersect(q[a].astype(float),points[b][:,[0,2]])
        np.maximum.at(h,b[valid],(q[a[valid],:,2]*weights[valid]).sum(axis=1))
    return h

def wet(folder):
    label,p=forest(folder)
    allmesh=list(blocks(folder))
    water=height(p,(m for m in allmesh if m[0] in (2,5)))
    ix=np.flatnonzero(water>p[:,1]-.2)
    ground=height(p[ix],(m for m in allmesh if m[0] not in (2,5)))
    # Root beneath exposed water with at least 1/8 of the canopy in open air.
    bad=ix[(ground<water[ix]-.10)&(p[ix,1]+p[ix,3]*.875>water[ix])]
    return dict(trees=len(p),crossings=len(ix),exposed=len(bad),
                roots=[dict(batch=label[j],point=p[j,:3].round(2).tolist(),height=round(p[j,3],2),
                            water=round(water[j],2)) for j in bad])
if __name__=='__main__':
    arg=argparse.ArgumentParser()
    arg.add_argument('session')
    arg.add_argument('--lens')
    arg.add_argument('--size',default='1920,1080')
    arg.add_argument('--pixel',nargs='+',default=[])
    a=arg.parse_args()
    pair=lambda s:[float(c) for c in s.split(',')]
    folder=root/'Evidence'/a.session
    if a.lens:
        assert a.pixel
        sample(folder,a.lens,[pair(q) for q in a.pixel],pair(a.size))
    else:print(json.dumps(wet(folder),ensure_ascii=False,indent=2))
