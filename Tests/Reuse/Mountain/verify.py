"""Summarize offline response curves. Does not infer acceptance of the game or a phone."""
import csv
import itertools
import math
import sys
from pathlib import Path

ROOT=Path(__file__).resolve().parents[3]/'Evidence/Reuse/Mountain'


def series(path,key):
    with path.open() as f:
        groups={}
        for k,g in itertools.groupby(csv.DictReader(f),key):
            if k in groups:raise ValueError('discontinuous scenario')
            groups[k]=list(g)
            for i,row in enumerate(groups[k]):
                if i!=int(row['tick']):raise ValueError('missing step')
                if any(not math.isfinite(float(v)) for c,v in row.items() if c!='scenario' and v):
                    raise ValueError('non-finite measurement')
        return groups


def verify(root):
    rows=series(root/'flight.csv',lambda r:(r['scenario'],int(r['hz'])))
    if len(rows)!=46 or any(len(v)!=12*hz for (_,hz),v in rows.items()):
        raise ValueError('incomplete paired flight trial')
    def get(name,k,hz=120):return float(rows[name,hz][-1][k])
    for right,left in [('bank','bank-left'),('full','full-left'),('bank30','bank-neg30'),('full30','full-neg30')]:
        if abs(get(right,'heading_deg')+get(left,'heading_deg'))>.001:raise ValueError('asymmetric yaw')
    if not (get('dive','h_m')<get('release','h_m')<get('flare','h_m')<get('straight','h_m')
        and get('dive','speed_mps')>get('straight','speed_mps')
        and get('turn-step-only','heading_deg')<get('bank30','heading_deg')<get('bank','heading_deg')):
        raise ValueError('incorrect response to flight commands')
    print('Flight over 12 s at 120 Hz. Yaw is final heading in degrees.')
    for name in ('straight','dive','release','flare','bank','full','turn-step-only','bank30','full30','pull','modest-pull'):
        vmin=min(float(r['speed_mps']) for r in rows[name,120])
        print(f"{name:16} h={get(name,'h_m'):7.2f}  v={get(name,'speed_mps'):5.2f}  minV={vmin:5.2f}  yaw={get(name,'heading_deg'):7.2f}  yaw60diff={get(name,'heading_deg',60)-get(name,'heading_deg'):+.4f}")
    for source in ('snow-plane','snow-local'):
        rows=series(root/(source+'.csv'),lambda r:r['scenario'])
        if len(rows)!=10 or any(len(group)!=1440 for group in rows.values()):
            raise ValueError('incomplete snow trial')
        for a,b in zip(rows['reverse'],rows['mirror']):
            if abs(float(a['offset_m'])+float(b['offset_m']))>.001:raise ValueError('asymmetric snow turn')
        if (float(rows['brake'][-1]['speed_mps'])>.001 or
                float(rows['tuck'][-1]['speed_mps'])<=float(rows['straight'][-1]['speed_mps'])):
            raise ValueError('brake or tuck ordering changed')
        print(source,'12 s. Peak absolute horizontal displacement and signed endpoint in metres.')
        for name,group in rows.items():
            peak=max(abs(float(r['offset_m'])) for r in group)
            print(f"{name:16} s={float(group[-1]['s_m']):7.2f}  peakX={peak:6.2f}  endX={float(group[-1]['offset_m']):+6.2f}  v={float(group[-1]['speed_mps']):5.2f}")
    print('PASS internal checks only. No Unity player or iPhone used.')


if __name__=='__main__':
    folder=ROOT/sys.argv[1]
    if folder.resolve().parent!=ROOT.resolve():raise ValueError('expected evidence label')
    verify(folder)
