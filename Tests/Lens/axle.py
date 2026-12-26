"""Audit bicycle wheel bounds and movement in fixed-step Player captures."""
import sys,csv,numpy as np,json
from hashlib import sha256
from pathlib import Path
root=Path(__file__).resolve().parents[2]/'Evidence'
def measure(d,ref,pilot=False):
    records=(d/'events.tsv').read_text()
    assert '\tfinish\t' in records
    if pilot:assert 'source=pilot' in records or 'source=tour' in records
    else:assert 'replay-check\tsame=True' in records
    stamp=sha256((d/'axes.csv').read_bytes()).hexdigest()
    if ref: assert stamp==ref,'different inputs'
    with (d/'view.csv').open() as f:
        v=[x for x in csv.DictReader(f) if x['phase']=='play']
    def values(key):
        a=np.array([float(x[key]) for x in v],float)
        assert np.isfinite(a).all()
        return a
    assert len(v)>100 and np.all(np.diff(values('frame'))==1)
    anchors=values('screen_y')*1080
    y=values('min_y')*1080
    assert not np.array_equal(anchors,y),'no wheel bounds'
    q=lambda u:np.round(np.percentile(u,[0,5,50,95,100]),1).tolist()
    delta=np.abs(np.diff(y))
    data=dict(session=d.name,frames=len(y),axes=stamp[:9],bottom_px=q(y),anchor_px=q(anchors),
              worst_at_s=round(float(values('tick')[np.argmin(y)])/120,4),
              cut=int((y<0).sum()),under_40=int((y<40).sum()),motion_px=q(delta),accel_px=q(np.abs(np.diff(y,2))))
    print(json.dumps(data),flush=True)
    return stamp
if __name__=='__main__':
    ref=None
    pilots=sys.argv[1]=='--pilot'
    for key in sys.argv[2 if pilots else 1:]:
        ref=measure(root/key,None if pilots else ref,pilots)
