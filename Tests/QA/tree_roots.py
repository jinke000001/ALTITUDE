"""Cross-check the Glade batches in -altRoots 1 against the same run's -altGrid 1.
The projected roots include occluded trees. A grid overrun is a placement error,
not a claim about visibility. Outside heights are compared only to the boundary.
"""
import argparse
import csv
import json
import math
from pathlib import Path
import re
import struct
import sys
from collections import Counter

ROOT=Path(__file__).resolve().parents[2]/'Evidence'
HEADER='batch,x,y,z,h,px,py,depth,peak_x,peak_y'.split(',')


def member(folder, name):
    path=folder/name
    if path.resolve()!=path or not path.is_file() or path.stat().st_size==0:
        raise ValueError('Missing or unsafe evidence '+name)
    return path


def terrain(raw):
    x0,z0,w,d,step=struct.unpack_from('<5i',raw)
    if (x0,z0,w,d,step)!=(-1125,-900,451,569,5) or len(raw)!=20+4*w*d:
        raise ValueError('Unexpected terrain header or count')
    heights=struct.unpack_from(f'<{w*d}f',raw,20)
    if not all(map(math.isfinite,heights)):
        raise ValueError('Nonfinite ground data')
    def sample(x,z):
        u,v=(x-x0)/step,(z-z0)/step
        outside=not(0<=u<w-1 and 0<=v<d-1)
        u,v=min(w-1,max(0,u)),min(d-1,max(0,v))
        i,j=min(int(u),w-2),min(int(v),d-2)
        p=j*w+i
        a,b=u-i,v-j
        # Lower-left to upper-right diagonal, as drawn. This differs from bilinear interpolation.
        y=(1-max(a,b))*heights[p]+min(a,b)*heights[p+w+1]
        y+=abs(a-b)*heights[p+(1 if a>=b else w)]
        return outside,y
    return sample


def audit(path):
    with member(path,'events.tsv').open() as f:
        events=list(csv.DictReader(f,delimiter='\t'))
    def values(kind):return [e['value'] for e in events if e['type']==kind]
    if len(values('build'))!=1 or not values('build')[0].startswith(path.parent.name+' / '):
        raise ValueError('Missing or mismatched build')
    if values('heightfield')!=['451x569 pitch=5 x=-1125 z=-900']:
        raise ValueError('Expected one central grid')
    ground=terrain(member(path,'surface.bin').read_bytes())
    shots=values('shot')
    filenames={v.partition(' ')[0] for v in shots}
    if not shots or len(filenames)!=len(shots) or filenames!={p.name[:-10] for p in path.glob('*.png.trees.csv')}:
        raise ValueError('Screenshots and root records differ')
    seen=set()
    errors={}
    by_frame={}
    for shot in shots:
        name=shot.partition(' ')[0]
        if not re.fullmatch(r'r\d+-\d+-\d+\.png',name):
            raise ValueError('Unexpected shot name')
        member(path,name)
        counts=Counter()
        with member(path,name+'.trees.csv').open() as f:
            reader=csv.DictReader(f)
            if reader.fieldnames!=HEADER:
                raise ValueError('Unexpected root columns')
            for row in reader:
                if not re.fullmatch(r'Glade \d+ \d+',row['batch']):
                    continue
                x,y,z,h,px,py,depth,tx,ty=map(float,(row[k] for k in HEADER[1:]))
                if not all(map(math.isfinite,(x,y,z,h,px,py,depth,tx,ty))) or min(depth,h)<=0:
                    raise ValueError('Unexpected root coordinates')
                key=(row['batch'],x,y,z,h)
                seen.add(key)
                counts['sampled']+=1
                outside,ref=ground(x,z)
                if not outside and y-ref<=.10:
                    continue
                kind='beyond_grid' if outside else 'above_mesh'
                counts[kind]+=1
                if key not in errors or py<errors[key]['screen_px'][1]:
                    errors[key]=dict(kind=kind,batch=row['batch'],xyz=[x,y,z],shot=name,screen_px=[px,py],
                                     height_over_clamped_grid_m=round(y-ref,3))
        by_frame[name]=dict(counts)
    if not seen:
        raise ValueError('No projected Glade roots. Pick a camera facing the survey border.')
    worst=sorted(errors.values(),key=lambda v:-v['height_over_clamped_grid_m'])
    return dict(status='fail' if errors else 'review',shots=len(shots),unique_sampled=len(seen),
                affected=dict(Counter(x['kind'] for x in worst)),observations=by_frame,
                largest=worst[:20],scope='projected Glade roots only, possible occlusion, heights clamped at boundary')


if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('runs',nargs='+')
    bad=False
    for name in parser.parse_args().runs:
        try:
            if not re.fullmatch(r'0\.\d+\.\d+/[A-Za-z0-9_-]+',name):raise ValueError('Expected version/run')
            result=audit(ROOT/name)
        except (ValueError,IndexError,OSError,csv.Error,KeyError,struct.error,TypeError) as err:
            print(json.dumps(dict(run=name,status='incomplete',reason=str(err))))
            sys.exit(2)
        bad|=result['status']=='fail'
        print(json.dumps(dict(run=name,**result),ensure_ascii=False))
    sys.exit(1 if bad else 3)
