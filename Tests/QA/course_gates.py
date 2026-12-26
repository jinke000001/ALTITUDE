"""Independent point/segment gate oracle. No game dependencies or runtime code."""
from dataclasses import dataclass
from pathlib import Path
import csv
import math
import re


def dot(a,b):
    return sum(x*y for x,y in zip(a,b))


def delta(a,b):
    return tuple(x-y for x,y in zip(a,b))


def unit(a):
    length=math.sqrt(dot(a,a))
    if len(a)!=3 or not math.isfinite(length) or length<=1e-8:
        raise ValueError('Invalid basis')
    return tuple(x/length for x in a)


@dataclass(frozen=True)
class Gate:
    name: str
    centre: tuple
    forward: tuple
    lateral: tuple
    half_width: float
    half_height: float

    def __post_init__(self):
        if len(self.centre)!=3 or not all(map(math.isfinite,self.centre)) or not all(
                math.isfinite(x) and x>0 for x in [self.half_width,self.half_height]):
            raise ValueError('Invalid gate')
        if abs(dot(unit(self.forward),unit(self.lateral)))>1e-7:
            raise ValueError('Expected perpendicular local axes')

    def fraction(self,a,b):
        normal=unit(self.forward)
        right=unit(self.lateral)
        up=(normal[1]*right[2]-normal[2]*right[1],normal[2]*right[0]-normal[0]*right[2],
            normal[0]*right[1]-normal[1]*right[0])
        near=dot(delta(a,self.centre),normal)
        far=dot(delta(b,self.centre),normal)
        if not (near<0<=far):
            return None
        t=-near/(far-near)
        point=tuple(x+t*(y-x) for x,y in zip(a,b))
        offset=delta(point,self.centre)
        if abs(dot(offset,right))>self.half_width or abs(dot(offset,up))>self.half_height:
            return None
        return t


class OrderedGates:
    """One or more valid alternatives per stage. A teleport never counts."""
    def __init__(self,stages):
        if not stages or any(not stage for stage in stages):
            raise ValueError('Empty route or stage')
        self.stages=stages
        self.hits=[]

    def advance(self,a,b,start,end,reset=False):
        if (len(a)!=3 or len(b)!=3 or not all(map(math.isfinite,(*a,*b,start,end))) or
                not end>start or self.hits and start<self.hits[-1][1]):
            raise ValueError('Invalid segment')
        if reset:
            return
        last=-1
        while len(self.hits)<len(self.stages):
            result=[]
            for g in self.stages[len(self.hits)]:
                t=g.fraction(a,b)
                if t is not None and t>last:
                    result.append((t,g.name))
            if not result:
                break
            last,name=min(result)
            self.hits.append((name,start+(end-start)*last))

    @property
    def finished(self):
        return len(self.hits)==len(self.stages)


def rally_review(root):
    # In 0.1.9, road-relative s metres are horizontal. This oracle measures the
    # crossing point and timing, not the tyre or envelope collision test.
    stages=[(Gate(tag,(0,0,s),(0,0,1),(1,0,0),4.8,2),) for tag,s in
            [('splitA',564),('splitB',1162),('speed',1479),('finish',1790)]]
    gate=OrderedGates(stages)
    prev=(0,0,0)
    previous_speed=0
    resets=hits=total=0
    speed=None
    with (root/'axes.csv').open(encoding='utf-8-sig') as f:
        for i,row in enumerate(csv.DictReader(f)):
            if int(row['tick'])!=i or int(row['run'])!=1:
                raise ValueError('Expected one contiguous input stream')
            current=(float(row['offset_m']),0,float(row['s_m']))
            before=len(gate.hits)
            count=int(row['resets'])
            if count<resets:
                raise ValueError('Nonmonotone reset counter')
            gate.advance(prev,current,i/120,(i+1)/120,count!=resets)
            v=float(row['speed_mps'])
            if before<3<=len(gate.hits):
                alpha=gate.hits[2][1]*120-i
                speed=3.6*(previous_speed+alpha*(v-previous_speed))
            hits+=float(row['impact'])>.04
            prev,previous_speed,resets,total=current,v,count,i+1
    if not gate.finished:
        raise ValueError('Incomplete gate order')
    with (root/'events.tsv').open(encoding='utf-8-sig') as f:
        finish,=[x['value'] for x in csv.DictReader(f,delimiter='\t') if x['type']=='finish']
    fields=dict(re.findall(r'(\w+)=([^ ]+)',finish))
    actual=list(map(float,fields['splits'].split('/')))+[float(fields['time'])]
    oracle=[t for name,t in gate.hits if name!='speed']
    errors=[1000*(a-b) for a,b in zip(actual,oracle)]
    print(f'Rally-centre crossings at step rate 120 Hz. {total} rows. Values in seconds.')
    for name,t in gate.hits:
        print(f'{name} {t:.6f}')
    print(f'Interpolated exit_kmh={speed:.3f} impacts={hits} resets={resets}')
    print('Recorded',finish)
    print('Final tick minus interpolated A, B and finish in ms, including display rounding',
          [round(e,3) for e in errors])
    if not (abs(speed-float(fields['exit']))<0.5 and hits==int(fields['hits']) and
            resets==int(fields['reset']) and all(-5.1<=e<=1000/120+5.1 for e in errors)):
        raise ValueError('Observed log differs from independent crossing reconstruction')


if __name__=='__main__':
    rally_review(Path(__file__).resolve().parents[2]/'Evidence/0.1.9/keys-c')
