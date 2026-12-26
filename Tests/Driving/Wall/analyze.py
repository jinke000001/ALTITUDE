"""Check and compare closed-loop driver trials. Only offline digital input is measured."""
import sys,csv,math,re
from collections import defaultdict
from pathlib import Path
from statistics import median

def read(path):
    log=path.with_name("run.log")
    completed=re.search(r'PASS (\d+) runs, (\d+) identical entries',log.read_text()) if log.exists() else None
    if not completed:raise ValueError("No completed trial log next to "+str(path))
    rows=defaultdict(dict)
    for row in csv.DictReader(path.open()):
        ident=tuple(row[k] for k in ['group','style','step','lag','look','band','seed','bias'])
        numbers={k:float(val) for k,val in row.items() if k not in ('group','style','plan')}
        assert all(map(math.isfinite,numbers.values()))
        assert numbers['min_hold']>=12
        assert numbers['finish']==1,(ident,path,row['plan'])
        assert 0<numbers['at']<=numbers['c9']<=numbers['c10']<=numbers['exit']<=numbers['ticks']
        assert ident not in rows[row['plan']]
        numbers['hits']=sum(numbers[k] for k in ('left','right','bridge'))
        rows[row['plan']][ident]=numbers
    assert rows and 'Normal' in rows
    assert sum(map(len,rows.values()))==int(completed[1]) and len(rows['Normal'])==int(completed[2])
    for g in rows.values():
        assert g.keys()==rows['Normal'].keys()
        for k in g:
            assert all(g[k][field]==rows['Normal'][k][field] for field in ('at','early','entry_kmh'))
    return rows

def match_original(rows):
    mode=next(iter(rows['Normal']))[0]
    if mode not in ('fixed','jitter'):return
    original=Path('Evidence/Driving/Keys')/(mode+'-r24.csv')
    n=0
    for row in csv.DictReader(original.open()):
        if row['style'] not in ('Brake','Quick'):continue
        ident=(mode,)+tuple(row[k] for k in ['style','step','lag','look','band','seed','bias'])
        result=rows['Normal'][ident]
        assert int(row['hits'])==result['early']+result['hits'],(ident,row,result)
        assert round(float(row['time'])*120)==result['ticks'],(ident,row,result)
        n+=1
    assert n==len(rows['Normal'])
    return n

def report(path,detail=False):
    rows=read(path)
    print(path, 'entries',len(rows['Normal']),'matched_prefix_fields=Y')
    if path.parent.name.endswith('-r24'):
        same=match_original(rows)
        if same:print('normal time and hit matches to Keys fixture',same)
    paired='LiftBridge18' in rows
    if paired: print('Each Bridge row is scored only versus the SAME look-ahead Lift/Floor drivers.')
    print('plan             hitL+R+bridge affected  L/R/exit(km/h)  gas/brake   raw_delta_ms   raw wins   wins with 0.5s/hit  wins with 1.0s/hit')
    print('                                                                         vs lift/floor  lift/floor  lift/floor    lift/floor')
    for plan,comb in rows.items():
        count=lambda f:sum(int(v[f]) for v in comb.values())
        med=lambda f:median(v[f] for v in comb.values())
        seps=[]
        match=re.search(r'Bridge(16|17|18)',plan) if paired else None
        for tag in ['Lift','Floor']:
            other=tag+(match[0] if match else '')
            seps.append([(v['ticks']-rows[other][id]['ticks'],v['hits']-rows[other][id]['hits']) for id,v in comb.items()])
        def wins(seconds):
            return '/'.join(f"{sum(t+120*seconds*h<0 for t,h in group):3}" for group in seps)
        raw='/'.join(f'{median(delta[0] for delta in group)*1000/120:5.0f}' for group in seps)
        print(f"{plan:<16} {count('left'):3}+{count('right'):3}+{count('bridge'):2} {sum(v['hits']>0 for v in comb.values()):4}    {med('apexL_kmh'):4.1f}/{med('apexR_kmh'):4.1f}/{med('exit_kmh'):4.1f}   {med('gas_down'):2.0f}/{med('brake_down'):2.0f}   {raw:>13}    {wins(0)}   {wins(.5)}     {wins(1)}")
    if detail:
        print('Elapsed time plus the displayed extra seconds per game hit for timed comparison. This is a score simulation only.')
        for plan in ['Normal','Steady60','Steady60Late','Range60','Range65']:
            if plan not in rows:continue
            for other in ['Lift','Floor']:
                for style in ['Brake','Quick']:
                    trials=[(v,rows[other][id]) for id,v in rows[plan].items() if id[1]==style]
                    print(plan,style,'n',len(trials),'vs',other,'times bypassing was faster despite extra hits at fees 0 / .5 / .75 / 1 / 1.25 / 1.5 / 2 / 2.5')
                    for fee in [0,.5,.75,1,1.25,1.5,2,2.5]:
                        wins=sum(y['ticks']+fee*120*y['hits']<x['ticks']+fee*120*x['hits'] and y['hits']>x['hits'] for x,y in trials)
                        print(wins,end=' ')
                    print()

if __name__=='__main__':
    for item in sys.argv[1:]:
        if item=='--detail':continue
        report(Path(item),'--detail' in sys.argv)
