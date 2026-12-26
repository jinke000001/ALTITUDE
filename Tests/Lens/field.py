"""Compare the night approach over the meadow silhouette on consecutive frames.
The small crop follows the true projected landing area. Rain and foliage may
also affect the counts. No inference about monitor frame pacing.
"""
from pathlib import Path
import sys,csv,json,hashlib
import numpy as np
from PIL import Image
root=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(root/'Tests/Range'))
from sight import clip
def measure(v,ref=None):
    folder=root/'Evidence'/v/'afterglow'
    with (folder/'events.tsv').open() as f:
        events=list(csv.DictReader(f,delimiter='\t'))
    poses=[(int(r['frame']),r['value']) for r in events if r['type']=='sight']
    assert len(poses)==88 and np.all(np.diff([p[0] for p in poses])==1)
    assert any(r['type']=='replay-check' and 'same=True' in r['value'] for r in events)
    stamp=hashlib.sha256((folder/'axes.csv').read_bytes()).hexdigest()
    if ref:assert (poses,stamp)==ref
    ys,xs=np.mgrid[-9:10,-80:81]
    pts=[]
    for _,line in poses:
        key,*data=line.split()
        cam=np.array(data,dtype=float)
        x,y,d=clip(cam,np.array([[-270,65.14,-165]]))[0]
        assert d>620
        x=int(round(x*1920));y=int(round(y*1080))
        im=Image.open(folder/key)
        assert im.size==(1920,1080)
        pts.append(np.asarray(im.crop((x-80,y-9,x+81,y+10)).convert('L'),dtype=float))
    values=np.array(pts)
    p=values[:,(xs/80)**2+(ys/9)**2<1]
    change=np.abs(np.diff(p,axis=0))
    result=dict(run=v,frames=len(poses),region_px=p.shape[1],mean=round(float(p.mean()),2),
                lights_above_90_median=float(np.median((p>90).sum(axis=1))),
                large_change_count_per_frame=np.round(np.percentile((change>28).sum(axis=1),[50,95,100]),1).tolist(),
                p99_intensity=round(float(np.percentile(p,99)),1))
    print(json.dumps(result),flush=True)
    return poses,stamp
if __name__=='__main__':
    ref=measure(sys.argv[1])
    for arg in sys.argv[2:]:measure(arg,ref)
