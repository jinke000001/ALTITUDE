"""Check the Player's flight contact field against the actual west asphalt."""
import json,struct,sys,numpy as np
from streets import approach,root,sample
def audit(d):
    with (d/'obstacles.bin').open('rb') as f:
        x,z,w,h,step=struct.unpack('<4if',f.read(20))
        field=np.fromfile(f,'<f4').reshape(h,w)
    road=approach(d)
    # Use a 1.3 m inset, more than the half diagonal of a collision cell.
    # Keep all points over the open arch out of this sample.
    c=road.mean(1); left=(road[:,0]-c)/4.98
    u=c[129:-2,None]+left[129:-2,None]*np.arange(-3.6,3.7,.3)[None,:,None]
    v=u.reshape(-1,3)
    i=np.rint((v[:,0]-x)/step).astype(int)
    j=np.rint((v[:,2]-z)/step).astype(int)
    p=np.column_stack([i*step+x,v[:,1],j*step+z])
    floor=np.maximum(field[j,i],sample(d)(p))
    # The winding bend is banked, so the query position and the centre of
    # its 1.5 m cell have different physical surface heights. Check the
    # raster against the real triangles at the same cell centres as Player.
    top=np.full(len(p),-np.inf)
    for row,after in zip(road[125:-1],road[126:]):
        for a,b,c in ((row[0],after[0],after[1]),(row[0],after[1],row[1])):
            r=b-a;s=c-a;area=r[2]*s[0]-r[0]*s[2]
            assert area>0.003
            k=np.flatnonzero((np.abs(p[:,0]-a[0])<12)&(np.abs(p[:,2]-a[2])<12))
            dx,dz=p[k,0]-a[0],p[k,2]-a[2]
            u=(dz*s[0]-dx*s[2])/area; t=(dx*r[2]-dz*r[0])/area
            inside=(u>=-1e-8)&(t>=-1e-8)&(u+t<=1.00000001)
            k=k[inside]
            top[k]=np.maximum(top[k],a[1]+u[inside]*r[1]+t[inside]*s[1])
    assert np.isfinite(top).all()
    missing=top-floor
    river=field[round(-z/step),round(-x/step)]
    return dict(player=d.parent.name,samples=len(v),unique_cells=len(set(zip(i.tolist(),j.tolist()))),
        max_query_depth=round(float(np.maximum(v[:,1]-floor,0.).max()),5),
        below_pavement=int((missing>.0002).sum()),
        max_depth=round(float(np.maximum(missing,0.).max()),4),centre_of_arch_mask=round(float(river),4))
if __name__=='__main__':
    result=audit(root/'Evidence'/sys.argv[1])
    print(json.dumps(result))
    if result['below_pavement'] or result['centre_of_arch_mask']>=57:raise SystemExit(1)
