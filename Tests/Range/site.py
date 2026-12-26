"""Select a smaller footing on the high shoulder using the recorded grid."""
from firn import Floor
from sight import clip,lens
from survey import mesh,root
import numpy as np,sys
folder=root/'Evidence'/sys.argv[1]/'sunward'
_,v,t=next(mesh(folder))
ground=Floor(v,t,(-2600,-800,4900,5900))
eyes=[lens(folder,f'r01-{i:03}-')[1] for i in range(5,16)]
def base(x,z,s):
    q=[ground(np.array([x+a,z+b])) for a in (-s,0,s) for b in (-s,0,s)]
    return min(q),max(q)
def rank():
    ranked=[]
    for x in np.arange(-2052,-1690,6):
        for z in np.arange(5430,5590,5):
            # Keep well outside the 148 m half-width and 25 m strip at its shoulder.
            if z < (5306.77+.326*max(0,x+1926.1))+173:continue
            y0,y1=base(x,z,5)
            if y1>810:continue
            top=np.array([x,y1+58,z])
            view=np.array([clip(eye,top[None,:])[0] for eye in eyes])
            good=(view[:,0]>.065)&(view[:,0]<.94)&(view[:,1]>.14)&(view[:,1]<.76)&(view[:,2]>70)
            # The equipment room can lie laterally along the same contour.
            for dx in (-19,19):
                for dz in (-6,0,6):
                    a,b=base(x+dx,z+dz,6)
                    score=4*(good.size-good.sum())+y1-y0+(b-a)+.2*abs(y1-b)+.021*abs(x+1910)+.008*abs(y1-740)
                    ranked.append([score,x,z,y0,y1,dx,dz,a,b,good.sum()])
    for r in sorted(ranked)[:8]:print(*np.round(r,2))
rank()
