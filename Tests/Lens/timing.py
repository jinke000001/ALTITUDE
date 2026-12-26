"""Compare driver time with the exact global clock supplied to the weather shaders."""
import csv
import json
import math
import sys
from pathlib import Path
from verify import read
def inspect(name):
    result=read(name)
    root=Path(__file__).resolve().parents[2]/'Evidence'/name
    rows=[]
    with (root/'view.csv').open() as f:
        for r in csv.DictReader(f):
            if r['phase']=='play':
                rows.append([float(r[k]) for k in ('frame','tick','hill_time','engine_time','update_dt')])
    start,stop=rows[0],rows[-1]
    for prev,cur in zip(rows,rows[1:]):
        if cur[0]!=prev[0]+1 or cur[1]<prev[1]: raise ValueError('Run single unbroken session')
    physics=(stop[1]-start[1])/120
    err=[abs((r[2]-start[2])-(r[1]-start[1])/120) for r in rows]
    result.update(physics=round(physics,5),weather=round(stop[2]-start[2],5),engine=round(stop[3]-start[3],5),worst=round(max(err),7))
    assert result['completed']==1 and result['errors']==0 and not result['outside']
    assert physics>=1 and max(err)<.0099
    return {key:result[key] for key in ['name','count','physics','weather','engine','worst']}
if __name__=='__main__':
    for arg in sys.argv[1:]: print(json.dumps(inspect(arg)))
