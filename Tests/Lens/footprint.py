"""Inspect matched direct launches recorded by ALT_RESOURCES=1 Tools/ride.
Process peak footprint and resident size are different operating system metrics.
No frame pacing and no GPU performance claims for offscreen captures.
"""
from pathlib import Path
import json,statistics as stats,csv,re,sys
root=Path(__file__).resolve().parents[2]
def check(paths):
    reference=None
    timings={}
    for trial in paths:
        folder=root/'Evidence'/trial
        with (folder/'events.tsv').open() as f:
            events=list(csv.DictReader(f,delimiter='\t'))
        def event(kind):
            return next(r['value'] for r in events if r['type']==kind)
        assert 'offscreen' in {r['type'] for r in events}
        assert event('replay-check').startswith('same=True') and event('finish')
        assert event('build').split()[0]==trial.split('/')[0]
        current=[(r['frame'],r['type'],r['value']) for r in events if r['type'] in {'shot','sight','pipeline','finish','pose-clock','offscreen','pace'}]
        if reference is None:reference=current
        assert reference==current,trial
        report=(folder/'resources.txt').read_text()
        def value(k):
            return int(re.search(r'(\d+)\s+'+k,report)[1])
        item={'trial':trial,'load_ms':float(event('loaded-world').split('=')[1]),
          'peak_mib':round(value('peak memory footprint')/1048576,2),
          'rss_mib':round(value('maximum resident set size')/1048576,2),
          'instructions_billion':round(value('instructions retired')/1e9,2)}
        print(json.dumps(item))
        timings.setdefault(trial.split('/')[0],[]).append(item)
    for version,runs in timings.items():
        print(json.dumps({'version':version,'direct_runs':len(runs),'median':{k:round(stats.median(x[k] for x in runs),2) for k in runs[0] if k!='trial'}}))
if __name__=='__main__':check(sys.argv[1:])
