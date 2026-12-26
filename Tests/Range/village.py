"""Check wall vertices, rooflines and footings in both Player lighting states."""
import sys,hashlib,json,struct,numpy as np
from footing import root,sample

def read(d,period):
    groups={}
    with (d/f'town-{period}.bin').open('rb') as f:
        assert f.read(4)==b'ZHV1'
        while header:=f.read(12):
            k,n,m=struct.unpack('<3i',header)
            assert 0<k<=3 and k not in groups and n>=0 and m>=0 and m%3==0
            v=np.fromfile(f,'<f4',3*n).reshape(n,3)
            t=np.fromfile(f,'<i4',m)
            assert len(t)==m and np.isfinite(v).all() and (m==0 or 0<=t.min()<=t.max()<n)
            groups[k]=(v,hashlib.sha256(v.tobytes()+t.tobytes()).hexdigest())
    return groups

def lots(d,groups):
    heights=sample(d)
    v=groups[1][0];i=0;homes=[];floors=[]
    while i<len(v):
        base=v[i:i+24]
        height=np.ptp(base[:,1])-8
        assert 2.99<=height<=7.71,(height,i)
        centre=base[:4].mean(axis=0)
        homes.append([float(centre[0]),float(centre[1]-height),float(centre[2])])
        lower=v[i+28:i+32]
        floors.extend(heights(lower)-lower[:,1])
        i+=198+24*(height>5.28)
    assert i==len(v)
    return np.array(homes),np.array(floors)
def compare(d,old=None):
    by={p:read(d,p) for p in ('day','night')}
    result={'run':d.parent.name}
    points={}
    for label,g in by.items():
        h,a=lots(d,g)
        points[label]=h
        result[label]=dict(houses=len(h),window_vertices=len(g[3][0]),walls=g[1][1],details=g[2][1],
            unsupported_base_corners=int((a<-.01).sum()),min_footing_m=round(float(a.min()),4))
    m=np.linalg.norm(points['day'][:,None]-points['night'][None],axis=2).min(axis=1)
    result['same_centres']=int((m<.001).sum())
    result['max_nearest_m']=round(float(m.max()),3)
    result['same_walls']=result['night']['walls']==result['day']['walls']
    if old:result['kept_original_day']=result['day']['walls']==read(old,'day')[1][1]
    return result
if __name__=='__main__':
    store=root/'Evidence'
    result=compare(store/sys.argv[1],store/sys.argv[2] if len(sys.argv)>2 else None)
    print(json.dumps(result))
    assert result.get('kept_original_day',True) and result['same_walls']
    assert not result['day']['unsupported_base_corners'] and result['night']['window_vertices'] and not result['day']['window_vertices']
