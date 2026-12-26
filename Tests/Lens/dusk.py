"""Read-only measurements on the 16:9 start camera. No colour grade is applied.
The concept has different shapes in each region. Compare with the eye as well.
"""
from pathlib import Path
import json,sys
from PIL import Image
import numpy as np
root=Path(__file__).resolve().parents[2]
def measure(path):
    rgb=np.asarray(Image.open(path).convert('RGB'),dtype=np.float32)
    h,w,_=rgb.shape
    def region(x0,y0,x1,y1):
        return rgb[int(y0*h):int(y1*h),int(x0*w):int(x1*w)]
    def summary(box):
        r=region(*box)
        l=r@[.2126,.7152,.0722]
        return [int(v) for v in r.mean((0,1)).round()]+[int(v) for v in np.percentile(l,[10,90]).round()]
    result={'path':path.parent.name+'/'+path.name}
    for name,box in {'cloud':(.015,0,.192,.075),'window':(.01,.127,.203,.189),
                     'ice':(.356,.145,.555,.233),'mid':(.035,.317,.311,.397),
                     'near':(.077,.417,.29,.489),'wall':(.886,.386,.985,.594),
                     'road':(.7,.775,.86,.932),'car':(.412,.60,.591,.798)}.items():
        result[name]=summary(box)
    return result
if __name__=='__main__':
    for run in sys.argv[1:]:
        path=root.parent/'ALTITUDE-Codex/references/01-rally.png' if run=='concept' else next((root/'Evidence'/run/'dusk').glob('r01-000-*.png'))
        print(json.dumps({'run':run,**measure(path)}))
