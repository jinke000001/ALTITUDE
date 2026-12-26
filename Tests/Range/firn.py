"""Cross-sections of actual valley floor and ice, centred on the final timing gate."""
from pathlib import Path
import math, numpy as np, sys
from survey import mesh,root
forward=np.array((.2631174,.9647638))
right=np.array((forward[1],-forward[0]))
origin=np.array((-2261.49,11321.06))
class Floor:
    def __init__(self,v,t,bounds2d=(-3990,-660,10900,14000)):
        v=v.astype('float64')
        tri=v[t]
        bounds=tri[:,:,(0,2)]
        low=bounds.min(axis=1)
        high=bounds.max(axis=1)
        west,east,south,north=bounds2d
        selected=(low[:,0]<east)&(high[:,0]>west)&(low[:,1]<north)&(high[:,1]>south)
        self.low=low[selected];self.high=high[selected]
        self.a,b,c=tri[selected].transpose(1,0,2)
        self.b,self.c=b-self.a,c-self.a
    def __call__(self,xz):
        pick=(self.low[:,0]<=xz[0])&(self.low[:,1]<=xz[1])&(self.high[:,0]>=xz[0])&(self.high[:,1]>=xz[1])
        a,b,c=self.a[pick],self.b[pick],self.c[pick]
        p,q=xz[0]-a[:,0],xz[1]-a[:,2]
        det=b[:,0]*c[:,2]-b[:,2]*c[:,0]
        u=(p*c[:,2]-q*c[:,0])/det;w=(q*b[:,0]-p*b[:,2])/det
        ok=(u>=-1e-7)&(w>=-1e-7)&(u+w<=1.0000001)
        if not ok.any():raise ValueError('Uncovered terrain '+str(xz))
        return max((a[:,1]+u*b[:,1]+w*c[:,1])[ok])
def section(floor):
    offsets=(-680,-510,-370,-240,-120,0,120,240,370,510,680)
    print('station',*offsets)
    for d in (0,60,120,200,300,420,550,680,810,940,1070,1200,1330,1460,1590,1720,1920,2160):
        print(d,*[int(floor(origin+forward*d+right*x)-1375) for x in offsets])
if __name__=='__main__':
    data=mesh(root/'Evidence'/sys.argv[1])
    k,v,t=next(data);assert k==1
    floor=Floor(v,t)
    section(floor)
    glaciers=[(v,t) for k,v,t in data if k==4 and len(v)>12000 and v[:,2].min()>11000]
    if not glaciers:
        print('No continuous glacier');raise SystemExit(2)
    assert len(glaciers)==1
    v,t=glaciers[0]
    a,b,c=v[t].transpose(1,0,2)
    area=np.cross(b-a,c-a)[:,1]
    assert area.min()>.00005
    edge=np.concatenate([t[:,[0,1]],t[:,[1,2]],t[:,[2,0]]])
    segments,number=np.unique(np.sort(edge,axis=1),axis=0,return_counts=True)
    assert number.max()==2
    borders=segments[number==1]
    nodes,degrees=np.unique(borders,return_counts=True)
    assert degrees.min()==degrees.max()==2 and len(v)-len(segments)+len(t)==1
    sample=v[borders][:,0,None,:]+(v[borders][:,1,None,:]-v[borders][:,0,None,:])*np.arange(5)[None,:,None]/5
    deep=[floor(p[[0,2]])-p[1] for p in sample.reshape(-1,3)]
    station=(v[:,[0,2]]-origin)@forward
    print('vertices',len(v),'triangles',len(t),'minimum projected double area',area.min())
    print('edge samples',len(deep),'minimum embedment',min(deep),'nearest station',station.min())
    assert min(deep)>2 and station.min()>10
    # Trace the registered game frame at the same route station, without HUD.
    from PIL import Image
    file=next((root/'Evidence'/sys.argv[1]).glob('r01-*-275308.png'))
    rgb=np.asarray(Image.open(file).convert('RGB'),dtype=np.float32)
    luma=rgb@np.array([.2126,.7152,.0722])
    for tag,(x0,y0,x1,y1) in [('cap',(673,38,1427,412)),('toe',(1290,571,1576,831))]:
        y=luma[y0:y1,x0:x1]
        print(tag,'p05/p50/p95',np.round(np.percentile(y,[5,50,95]),1),'luma>205 fraction',round(float(np.mean(y>205)),4),'local gradient',round(float(np.abs(np.diff(y,axis=0)).mean()),2),'sigma',round(float(y.std()),2))
