"""Sample only our own local ALTITUDE preview process. Not a presentation rate test."""
from pathlib import Path
import argparse,subprocess,time,json,statistics,re,csv
root=Path(__file__).resolve().parents[2]
def summary(where):
    log=(where/'events.tsv').read_text()
    if 'switch-end' not in log or 'selectionFailed' in log: raise ValueError('incomplete or failed selection')
    ids=[int(a) for a in re.findall(r'\tselect\t(\d+)',log)]
    expected=[0,1,2,3,4,6,5]*(len(ids)//7)
    if expected!=ids:raise ValueError('order: '+repr(ids))
    numbers=re.findall(r'loaded\tsport=(\d+) ms=([0-9.]+)',log)
    times=[float(t) for s,t in numbers]
    if len(ids)!=len(times):raise ValueError('missing timing')
    preload=[float(x) for x in re.findall(r'loaded-world\tms=([0-9.]+)',log)]
    report={'version':where.parent.name,'order':ids[:7],'cycles':len(ids)//7,'loads':len(times),
        'median_ms':statistics.median(times),'worst_ms':max(times),'preload_ms':preload}
    # The frame containing a new route may include shader warm-up and deferred renderer work.
    with (where/'frames.csv').open() as f:rows=list(csv.DictReader(f))
    dt=[float(r['dt_ms']) for r in rows[4:]]
    report['max_frame_gap_ms']=max(dt)
    report['over_100ms']=sum(v>100 for v in dt)
    report['loads_per_id']={str(i):[float(t) for s,t in numbers if int(s)==i] for i in ids[:7]}
    log=(where/'player.log').read_text()
    report['errors']=[ln[:124] for ln in log.splitlines() if re.search(r'Exception|Runtime Error|missing mesh|Cannot play a disabled',ln,re.I)]
    if (where/'rss.csv').is_file():
        with (where/'rss.csv').open() as f:values=[int(r['rss_kib']) for r in csv.DictReader(f)]
        if values:
            report['rss_peak_mib']=round(max(values)/1024,2)
            report['rss_final_mib']=round(statistics.median(values[-6:])/1024,2)
    return report
def sample(v,label,cycles):
    app=root/'Builds'/v/'ALTITUDE.app'/'Contents'/'MacOS'/'ALTITUDE'
    proof=root/'Evidence'/v/label
    if not app.is_file() or proof.exists() or cycles<1 or cycles>80:raise ValueError('fresh output and valid build required')
    proc=subprocess.Popen([str(root/'Tools'/'ride'),v,'switch',label,'-altLoops',str(cycles),'-altSilent','1','-altTell','1'],cwd=root)
    data=[];start=time.monotonic()
    while proc.poll() is None:
        if time.monotonic()-start>60+cycles*26:raise TimeoutError('did not finish')
        # Matching the exact executable path avoids reading process arguments or controls.
        ids=subprocess.run(['pgrep','-x','ALTITUDE'],capture_output=True,text=True).stdout.split()
        for pid in ids:
            own=subprocess.run(['ps','-p',pid,'-o','rss=,comm='],capture_output=True,text=True).stdout.strip().split(maxsplit=1)
            if len(own)==2 and own[1]==str(app):data.append((round(time.monotonic()-start,3),int(own[0])))
        time.sleep(.265)
    with (proof/'rss.csv').open('x') as f:
        w=csv.writer(f);w.writerow(['t','rss_kib']);w.writerows(data)
    if proc.returncode:raise ValueError('player failed')
    return proof
if __name__=='__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('version')
    parser.add_argument('label')
    parser.add_argument('--run',type=int)
    args=parser.parse_args()
    if not re.fullmatch(r'[0-9]+\.[0-9]+\.[0-9]+',args.version) or not re.fullmatch(r'[a-z0-9-]+',args.label):parser.error('expected version and evidence label')
    folder=sample(args.version,args.label,args.run) if args.run else root/'Evidence'/args.version/args.label
    out=summary(folder)
    print(json.dumps(out,ensure_ascii=False))
    if args.run:
        with (folder/'summary.json').open('x') as f:json.dump(out,f,indent=2)
