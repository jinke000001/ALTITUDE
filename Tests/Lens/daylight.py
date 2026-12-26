"""Whole-frame daylight comparison. Colour and clipping ranges provide
context for visual review. Different subjects are not pixel-matched.
"""
from pathlib import Path
import numpy as np, csv,sys,json
from PIL import Image
root=Path(__file__).resolve().parents[2]
refs={'arch':'04-flight','wood':'03-bike','ice':'02-ski','stone':'05-wingsuit'}

def profile(p,reference):
    with Image.open(p) as f:
        if not reference:assert f.size==(1920,1080)
        rgb=np.asarray(f.convert('RGB'))[1::3,1::3].astype(np.float32)
    y=rgb@np.array([.2126,.7152,.0722],dtype=np.float32)
    c=rgb.max(axis=2)-rgb.min(axis=2)
    white=(rgb.min(axis=2)>246).mean()
    black=(y<14).mean()
    clip=(rgb.max(axis=2)>251).mean()
    return [*np.percentile(y,[5,50,95]),np.mean(c),np.percentile(c,90),black*100,white*100,clip*100]

def shots(folder):
    with (folder/'events.tsv').open() as f:
        a=list(csv.DictReader(f,delimiter='\t'))
    assert any(r['type']=='replay-check' and 'same=True' in r['value'] for r in a)
    assert any(r['type']=='finish' for r in a)
    return [r['value'] for r in a if r['type']=='sight']

def compare(name,sport,baseline):
    study=name=='reference'
    if study:frames=[root.parent/('ALTITUDE-Codex/references/'+refs[sport]+'.png')]
    else:
        p=root/'Evidence'/(name+'-'+sport)
        observations=shots(p)
        assert observations and observations==shots(root/'Evidence'/(baseline+'-'+sport)),(name,sport)
        frames=[p/t.split()[0] for t in observations]
    measures=np.array([profile(f,study) for f in frames])
    return dict(treatment=name,sport=sport,frames=len(frames),
                median=dict(zip(('l5','l50','l95','chroma','c90','black','white','clip'),np.median(measures,axis=0).round(2))),
                worst=dict(zip(('black','white','clip'),np.max(measures[:,5:],axis=0).round(2))))
if __name__=='__main__':
    if not __debug__:raise RuntimeError('assertions required')
    for name in sys.argv[1:]:
        for sport in refs:print(json.dumps(compare(name,sport,sys.argv[1]),allow_nan=False),flush=True)
