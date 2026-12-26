"""Cross-check the imported fixed wing, not the collision proxies.
Under the East Pass test only, world XYZ is converted from FBX span, forward,
up using the logged velocity. The visible airframe is level in bank. Tests do
not extrapolate through a reset or infer a flight time from rendering cadence.
"""
import numpy as np
from pathlib import Path
import json,struct,sys,csv,zlib,hashlib
from wingtip import profile,root

def body():
    path=root/'Assets/Altitude/Resources/Actors/Scout.fbx'
    raw=path.read_bytes()
    block=-1
    while True:
        block=raw.find(b'\x08Verticesd',block+1)
        assert block>=0,"mesh not present"
        n,c,m=struct.unpack_from('<iii',raw,block+10)
        if n<30000:continue
        data=raw[block+22:block+22+m]
        mesh=np.frombuffer(zlib.decompress(data) if c else data,'<f8').reshape(-1,3)
        assert len(mesh)*3==n and 5.39<mesh[:,0].max()<5.43
        return mesh,hashlib.sha256(raw).hexdigest()

def flight(folder):
    row=np.genfromtxt(folder/'fly.csv',delimiter=',',names=True)
    hits=np.flatnonzero((row['flags'].astype(int)&8)>0)
    n=hits[0]+1 if len(hits) else len(row)
    assert len(hits)<=1 and np.max(abs(row['bank'][:n]))<1e-6
    if hits.size:assert row['flags'][n].astype(int)&1
    p=np.array([row[k][:n] for k in ('x','y','z')]).T
    norm=lambda u:u/np.linalg.norm(u,axis=1,keepdims=True)
    front=norm(np.array([row[k][:n] for k in ('vx','vy','vz')]).T)
    right=norm(np.cross(np.array([0.,1.,0.]),front))
    return p,np.stack([right,front,np.cross(front,right)],axis=1),bool(hits.size)

def surfaces(folder):
    faces=profile(folder)
    a,b,c=faces.transpose(1,0,2)
    u=b-a;v=c-a
    normal=np.cross(u,v)
    idx=normal[:,1]>.00005
    return faces[idx],normal[idx]/np.linalg.norm(normal[idx],axis=1,keepdims=True)

def gap(faces,normals,points):
    # For every sample compute vertical clearance above actual triangles.
    # A negative value is a wing vertex below the rock surface. For a
    # sloping face also report the amount projected on the face normal.
    low,high=points.min(axis=0),points.max(axis=0)
    chosen=(faces.max(axis=1)[:,[0,2]]>=low[[0,2]]-.001).all(axis=1)&(faces.min(axis=1)[:,[0,2]]<=high[[0,2]]+.001).all(axis=1)
    if not chosen.any():return [np.inf,np.inf,-1]
    a,b,c=faces[chosen].transpose(1,0,2)
    norm=normals[chosen]
    u=b-a;v=c-a
    area=u[:,2]*v[:,0]-u[:,0]*v[:,2]
    dx=points[:,None,0]-a[None,:,0]
    dz=points[:,None,2]-a[None,:,2]
    s=(dz*v[:,0]-dx*v[:,2])/area
    t=(dx*u[:,2]-dz*u[:,0])/area
    pt,f=np.nonzero((s>=-1.e-6)&(t>=-1.e-6)&(s+t<=1.000001))
    if not len(pt):return [np.inf,np.inf,-1]
    g=points[pt,1]-(a[f,1]+s[pt,f]*u[f,1]+t[pt,f]*v[f,1])
    k=g.argmin()
    return [float(g[k]),float(g[k]*norm[f[k],1]),int(pt[k])]

def minima(folder,body,side):
    p,basis,hit=flight(folder)
    span=body[:,0]*side
    wing=body[span>=2]
    mats=surfaces(folder)
    results=[]
    for i in range(len(p)):
        results.append(gap(*mats,p[i]+wing@basis[i]))
    at=int(np.argmin([r[0] for r in results]))
    y,normal,vertex=results[at]
    first=next((i for i,q in enumerate(results) if q[0]<=0),None)
    note=lambda n:round(n,5) if np.isfinite(n) else None
    return dict(label=folder.name,side=side,vertices=len(wing),hit=len(p)-1 if hit else None,first=first,
                closest=at,vertical=note(y),normal=note(normal),
                previous_y=note(results[-2][0]),min_vertex=wing[vertex].round(4).tolist() if vertex>=0 else None)

if __name__=="__main__":
    mesh,digest=body()
    print(json.dumps(dict(scout=digest,body=len(mesh))))
    for name in sys.argv[2:]:
        side=-1 if name.startswith('-') else 1
        path=root/'Evidence'/sys.argv[1]/('seam-'+name.lstrip('-'))
        print(json.dumps(minima(path,mesh,side)),flush=True)
