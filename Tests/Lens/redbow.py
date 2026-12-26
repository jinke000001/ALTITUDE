"""Redbow silhouette through the opening corner in a real 1080p capture.
'lit' only locates warm pixels around the near arch. It can include nearby
reflectors. 'terrain' checks the central survey only, never trees or rail.
"""
from pathlib import Path
import json,sys,csv
import numpy as np
from PIL import Image
root=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(root/'Tests/Range'))
from sight import lens, clip
from footing import sample
x=np.linspace(-119,119,239)
bow=np.stack([x,57.8-36*(x/119)**2,x*0-6.11],axis=1)

def measure(path,filename,ground):
    name,eye=lens(path,filename)
    assert name==filename
    with Image.open(path/name) as f:
        assert f.size==(1920,1080)
        rgb=np.asarray(f)
    proj=clip(eye,bow)
    i,j=(proj[:,:2]*[1920,1080]).T.astype(int)
    visible=(proj[:,2]>0)&(i>=3)&(i<1917)&(j>=3)&(j<1077)
    row,col=np.mgrid[-2:3,-2:3]
    px=rgb[j[visible,None]+row.ravel(),i[visible,None]+col.ravel(),:3].astype(int)
    r,g,b=px.transpose(2,0,1)
    lit=(((r-b)>39)&((r-g)>26)&(r>=90)).any(axis=1)
    detail=dict(shot=name,in_view=int(visible.sum()),lit=int(lit.sum()),
                near=int(lit[x[visible]>0].sum()),far=int(lit[x[visible]<0].sum()),
                centre=proj[119,:2].round(3).tolist(),span_px=int(i.max()-i.min()))
    if ground:
        ray=eye[:3]+np.linspace(.018,.996,710)[None,:,None]*(bow-eye[:3])[:,None,:]
        y=ground(ray.reshape(-1,3)).reshape(ray.shape[:2])
        above=(ray[:,:,1]-y).min(axis=1)
        detail.update(terrain=int((above<0).sum()),blocked_at=round(float(x[above<0].min()),1) if (above<0).any() else None,
                      worst_m=round(float(above.min()),2))
    return detail

def run(folder):
    d=root/'Evidence'/folder
    ground=sample(d) if (d/'surface.bin').is_file() else None
    with (d/'events.tsv').open() as f:
        events=list(csv.DictReader(f,delimiter='\t'))
    assert sum(r['type']=='replay-check' and 'same=True' in r['value'] for r in events)==1
    detail=[]
    for r in events:
        if r['type']!='shot':continue
        filename,at=r['value'].split()
        if float(at)>48:continue
        report=measure(d,filename,ground)
        detail.append(dict(report,metres=float(at)))
    assert len(detail)>=4 and detail[0]['metres']<1
    return dict(folder=folder,arch_m=int(x[-1]-x[0]),observations=detail)
if __name__=='__main__':
    for p in sys.argv[1:]:print(json.dumps(run(p),allow_nan=False))
