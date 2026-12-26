"""Compare closed-loop Player input trials. No iPhone or presentation claims."""
import csv,sys,re,math,itertools,json,statistics,hashlib
from pathlib import Path
repo=Path(__file__).resolve().parents[3]
def require(ok,msg):
    if not ok:raise ValueError(msg)
def fields(s):return dict(re.findall(r'(\w+)=(\S+)',s))
def parse(folder,count):
    require((folder/'logic.csv').is_file() and not (folder/'frames.csv').exists(),'expected offscreen timings')
    with (folder/'events.tsv').open() as f:events=list(csv.DictReader(f,delimiter='\t'))
    kind=lambda name:[e for e in events if e['type']==name]
    require(len(kind('offscreen'))==1 and len(kind('begin'))==len(kind('finish'))==len(kind('drive-probe'))==count,'wrong session count')
    require(len(kind('drive-flat'))==2 and not kind('captureFailed'),'bad probe')
    require(kind('build')[0]['value'].startswith(folder.parent.name+' / '),'wrong player')
    charts={int(e['run']):fields(e['value']) for e in kind('drive-probe')}
    finish={int(e['run']):fields(e['value']) for e in kind('finish')}
    out=[]
    with (folder/'axes.csv').open() as f:
        rows=csv.reader(f);header=next(rows)
        require(header[:5]==['run','tick','source','steer','throttle'],'input format')
        for label,record in itertools.groupby(rows,lambda r:int(r[0])):
            chart,end=charts[label],finish[label]
            require(label==len(out)+1 and end['written']=='False' and end['sport']=='0','wrong order or eligible run')
            keys=int(chart['keys']=='True')
            prev=0;last=-100;flicks=0;steers=0;near=0;sum2=0;peak=0;brake=0;hits=[];s=0
            for i,r in enumerate(record):
                require(int(r[1])==i and int(r[12])==keys and r[2]=='pilot' and r[13]=='0','noncontiguous input')
                steer=float(r[3]);s=float(r[8]);x=abs(float(r[9]))
                require(math.isfinite(x) and math.isfinite(s),'bad float')
                sign=1 if steer>.18 else -1 if steer<-.18 else 0
                if sign and sign!=prev:
                    if prev!=0:
                        flicks+=int(i-last<72)
                        steers+=1
                    prev=sign;last=i
                if float(r[11])>.04:hits.append(round(s,1))
                near+=int(x>3.35);sum2+=x*x;peak=max(peak,x);brake+=int(float(r[5])>.15)
            n=i+1
            require(abs(float(end['time'])-n/120)<.001 and len(hits)==int(end['hits']),'mismatched finish')
            require(s>=(14560 if count==8 else 1790),'unfinished')
            out.append(dict(run=label,params=chart,clock=float(end['time']),score=float(end['score']),hits=hits,swaps=steers,flicks=flicks,near_s=near/120,rms_x=(sum2/n)**.5,peak_x=peak,brake_s=brake/120))
    require(len(out)==count,'missing run')
    views=outside=0
    with (folder/'view.csv').open() as f:
        r=csv.reader(f);header=next(r)
        require(header[10:14]==['min_x','max_x','min_y','max_y'],'camera format')
        for line in r:
            if line[3]!='play':continue
            views+=1
            if not all(0<=float(a)<=1 for a in line[10:14]) or float(line[9])<=0:outside+=1
    require(views>0,'missing camera')
    return dict(photos=len(kind('shot')),views=views,outside=outside,flat=[fields(e['value']) for e in kind('drive-flat')],runs=out)
def main():
    args=sys.argv[1:]
    require(all(re.fullmatch(r'\d+\.\d+\.\d+',v) for v in args) and args,'expected version numbers')
    expected={}
    for version in args:
        folder=repo/'Evidence'/version
        report={}
        for name,count in [('turn',32),('surge',8)]:
            info=parse(folder/name,count)
            report[name]=info
            rows=info['runs']
            params=[r['params'] for r in rows]
            require(params==expected.setdefault(name,params),'unequal driving requests')
            if count==32:print(version,'flat',info['flat'][-1])
            print(name,'in view',info['views']-info['outside'],'of',info['views'])
            for k in ['True','False']:
                a=[r for r in rows if r['params']['keys']==k]
                print(version,name,'keys' if k=='True' else 'axes','clean',sum(1 for r in a if not r['hits']),'/',len(a),'hits',sum(len(r['hits']) for r in a),
                    *[f'{key}={statistics.mean(r[key] for r in a):.3f}' for key in ['clock','score','flicks','near_s','rms_x']])
        report['manifest']=hashlib.sha256((folder/'app.sha256').read_bytes()).hexdigest()
        report['type']='Offscreen, simulated. Not performance or comfort acceptance.'
        data=json.dumps(report,indent=2)
        dst=folder/'drive-probes.json'
        if dst.exists():require(dst.read_text()==data,'evidence changed')
        else:
            with dst.open('x') as f:f.write(data)
if __name__=='__main__':main()
