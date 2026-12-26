"""Check connected lake and creek rock batches against the five metre heightfield.
A rock above the ground at every vertex still may touch it inside a triangle
or be supported by another rock. These are candidates for visual inspection.
"""
from pathlib import Path
import struct,json,numpy as np,sys
from shore import blocks,root,kinds

def sample(folder):
    with (folder/'surface.bin').open('rb') as f:
        x,z,w,d,h=struct.unpack('<5i',f.read(20))
        grid=np.fromfile(f,'<f4').reshape(d,w)
    def query(v):
        a=(v[:,0]-x)/h;b=(v[:,2]-z)/h
        i=a.astype(int);j=b.astype(int)
        assert i.min()>=0 and i.max()<w-1 and j.min()>=0 and j.max()<d-1
        u=a-i;y=b-j
        return ((1-np.maximum(u,y))*grid[j,i]+np.minimum(u,y)*grid[j+1,i+1]
             +np.maximum(u-y,0)*grid[j,i+1]+np.maximum(y-u,0)*grid[j+1,i])
    return query

def groups(folder):
    ground=sample(folder)
    for k,v,t in blocks(folder):
        if k not in (3,4,6,7):continue
        # Talus.Block appends its own indexed geometry with no shared vertices.
        hi=np.maximum.accumulate(t.max(axis=1))
        lo=np.minimum.accumulate(t.min(axis=1)[::-1])[::-1]
        stop=hi[:-1][hi[:-1]<lo[1:]]+1
        depth=v[:,1]-ground(v)
        previous=0
        for end in np.r_[stop,len(v)]:
            q=v[previous:end]
            assert 20<=len(q)<=36 and len(q)%4==0,(k,len(q))
            centre=q.mean(axis=0)
            size=q.max(axis=0)-q.min(axis=0)
            gap=depth[previous:end]
            yield k,centre,size,gap,q
            previous=end

def audit(folder):
    stats={}
    for k,c,s,g,q in groups(folder):
        key=kinds[k]
        a=stats.setdefault(key,dict(total=0,all_vertices_above=0,candidates=[]))
        a['total']+=1
        if g.min()>0:
            a['all_vertices_above']+=1
            if g.min()>.7 and c[2]<1000:
                a['candidates'].append(dict(centre=c.round(2).tolist(),size=s.round(2).tolist(),gap=round(float(g.min()),2)))
    return stats

if __name__=='__main__':
    folder=root/'Evidence'/sys.argv[1]
    if len(sys.argv)>2:
        items=list(groups(folder))
        for arg in sys.argv[2:]:
            p=np.array(list(map(float,arg.split(','))))
            k,c,s,g,q=min(items,key=lambda item:np.square(item[-1]-p).sum(axis=1).min())
            print(arg,kinds[k],c.round(1),s.round(1),'bottom',g.min().round(1),'top',g.max().round(1))
    else:print(json.dumps(audit(folder),indent=2))
