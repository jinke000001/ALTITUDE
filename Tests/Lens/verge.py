"""Fixed 1080p samples on the outside shoulder below three right-hand chevrons.
Keep the barrier dark; remove the black horizontal shelf just outside the paint.
The polygon labels are manual, so require an exactly matching pose and route.
"""
import sys,csv,json
from pathlib import Path
from PIL import Image, ImageDraw
from hashlib import sha256
import numpy as np
root=Path(__file__).resolve().parents[2]/'Evidence'

# x,y of the crop; polygon inside the shelf. Avoid signposts, rock and paint.
samples={
    8:(1314,465,[(112,148),(184,167),(305,207),(334,226),(360,273),(282,242),(119,176)]),
    12:(1185,407,[(201,197),(280,218),(342,243),(386,290),(331,274),(197,215)]),
    21:(1314,427,[(203,208),(309,234),(434,284),(486,313),(499,338),(427,336),(229,249),(199,237)])
}

def inspect(v,base):
    folder=root/v/'verge'
    with (folder/'events.tsv').open() as f: records=list(csv.DictReader(f,delimiter='\t'))
    assert any(r['type']=='replay-check' and 'same=True' in r['value'] for r in records)
    poses=[(r['frame'],r['value']) for r in records if r['type']=='sight']
    assert len(poses)==41
    stamp=sha256((folder/'axes.csv').read_bytes()).hexdigest()
    if base:assert (stamp,poses)==base,'input or camera mismatch'
    report={}
    for i,(dx,dy,area) in samples.items():
        frame,event=poses[i]
        name=event.split()[0]
        assert name.startswith('r01-%03d-'%i)
        im=Image.open(folder/name)
        assert im.size==(1920,1080)
        im=im.convert('L').crop((dx,dy,dx+600,dy+360))
        mask=Image.new('L',im.size)
        ImageDraw.Draw(mask).polygon(area,fill=1)
        px=np.asarray(im)[np.asarray(mask)>0]
        report[i]=dict(frame=frame,area=len(px),p10_p50_p90=np.percentile(px,[10,50,90]).tolist(),
                       below_24=round(100*float((px<24).mean()),2),std=round(float(px.std()),1))
    print(json.dumps(dict(run=v,stations=len(poses),axes=stamp[:12],shoulder=report)))
    return stamp,poses

if __name__=='__main__':
    control=inspect(sys.argv[1],None)
    for v in sys.argv[2:]:inspect(v,control)
