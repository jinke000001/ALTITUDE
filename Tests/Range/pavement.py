"""Probe exact Player collision calls across and along the rendered rally road.
The bridge's hollow structure has its own 3D collision. Count the surface
height field only on solid highway and the unobstructed centre of the arch.
"""
from streets import approach,root
import json,numpy as np,struct,sys
def pass_check(d):
    with (d/'flight-pass.bin').open('rb') as f:
        assert f.read(4)==b'ZHR1'
        n,m=struct.unpack('<2i',f.read(8))
        assert n==67 and m==23
        x=np.fromfile(f,'<f4',m).astype(float)
        assert np.all(np.diff(x)>0) and np.allclose(x,-x[::-1]) and x[-1]>4.978
        rows=np.fromfile(f,'<f4').reshape(25540,m,4).astype(float)
        assert np.isfinite(rows).all()
    # East Pass is 12.77 km long. The distant sections are well outside
    # both flight regions. Report those too without treating distant LOD
    # heights as what a pilot can fly through. Include 20 m for wing tips.
    delta=rows[:,:,1]-rows[:,:,3]
    def measure(mask):
        grid=np.where(mask,delta,-np.inf)
        i,j=np.unravel_index(np.argmax(grid),grid.shape)
        return dict(queries=int(mask.sum()),below_mm=int((grid>.001).sum()),below_4cm=int((grid>.04).sum()),
            below_metre=int((grid>1.).sum()),depth=round(float(grid[i,j]),6),s=i.item()*.5-80.,
            x=round(float(x[j]),4),peak_above=round(float(-delta[mask].min()),4))
    reachable=rows[:,:,0]<=1320
    near=measure(reachable)
    assert near['queries']>44000
    near['east_of_all_flight_bounds']=measure(~reachable)
    return near
def audit(d):
    with (d/'flight-road.bin').open('rb') as f:
        assert f.read(4)==b'ZHR1'
        n,m=struct.unpack('<2i',f.read(8))
        assert n==13 and m==23
        x=np.fromfile(f,'<f4',m).astype(float)
        assert np.all(np.diff(x)>0) and np.allclose(x,-x[::-1]) and x[-1]>4.978
        rows=np.fromfile(f,'<f4').reshape(n*800,m,4).astype(float)
        assert np.isfinite(rows).all()
    s=np.arange(len(rows),dtype=float)/5.-80.
    deck=approach(d)
    # Independent reconstruction of both triangles throughout the west bend.
    v=(x+4.98)/9.96
    mx=0
    for j in range(4):
        u=j*.25
        A=deck[:-1,0,None];B=deck[1:,0,None];C=deck[1:,1,None];D=deck[:-1,1,None]
        ref=A*(1-np.maximum(u,v[:,None]))+B*np.maximum(0,u-v[:,None])+C*np.minimum(u,v[:,None])+D*np.maximum(0,v[:,None]-u)
        mx=max(mx,float(np.abs(ref-rows[8800+j::4,:,:3]).max()))
    assert mx<.00013,mx
    delta=rows[:,:,1]-rows[:,:,3]
    def summary(mask,edge=0):
        grid=mask[:,None]&(np.abs(x)>=edge)
        z=np.where(grid,delta,-np.inf)
        i,j=np.unravel_index(np.argmax(z),z.shape)
        return dict(queries=int(grid.sum()),below_mm=int((z>.001).sum()),below_4cm=int((z>.04).sum()),
            below_metre=int((z>1).sum()),depth=round(float(z[i,j]),6),s=s[i].item(),x=round(float(x[j]),4))
    cross=(s==1963)
    edge=float(delta[cross,np.isclose(x,4.3)].item())
    solid=(s<1480)|(s>=1776)
    arch=(s>1608)&(s<1648)
    return dict(player=d.parent.name,queries=int(delta.size),geometry_error_m=mx,
        main=summary(solid),east=summary(s<1480),west=summary(s>=1776),edge=summary(solid,3.79),
        arch_min_gap=float(np.min(delta[arch])),s1963_x4_3=edge)
if __name__=='__main__':
    out=audit(root/'Evidence'/sys.argv[1])
    if (root/'Evidence'/sys.argv[1]/'flight-pass.bin').is_file():out["pass"]=pass_check(root/'Evidence'/sys.argv[1])
    print(json.dumps(out))
    assert not out['main']['below_mm'] and out['arch_min_gap']>20
    assert not out.get('pass',{}).get('below_mm',0)
