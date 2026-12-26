"""Project the actual horizon triangles into recorded Player lenses.
Only terrain is sampled. Sprites, snow carpets, actors, buildings and the road
are excluded, so this cannot certify actual line-of-sight or pixel visibility.
"""
from pathlib import Path
import numpy as np,sys,csv
from survey import root,mesh

def lens(folder,key):
    with (folder/'events.tsv').open() as f:
        for row in csv.DictReader(f,delimiter='\t'):
            if row['type']=='sight' and row['value'].startswith(key):
                a=row['value'].split()
                assert len(a)==13
                return a[0],np.array(a[1:],dtype=float)
    raise ValueError(str(folder)+' missing '+key)

def clip(eye,v):
    p,f,u=eye[:3],eye[3:6],eye[6:9]
    right=np.cross(u,f)
    size,ratio,far=eye[9:]
    axes=np.column_stack((right,u,f))
    assert np.abs(axes.T@axes-np.eye(3)).max()<1e-5
    xy=(v-p)@axes
    z=xy[:,2]
    w=(np.maximum(z,.01)*np.tan(np.deg2rad(size/2)) if size>0 else -size)
    xy[:,0]=.5+.5*xy[:,0]/(w*ratio)
    xy[:,1]=.5-.5*xy[:,1]/w
    return xy

def outline(eye,v,t,samples=360):
    # All triangle edges overlap the same set of horizontal sample coordinates.
    xy=clip(eye,v)
    x,y,z=xy[t].transpose(2,0,1)
    keep=(z.min(axis=1)>0)&(z.max(axis=1)<eye[-1])&(x.max(axis=1)>=0)&(x.min(axis=1)<1)&(y.min(axis=1)<.84)
    t=t[keep]
    i=t.ravel();j=t[:,[1,2,0]].ravel()
    left=np.minimum(xy[i,0],xy[j,0]);right=np.maximum(xy[i,0],xy[j,0])
    a=np.ceil(np.clip(left*samples-.5,0,samples)).astype(int)
    b=np.ceil(np.clip(right*samples-.5,0,samples)).astype(int)
    ids=np.repeat(np.arange(len(i)),b-a)
    col=np.arange(len(ids))-np.repeat(np.cumsum(b-a)-b,b-a)
    i=i[ids];j=j[ids]
    fraction=((col+.5)/samples-xy[i,0])/(xy[j,0]-xy[i,0])
    h=xy[i,1]+fraction*(xy[j,1]-xy[i,1])
    floor=np.full(samples,1.0);np.minimum.at(floor,col,h)
    sel=h==floor[col]
    indices=col[sel]
    i=i[sel];j=j[sel];alpha=fraction[sel]
    if eye[9]>0:alpha=alpha*xy[i,2]/((1-alpha)*xy[j,2]+alpha*xy[i,2])
    coords=np.full((samples,3),np.nan)
    coords[indices]=v[i]+(v[j]-v[i])*alpha[:,None]
    return np.column_stack(((np.arange(samples)+.5)/samples,floor,coords))

def project(session,out):
    k,v,t=next(mesh(root/'Evidence'/session/'basin'));assert k==1
    out.mkdir(parents=True,exist_ok=False)
    for folder,indices in [('dusk',[0,1,2,11,24,31]),('horizon',[0,2,7,10,13,18,22]),('ski',[0,9,14])]:
        for j in indices:
            tag=f'{folder}-{j:03}'
            name,eye=lens(root/'Evidence'/session/folder,f'r01-{j:03}-')
            trace=outline(eye,v,t)
            np.savetxt(out/(tag+'.csv'),trace,fmt='%.6f',delimiter=',',header='u,v,x,y,z')
            print(tag,name, np.round(eye[:3]).astype(int), np.round(trace[::40,1],2))
    name,eye=lens(root/'Evidence'/session/'wide','ui-003-')
    with (root/'Evidence'/session/'basin'/'fly.csv').open() as f:
        pos=np.array([[float(r[k]) for k in ['x','y','z']] for r in csv.DictReader(f)])
    track=clip(eye,pos)
    print(name,'observed flight trace screen bounds',track.min(axis=0),track.max(axis=0))
    assert track[:,2].min()>0 and track[:,2].max()<eye[-1]
    np.savetxt(out/'flight.csv',track[::60],fmt='%.6f',delimiter=',',header='u,v,depth')

if __name__=='__main__':project(sys.argv[1],root/'Evidence/Range'/sys.argv[2])
