"""Check the actual camera telemetry in a local verification build. No FPS verdict."""
import csv
import re
import json
import math
import sys
import statistics
from pathlib import Path

def read(name):
    d=Path(__file__).resolve().parents[2]/'Evidence'/name
    if not re.fullmatch(r'0\.\d+\.\d+/[a-zA-Z0-9_-]+',name):raise ValueError(name)
    with (d/'view.csv').open() as f:
        rows=[{k:float(v) for k,v in r.items() if k!='phase'} for r in csv.DictReader(f) if r['phase']=='play']
    events=(d/'events.tsv').read_text()
    if not rows or not all(math.isfinite(x) for r in rows for x in r.values()):raise ValueError('empty or invalid view')
    near=lambda entry:entry['min_x']<=0 or entry['max_x']>=1 or entry['min_y']<=0 or entry['max_y']>=1 or entry['depth']<.01
    spans=[r['frame'] for r in rows if near(r)]
    def bounds(key):
        v=[r[key] for r in rows]
        return [min(v),max(v)]
    def center(r):return abs(.5-r['screen_x'])
    version=tuple(int(a) for a in name.split('/')[0].split('.'))
    envelope='See ChaseEvidence at the pinned game version.'
    if version>=(0,1,113):
        envelope=('Rally body corners, aircraft extremities, bicycle tyres, '
                  'skier and wingsuit rigid-part box corners including deployed silk.')
    if version>=(0,1,116):
        envelope+=' The harness uses actual vertices in place of box corners.'
    return dict(name=name,count=len(rows),first_int=int(rows[0]['tick']),last_int=int(rows[-1]['tick']),
        subjects=sorted({int(x['sport']) for x in rows}),
        policy=next((line.split('\t')[-1] for line in events.splitlines() if '\tpose-clock\t' in line),None),
        box=envelope,
        engine_zero=sum(r['engine_dt']<=0 for r in rows),
        applied_zero=sum(r['visual_dt']<=0 for r in rows),
        clock_median=[statistics.median(x[k] for x in rows) for k in ['engine_dt','update_dt','visual_dt']],
        outside=len(spans),first_out=int(spans[0]) if spans else None,
        extreme_x=[bounds('min_x')[0],bounds('max_x')[1]],
        extreme_y=[bounds('min_y')[0],bounds('max_y')[1]],
        position=bounds('screen_x'),max_center_error=round(max(map(center,rows)),5),
        rear_depth=bounds('eye_z'),yaw=bounds('relative_yaw'),
        completed=events.count('\tfinish\t'),partial='replay-end\tpartial' in events,
        replayed='replay-check\tsame=True' in events,
        errors=sum(1 for x in (d/'player.log').read_text().splitlines() if 'Exception' in x or 'Runtime Error' in x))
if __name__=='__main__':
    bad=0
    for entry in sys.argv[1:]:
        r=read(entry)
        print(json.dumps(r,ensure_ascii=False))
        bad+=int(bool(r['errors'] or r['outside'] or not(r['completed'] or r['partial'])))
    sys.exit(int(bad>0))
