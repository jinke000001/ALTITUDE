"""Compare deterministic Player ski runs. Offscreen evidence only."""
from collections import defaultdict
import csv, json, hashlib, sys
from pathlib import Path

root=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(root/'Tests/QA'))
from snow_gates import verify,fields

def read(folder,full):
    assert (folder/'logic.csv').exists() and not (folder/'frames.csv').exists()
    events=defaultdict(list)
    with (folder/'events.tsv').open() as f:
        for r in csv.DictReader(f,delimiter='\t'):
            if r['type'] in ('ski-gate','ski-finish','finish','split','replay-check','begin','offscreen'):
                events[r['type']].append(fields(r['value']))
    assert events['offscreen'] and len(events['begin'])==1 and events['begin'][0]['full']==str(full)
    with (folder/'axes.csv').open() as f: axes=list(csv.DictReader(f))
    assert {r['run'] for r in axes}=={'1'}
    sources={r['source'] for r in axes}
    assert sources in ({'pilot'},{'replay'})
    assert not events['replay-check'] if sources=={'pilot'} else events['replay-check'][0]['same']=='True'
    result=verify(axes,events,full)
    assert result['finished'] and not result['issues'], (folder,result['issues'])
    assert events['finish'][0]['eligible']==events['finish'][0]['written']=='False'
    h=hashlib.sha256()
    for item in axes:
        h.update((','.join(v for k,v in item.items() if k not in ('source','frame'))+'\n').encode())
    result.pop('gates')
    return dict(case=folder.name,digest=h.hexdigest(),**result)

if __name__=='__main__':
    for key in ('wind','wind-cap','wide','blue','key'):
        ref=None
        for version in sys.argv[1:]:
            record=read(root/'Evidence'/version/key,key in ('wind-cap','blue'))
            if ref is None:ref=record
            assert record==ref,(version,key)
        print(json.dumps(record))
