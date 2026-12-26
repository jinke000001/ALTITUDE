"""Fault injection against the same-host mode audit only. Never writes capture files."""
import contextlib,hashlib,io
from pathlib import Path
import Audit
from analyze import HEADER,TraceError

name=Audit.ROOT/'Evidence/Phone/dz115a-mode-synthetic/both/phone.csv'
assert hashlib.sha256(name.read_bytes()).hexdigest()=='343d573774810b8c997194594b00d17d860abf36af35a7bbeccc87dcb4cac134'
def fixture(kind):
    with name.open() as f:
        yield next(f)
        for i,line in enumerate(f,1):
            r=line.strip().split(',')
            if i==61694:assert r[HEADER.index('throttle')]=='1' and r[HEADER.index('screen')]=='2'
            def bump(k,n):
                j=HEADER.index(k)
                r[j]=str((float(r[j]) if k=='receive_ms' else int(r[j]))+n)
            if kind=='skip' and i>=1100:bump('seq',1)
            if kind in ('rx','both') and i>=61694:bump('receive_ms',25)
            if kind in ('sender','both') and i>=61694:bump('sample_us',25000)
            if kind=='paused' and r[HEADER.index('action')]=='3':
                r[HEADER.index('steer')]='0.29'
            if kind=='rate':
                # A persistent 40 ms sample period in the first active segment.
                if i>=1000:bump('receive_ms',min(i-999,800)*23.0)
            yield ','.join(r)+'\n'

def run():
    failed=[]
    for item in ('untouched','skip','paused','both','rx','sender','rate'):
        buf=io.StringIO()
        try:
            with contextlib.redirect_stdout(buf):Audit.check(fixture(item),1800)
            status='accepted'
        except (TraceError,ValueError) as e:status=type(e).__name__+' '+str(e)
        print(item,status,flush=True)
        wanted={'untouched':'accepted','paused':'ValueError residual axes','skip':'ReviewRequired unexplained',
                'rate':'ReviewRequired motion P95'}.get(item,'ReviewRequired source or receive gap')
        if not status.startswith(wanted):failed.append(item)
    if failed:raise SystemExit('misclassified '+str(failed))
if __name__=='__main__':run()
