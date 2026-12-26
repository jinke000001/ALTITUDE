"""Profile the indexed Mac horizon using vertices and triangle slopes in world metres."""
from pathlib import Path
import numpy as np, struct, sys, json

root=Path(__file__).resolve().parents[2]
def mesh(folder):
    with (folder/'river-triangles.bin').open('rb') as f:
        assert f.read(4)==b'ZHY1'
        while data:=f.read(12):
            k,n,t=struct.unpack('<3i',data)
            v=np.fromfile(f,'<f4',n*3).reshape((-1,3))
            tri=np.fromfile(f,'<i4',t).reshape((-1,3))
            yield k,v,tri

def analyze(folder,out):
    out.mkdir(exist_ok=False,parents=True)
    k,v,tri=next(mesh(folder));assert k==1
    a,b,c=(v[tri[:,k]] for k in range(3))
    centre=(a+b+c)/3
    x,y,z=centre.T
    area=np.cross(b-a,c-a)
    slope=np.hypot(area[:,0],area[:,2])/np.maximum(1e-5,abs(area[:,1]))
    table={}
    for name,w in [('north',(x>-4100)&(x<600)&(z>4340)&(z<11780)),
                  ('corner',(x>-3500)&(x<450)&(z>4520)&(z<6590)),
                  ('ice',(x>-3700)&(x<-1200)&(z>9640)&(z<11770)),
                  ('ski',(x>-6380)&(x<-850)&(z>2150)&(z<4240)),
                  ('west',(x>-7370)&(x<-1125)&(z>780)&(z<5280)),
                  ('east',(x>800)&(x<5500)&(z>-960)&(z<5650))]:
        ids=np.flatnonzero(w)
        ix=ids[np.argsort(slope[ids])[::-1]]
        high=ix[:100]
        np.savetxt(out/(name+'.csv'),np.column_stack([centre[high],slope[high],area[high,1]*.5]),fmt='%.3f',header='x,y,z,grade,area',delimiter=',')
        data={'tris':len(ix),'quantile':np.quantile(slope[ix],[.5,.9,.99,.999,1]).round(3).tolist(),
          'over200':int((slope[ix]>2).sum()),'over300':int((slope[ix]>3).sum()),
          'over500':int((slope[ix]>5).sum()),'crest':float(y[ix].max()),
          'worst':centre[high[0]].round(1).tolist()}
        print(name,data)
        table[name]=data
    # Regular bins of observed elevation ranges for defects visible from the last gates.
    with (out/'grid.txt').open('x') as f:
        print('Z / X',*range(-4250,1250,250),file=f)
        for row in range(4200,14600,200):
            band=(z>=row)&(z<row+200)
            print(row,*[int(max(y[band&(x>=col)&(x<col+250)],default=-1)) for col in range(-4250,1250,250)],file=f)
    table['vertices']=len(v);table['indices']=tri.size
    (out/'survey.json').write_text(json.dumps(table,indent=2)+'\n')

if __name__=='__main__':analyze(root/'Evidence'/sys.argv[1],root/'Evidence/Range'/sys.argv[2])
