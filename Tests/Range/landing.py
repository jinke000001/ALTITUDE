"""Sample the actual meadow inside the landing rule and the painted boundary.
The line segments are reconstructed from StoneGate.Field at 0.1.120.
No rendering, motion response or device claim.
"""
from pathlib import Path
import json,numpy as np,sys
from footing import sample,root
from shore import ground

def meadow(folder,prior):
    f=sample(folder)
    foot=np.arange(-42,42.01,.25)
    x,z=np.meshgrid(foot,foot)
    inside=x*x+z*z<=42**2
    p=np.stack((x[inside]-270,65+0*x[inside],z[inside]-165),axis=1)
    dz=p[:,1]-f(p)
    ticks=np.arange(132*16)/16
    ticks=ticks[ticks%11<9]
    def ring(t):
        a=t*np.pi/66
        return np.column_stack([np.cos(a),np.zeros_like(a),np.sin(a)])
    pos=ring(np.floor(ticks))*(1-ticks%1)[:,None]+ring(np.ceil(ticks))*(ticks%1)[:,None]
    lo,hi=40.55,41.98
    stripe=np.vstack([pos*r+[-270,65.135,-165] for r in np.linspace(lo,hi,9)])
    air=stripe[:,1]-f(stripe)
    result=dict(run=folder.parent.name,inside=len(p),below_5cm=int((dz>.05).sum()),
        flat_error_m=round(float(abs(dz).max()),5),paint_samples=len(air),paint_above_30cm=int((air>.3).sum()),
        worst_xz=np.round(stripe[np.argmax(air),::2],3).tolist(),
        legacy_gap_m=np.round([air.min(),air.max()],4).tolist())
    if prior:
        (_,a,i),(_,b,j)=ground(folder),ground(prior)
        assert np.array_equal(i,j) and np.array_equal(a[:,::2],b[:,::2])
        changed=a[:,1]!=b[:,1]
        result.update(changed=int(changed.sum()),max_radius_m=round(float(np.hypot(a[changed,0]+270,a[changed,2]+165).max(initial=0)),3))
    return result

if __name__=="__main__":
    dest=root/'Evidence'
    stats=meadow(dest/sys.argv[1],dest/sys.argv[2] if len(sys.argv)>2 else None)
    print(json.dumps(stats))
    if stats['flat_error_m']>.001 or stats.get('max_radius_m',0)>68: raise SystemExit(1)
