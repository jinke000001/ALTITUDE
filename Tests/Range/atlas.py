"""Inspect the ski rocks, distant cliff texture and projected glacier frame.
Counts describe fixed regions on 1080p long-map captures, without HUD.
"""
from pathlib import Path
import csv,sys,json,numpy as np
from PIL import Image
from survey import mesh,root
from sight import clip,lens
def inspect(v):
    folder=root/'Evidence'/v
    def luma(i):
        p=next((folder/'wide').glob(f'ui-{i:03}-*.png'))
        a=np.asarray(Image.open(p))
        assert a.shape[:2]==(1080,1920)
        return a[:,:,:3]@[.2126,.7152,.0722]
    snow=luma(1)
    dark=[int((snow[y:q,x:k]<=130).sum()) for x,y,k,q in
          [(1334,445,1376,452),(1435,470,1449,477),(1504,505,1538,521)]]
    # The eastern escarpment is outside the new tree band. Express periodic
    # texture detail as a share of power at wavelengths between 3 and 20 px.
    area=luma(5)[541:670,1818:1917]
    (m,n)=area.shape
    z=area-area.mean()
    fft=np.abs(np.fft.fft2(z*np.hanning(n)[None,:]*np.hanning(m)[:,None]))**2
    fx,fy=np.meshgrid(np.fft.fftfreq(n),np.fft.fftfreq(m))
    freq=np.hypot(fx,fy)
    band=fft*((freq>=.05)&(freq<=.3333))
    i=np.unravel_index(band.argmax(),band.shape)
    result={'run':v,'rock_dots':dark,'cliff_mean':round(float(area.mean()),2),
            'cliff_spread':round(float(area.std()),2),'peak_wavelength':float((1/freq[i]).round(2)),
            'pair_percent':float((200*band.max()/band.sum()).round(3))}
    _,eye=lens(folder/'wide','ui-003-')
    if (folder/'basin'/'river-triangles.bin').exists():
        ice=np.concatenate([p for k,p,t in mesh(folder/'basin') if k==4 and p[:,2].max()>11500])
        xy=clip(eye,ice)
        result['ice_top_px']=round(float(xy[:,1].min()*1080),1)
        if (folder/'basin'/'fly.csv').exists():
            with (folder/'basin'/'fly.csv').open() as f:
                p=np.array([[float(row[k]) for k in ['x','y','z']] for row in csv.DictReader(f)])
            flight=clip(eye,p)
            result['path_margins_px']=[round(float(d),1) for d in (flight[:,0].min()*1920,
            (1-flight[:,0].max())*1920,flight[:,1].min()*1080,(1-flight[:,1].max())*1080)]
    print(json.dumps(result))
if __name__=='__main__':
    for v in sys.argv[1:]:inspect(v)
