"""Locate the navigation stations from the exported final mesh.
Map checks use projected coordinates only and do not assert IMGUI visibility.
"""
import csv,sys
import numpy as np
from survey import mesh,root
from sight import lens,clip
from pathlib import Path

def run(version,require_radar=False):
    expected=visible=0
    flight=root/'Evidence'/version
    data=list(mesh(flight/'sunward'))
    cutoff=max(i for i,(k,v,t) in enumerate(data) if k==4 and len(v)>12000 and v[:,2].min()>11000)
    tri=data[cutoff+1:]
    assert len(tri) in (6,9) and all(k==4 for k,*_ in tri)
    groups=len(tri)//3
    boxes=[]
    for i in range(3):
        v=np.concatenate([a for _,a,_ in tri[i*groups:(i+1)*groups]])
        lo,hi=v.min(axis=0),v.max(axis=0)
        print(f'object {i} {len(v)} vertices',lo.round(2),hi.round(2))
        boxes.append((lo,hi))
    order=np.argsort(np.array([b[1][1]-b[0][1] for b in boxes]))
    flag=order[-1]
    print('radar index',flag)
    for job in ('sunward','inlet'):
        folder=flight/job
        with (folder/'fly.csv').open() as f:
            route=np.array([[float(row[k]) for k in ('x','y','z')] for row in csv.DictReader(f)])
        for j,(lo,hi) in enumerate(boxes):
            delta=np.maximum(np.maximum(lo-route,route-hi),0)
            # Conservative distance to entire rectangular envelope, not mesh centre.
            gap=np.linalg.norm(delta[:,[0,2]],axis=1)
            print(job,j,'lateral minimum',gap.min().round(2),'tick',np.argmin(gap))
            assert gap.min()>60
        print('station  x/y/height normalized by viewport  (projected only)')
        with (folder/'events.tsv').open() as f:
            for row in csv.DictReader(f,delimiter='\t'):
                if row['type']!='shot':continue
                name,station=row['value'].split()
                _,eye=lens(folder,name)
                coord=[]
                for j,(lo,hi) in enumerate(boxes):
                    beacon=tri[(j+1)*groups-1][1].mean(axis=0)
                    start=beacon.copy();start[1]=lo[1]+4
                    u,v,z=clip(eye,np.array([beacon,start])).T
                    if j==flag and job=='sunward' and 6870<float(station)<7310:
                        expected+=1
                        if z[0]>1 and .05<u[0]<.95 and .12<v[0]<.80 and v[1]-v[0]>.055:visible+=1
                    coord.append(f'{u[0]:.2f},{v[0]:.2f},{v[1]-v[0]:.2f}' if z[0]>1 and 0<=u[0]<=1 and 0<=v[0]<=1 else '---')
                print(round(float(station)),*coord)
    # Recorded waypoints in the historical gate table, independent of rendered lines.
    _,eye=lens(flight/'wide','ui-003-')
    track=np.array([[0,23,0],[-18,259,1620],[-1467.128,769.508,5456.809],
          [-2489.112,710.636,5207.547],[-2261.4,1445,11321]])
    for width,height in [(1920,1080),(3024,1900)]:
        scale=min(width/1920,height/1080)
        cam=eye.copy();ratio=width/height;cam[10]=ratio
        cam[9]*=max(1,(16/9)/ratio)
        labels=clip(cam,track)[:,:2]*[width/scale,height/scale]
        rectangles=[]
        for (x,y),dx,dy,n in zip(labels,(81,-105,86,-79,94),(-50,15,-65,-33,20),(3,4,4,4,4)):
            w=n*22+33
            if dx>0 and x+dx+w>width/scale-36:dx=-dx
            a=np.clip(x+dx-(w if dx<0 else 0),24,width/scale-24-w)
            b=np.clip(y+dy,50,height/scale-64)-22
            for l,t,r,g in rectangles:assert a+w<l or r<a or b+44<t or g<b
            rectangles.append((a,b,a+w,b+44))
        print(width,height,'projected map labels',np.round(np.array(rectangles)*scale).astype(int))
    print('high-line cue, radar in frame',visible,'/',expected)
    if require_radar:assert visible==expected and expected>=5,'station outside selection window'
if __name__=='__main__':run(sys.argv[1],'--check' in sys.argv)
