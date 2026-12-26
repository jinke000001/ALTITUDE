"""Compare per-frame world-space pitch and angular velocity in actual Player reads.
Does not infer real-time frame rate from the synthetic replay clock.
"""
import numpy as np, csv, json, sys
from hashlib import sha256
from pathlib import Path
root=Path(__file__).resolve().parents[2]/'Evidence'
def run(p,ref=None):
    with (p/'events.tsv').open() as file:
        events=list(csv.DictReader(file,delimiter='\t'))
    assert any(x['type']=='replay-check' and x['value'].startswith('same=True ') for x in events)
    captures=[(int(x['frame']),x['value'].split()) for x in events if x['type']=='sight']
    for _,r in captures:assert (p/r[0]).is_file()
    cam=np.array([r[1:] for _,r in captures],dtype=float)
    stamp=([x for x,_ in captures],sha256((p/'axes.csv').read_bytes()).hexdigest())
    if ref:assert stamp==ref,'different frame schedule or trace'
    gap=np.diff(stamp[0])
    assert np.all(gap>=1)
    idx=(gap==1)
    groups=np.split(np.arange(len(cam)),np.nonzero(gap>1)[0]+1)
    assert all(len(g)>20 for g in groups)
    angle=np.degrees(np.arcsin(cam[:,4]))
    pitch=np.diff(angle)
    ok=idx[1:]&idx[:-1]
    # World elevation of the central view ray, excluding horizontal turn and bank.
    dy=np.diff(-540*np.tan(np.deg2rad(angle))/np.tan(np.deg2rad(cam[:,9]/2)))
    q=lambda a:np.round(np.percentile(abs(a),[50,95,100]),3).tolist()
    data=dict(name=p.name,frames=len(cam),pitch_deg=q(pitch[idx]),pitch_accel=q(np.diff(pitch)[ok]),
              horizon_y_px=q(dy[idx]),horizon_accel=q(np.diff(dy)[ok]),groups=[])
    for g in groups:
        a=angle[g]
        data['groups'].append(dict(frame=captures[g[0]][0],frames=len(g),peak=round(float(abs(np.diff(a)).max()),4),
                            total_arc=round(float(abs(np.diff(a)).sum()),3)))
    print(json.dumps(data),flush=True)
    return stamp
if __name__=='__main__':
    ref=None
    for key in sys.argv[1:]:ref=run(root/key,ref)
