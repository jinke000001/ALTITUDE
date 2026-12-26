"""Read existing isolated runs. No new simulation."""
from pathlib import Path
import csv,statistics as stats,sys
here=Path(__file__).resolve().parent
root=here.parents[2]
data=root/'Evidence/Challenge/Drive'
if len(sys.argv)!=4:raise SystemExit('summary.py grid gridB review-')
def records(path):
    with path.open() as f:return list(csv.DictReader(f))
def changes(data):
    return [line for line in data.splitlines() if line.startswith((b'+',b'-'))]
def require(flag,detail):
    if not flag:raise ValueError(detail)
print('variant | keys short clean/hit, long clean/hit | rapid-long | axes short/long hits | 119 yaw/offset | new seeds clean/hits')
for name in ['base','eb40','eb40-gyro','eb40-release25-damp6','eb40-trim30-damp10','eb40-yaw10-damp6']:
    trial=next(data/q/name for q in sys.argv[1:3] if (data/q/name/'laps.csv').is_file())
    rows=records(trial/'laps.csv')
    require(len(rows)==1152 and all(v['finish']=='True' for v in rows),name+' trials')
    def group(long,keys):
        return [v for v in rows if v['long']==str(long) and v['keys']==str(keys) and v['mode'] in ('street','card')]
    def hits(group):return sum(int(q['hits']) for q in group)
    def clean(group):return sum(int(q['hits'])==0 for q in group)
    short=group(False,True);long=group(True,True)
    require(len(short)==288 and len(long)==48,name+' grid')
    angle,=[q for q in records(trial/'response.csv') if q['kind']=='reverse' and q['keys']=='True' and q['brake']=='False' and float(q['v'])>32]
    view=data/(sys.argv[3]+name)/name
    fixed='not run'
    if view.is_dir():
        if name!='base':
            ref=(here/'Candidates'/(name+'.patch')).read_bytes()
            require(changes(ref)==changes((view/'candidate.patch').read_bytes())==changes((trial/'candidate.patch').read_bytes()),name+' patch')
        require('checks=140 failures=0' in (view/'checks.log').read_text(),name+' regression')
        require('seeds=2048' in (view/'stress.log').read_text(),name+' stress')
        high=[q for q in records(view/'hold/laps.csv') if q['style'] in ('Quick','Brake')]
        require(len(high)==192,name+' extra seeds')
        fixed=f'{clean(high)}/{hits(high)}'
    print(f"{name} | {clean(short)}/{hits(short)} {clean(long)}/{hits(long)} | {stats.mean(float(q['rapid']) for q in long):.1f} | "
          f"{hits(group(False,False))}/{hits(group(True,False))} | {angle['max_heading']}/{angle['max_offset']} | {fixed}")
