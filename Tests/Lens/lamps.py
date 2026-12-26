"""Read back the same motion and camera on both sides of a light change.
Masks are diagnostic, not segmentation. Only the glass strip and the two tail
corners of the projected car box are counted. Visually check false positives.
"""
import sys,csv,json
from pathlib import Path
from PIL import Image
import numpy as np
root=Path(__file__).resolve().parents[2]

def samples(run):
    p=root/'Evidence'/run
    def records(key,sep=','):
        with (p/key).open() as f:
            yield from csv.DictReader(f,delimiter=sep)
    files={r['frame']:r['value'].split()[0] for r in records('events.tsv','\t') if r['type']=='shot'}
    axes={r['frame']:r for r in records('axes.csv') if r['frame'] in files}
    views={r['frame']:r for r in records('view.csv') if r['frame'] in files}
    assert files and files.keys()==axes.keys()==views.keys()
    for frame,image in files.items():
        r=views[frame]
        xl,xr,t,b=map(float,(r[k] for k in ('min_x','max_x','max_y','min_y')))
        yield image,p/image,axes[frame],(xl,xr,1-t,1-b)

def count(path,box):
    with Image.open(path) as im:
        assert im.size==(1920,1080)
        x0,x1,y0,y1=box
        part=np.asarray(im.crop((round(x0*1920),round(y0*1080),round(x1*1920),round(y1*1080))),dtype='int16')
    def read(x1,y1,x2,y2):
        h,w,_=part.shape
        a=part[int(y1*h):int(y2*h),int(x1*w):int(x2*w)]
        r,g,b=a.transpose(2,0,1)[:3]
        luminous=(r>178)&(r-g>24)&(r-b>77)
        red=luminous&(r-g>112)
        return int(luminous.sum()),int(red.sum())
    return dict(bar=read(.305,.203,.695,.296),
                left=read(.04,.443,.284,.63),right=read(.716,.443,.96,.63))

def review(runs,output):
    rows=[]
    for sample in zip(*[samples(run) for run in runs],strict=True):
        img,_,axes,box=sample[0]
        assert all(img==s[0] and s[2]==axes and s[3]==box for s in sample)
        brake=float(axes['brake'])
        row={'file':img,'metres':float(axes['s_m']),'brake':brake}
        for key,s in zip(runs,sample):
            for name,(total,red) in count(s[1],box).items():
                row[key+' '+name]=total
                row[key+' '+name+'_red']=red
        rows.append(row)
    with output.open('x') as f:
        writer=csv.DictWriter(f,fieldnames=rows[0].keys())
        writer.writeheader();writer.writerows(rows)
    for run in runs:
        for level,test in [('off',lambda x:x==0),('touch',lambda x:0<x<.2),('on',lambda x:x>=.2)]:
            subset=[r for r in rows if test(r['brake'])]
            if not subset:continue
            result={}
            for name in ['bar','bar_red','left','right','left_red','right_red']:
                result[name]=np.round(np.percentile([r[run+' '+name] for r in subset],[0,50,100]),1).tolist()
            print(json.dumps({'run':run,'level':level,'count':len(subset),**result}))
if __name__=='__main__':review(sys.argv[2:],Path(sys.argv[1]))
