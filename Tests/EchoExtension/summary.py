from pathlib import Path
import csv,sys,statistics as stats
base=Path(__file__).resolve().parents[2]
for tag in sys.argv[1:]:
    wd=base/'Evidence/EchoExtension'/tag
    rows=[r for r in csv.DictReader((wd/'laps.csv').open()) if int(r['index'])!=0]
    print(tag)
    for lag in ['0','12',None]:
        groups={}
        for k in ('floor','lift','brake','quick'):
            data=[r for r in rows if r['control']==k and (lag==None or r['lag']==lag)]
            if not data:continue
            groups[k]=data
            p=lambda field:stats.median(float(r[field]) for r in data)
            print(f'''  {str(lag):>4} {k:>5} n={len(data):2} clear={sum(int(r["hits"])==0 for r in data):2} hits={p("hits"):4.0f} s={p("time"):6.2f} score={p("score"):6.2f}''')
        for k in ['brake','quick']:
            if not groups:continue
            delta=[float(a['score'])-float(b['score']) for a,b in zip(groups['lift'],groups[k])]
            print(f'    {k} vs lift wins {sum(x>0 for x in delta)}/{len(delta)} median lead={stats.median(delta):.2f}s')
    if (wd/'observations.csv').exists():
        raw=list(csv.DictReader((wd/'observations.csv').open()))
        for look in ['0.500','0.620','0.740','0.860','1.000']:
            for lag in ['0','4','8','12']:
                byStyle={}
                for k in ['lift','brake','quick']:
                    subset=[r for r in raw if r['look']==look and r['lag']==lag and r['control']==k]
                    zero=sum(int(r['hits'])==0 for r in subset)
                    medHits=stats.median(int(r['hits']) for r in subset)
                    medTime=stats.median(float(r['score']) for r in subset)
                    byStyle[k]=f'{zero}/{len(subset)} {medHits:2} hits {medTime:6.2f}s'
                print(f'  observation lag {float(lag)/.12:5.1f}ms look {look}',byStyle)
