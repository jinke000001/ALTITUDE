"""Locate map signs in rendered chase views and test signal at each glyph.
Readability is not measured: height, contrast, visible ink and available
simulation time are geometric and optical proxies for manual review.
"""
from pathlib import Path
import csv,json,math,struct,sys
import numpy as np
from PIL import Image
root=Path(__file__).resolve().parents[2]/'Evidence'

def plates(d):
    raw=(d/'board.bin').read_bytes()
    ids={}
    for row in struct.iter_unpack('<ffii10f',raw):
        mark,bend,direction,kph,x,*v=row
        key=round(mark)
        if key in ids:assert ids[key]==row
        ids[key]=row
    assert len(ids)==9
    return [ids[k] for k in sorted(ids)]

def measure(path,r,plate,station,t,entry,speed):
    mark,bend,direction,kph,post,*points=plate
    o,along,up=np.reshape(points,(3,3))
    eye,fwd,top=r[:3],r[3:6],r[6:9]
    focal=540/math.tan(math.radians(r[9])*.5)
    assert abs(r[10]-16/9)<1e-5
    def project(x,y):
        rel=o-eye+along*np.array(x)[...,None]+up*np.array(y)[...,None]
        z=rel@fwd;u=rel@np.cross(top,fwd);v=rel@top
        return np.stack([960+u*focal/z,540-v*focal/z],axis=-1)
    corners=project([-.79,-.79,.79,.79],[-.423,.423,.423,-.423])
    xmin,ymin=corners.min(axis=0);xmax,ymax=corners.max(axis=0)
    visible=xmin>0 and xmax<1920 and ymin>0 and ymax<1080
    px=np.linalg.norm(project(.3,.251)-project(.3,-.251))
    width=np.linalg.norm(project(.372,0)-project(.664,0))
    center=project(0,0)
    rect=[math.floor(xmin),math.floor(ymin),math.ceil(xmax),math.ceil(ymax)]
    with Image.open(path) as photo:
        assert photo.size==(1920,1080)
        im=np.asarray(photo)[:,:,:3]
    # Perspective project a dense lattice and sample the real Player pixels.
    # A missing plate or digit should lose independent signal in that region.
    def sample(left,right,bottom,upper):
        x,y=np.meshgrid(np.linspace(left,right,36),np.linspace(bottom,upper,50))
        ix=project(x,y).astype(int)
        col=im[ix[:,:,1].clip(0,1079),ix[:,:,0].clip(0,1919)].astype(float)
        b,g,z=col.reshape(-1,3).T
        bw=.2126*b+.7152*g+.0722*z
        return b,g,z,bw
    white=[];contrast=[]
    for x in (-.073,.372):
        a,b,c,luma=sample(x-.043,x+.335,-.287,.287)
        white.append(np.mean((luma>145)&(c>82)))
        contrast.append(np.ptp(np.percentile(luma,[10,90])))
    a,b,c,luma=sample(-.71,-.235,-.319,.319)
    amber=np.mean((a>155)&(b>104)&(b-c>44))
    ink=np.mean(luma<106)
    tone=amber>.25 and ink>.06 and min(white)>.1 and min(contrast)>75
    return dict(name=path.name,mark=int(mark),limit=kph,direction=direction,turn=int(bend),
        station=round(station,3),to_sign_m=round(mark-station,3),time_s=round(t,4),to_bend_s=round(entry-t,4),
        kph=round(speed*3.6,2),post=round(post,3),scale=round(float(np.linalg.norm(along)),3),
        rect=rect,center=[round(n,2) for n in center],height=round(float(px),2),width=round(float(width),2),
        on_screen=bool(visible),white=round(float(min(white)),3),contrast=round(float(min(contrast)),3),
        amber=round(float(amber),3),ink=round(float(ink),3),signal=bool(visible and tone))
def audit(d,base=None):
    with (d/'events.tsv').open() as f:
        events=list(csv.DictReader(f,delimiter='\t'))
    assert any(e['type']=='finish' and 'hits=0' in e['value'] for e in events)
    assert any(e['type']=='replay-check' and 'same=True' in e['value'] for e in events)
    with (d/'axes.csv').open() as f:
        axes=list(csv.DictReader(f))
    frames={e['frame']:e for e in axes}
    dist=np.array([float(e['s_m']) for e in axes])
    signs=plates(base or d)
    shots=[e for e in events if e['type']=='sight']
    assert len(shots)%len(signs)==0
    count=len(shots)//len(signs)
    detail=[]
    for i,event in enumerate(shots):
        plate=signs[i//count]
        a=frames[event['frame']]
        name,*data=event['value'].split()
        b=np.searchsorted(dist,plate[1])
        station=float(a['s_m'])
        assert -1.1<plate[0]-station<65
        step=1+int(a['tick'])
        detail.append(measure(d/name,np.array(data,float),plate,station,step/120,(b+1)/120,float(a['speed_mps'])))
    for j,plate in enumerate(signs):
        group=detail[j*count:(j+1)*count]
        def lead(h):
            return max((r['to_bend_s'] for r in group if r['signal'] and r['height']>=h and r['width']>=h*.38),default=None)
        yield dict(mark=int(plate[0]),kph=plate[3],signal_frames=sum(r['signal'] for r in group),
            lead16=lead(16),lead20=lead(20),lead24=lead(24),detail=group)
if __name__=='__main__':
    for record in audit(root/sys.argv[1],root/sys.argv[2] if len(sys.argv)>2 else None):
        print(json.dumps(record))
