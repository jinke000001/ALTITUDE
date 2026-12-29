"""Isolated Mac Player acceptance. Run from repository root with VERSION and an unused trial name.
Uses the real menu handler, synthetic axes and offscreen captures. Never measures display speed."""
import csv, json, math, os, re, subprocess, sys
from pathlib import Path

root=Path(__file__).resolve().parents[2]
version,label=sys.argv[1:3]
if not re.fullmatch(r'\d+\.\d+\.\d+',version) or not re.fullmatch(r'[a-z0-9-]+',label):
    raise SystemExit('need version and fresh label')
os.chdir(root)
evidence=root/'Evidence'/version
review=evidence/label
review.mkdir()
summary=review/'results.jsonl'

def require(test, message):
    if not test: raise RuntimeError(message)

def case(race,job,*options,repeat=None):
    folder=review/job
    command=['Tools/ride',version,race,label+'/'+job,'-altGuest','1','-batchmode','-altOffscreen','1',
             '-altSilent','1','-altRecord','1','-altLensLog','1',*options]
    if repeat: command+=['-altReplay',str(review/repeat/'axes.csv')]
    with (review/(job+'.log')).open('x') as output:
        subprocess.run(command,env=dict(os.environ,ALT_WINDOWS='direct'),stdout=output,stderr=subprocess.STDOUT,check=True,timeout=220)
    with (folder/'events.tsv').open() as stream: lines=list(csv.DictReader(stream,delimiter='\t'))
    def events(k): return [r['value'] for r in lines if r['type']==k]
    require(events('offscreen') and not events('launchFailed') and not events('selectionFailed'),job+' launch')
    require(len(events('begin'))==1,job+' expected a single race')
    begin=events('begin')[0].split()
    free='-altFree' in options
    require('profile=test' in begin and ('mode=free' if free else 'mode=timed') in begin,job+' profile')
    require(('full=True' if race in ('east','river') else 'full=False') in begin,job+' distance')
    finish=events('finish')
    require(len(finish)==1 and all(x in finish[0].split() for x in ['hits=0','reset=0','eligible=False','written=False']),job+' finish '+str(finish))
    if race in ('plane','river'):
        gates=44 if race=='river' else 8
        line='over' if 'high' in options else 'under'
        require(all(k in finish[0].split() for k in [f'bridge={line}',f'core={gates}',f'gates={gates}','misses=0']),job+' flight path')
        require(len(events('air-gate'))==gates and len(events('min-clearance'))==1 and float(events('min-clearance')[0])>0,job+' clearance')
    if race=='wing': require('landed=True' in finish[0].split(),job+' landing')
    if '-altVehicle' in options:
        variant=options[options.index('-altVehicle')+1]
        flips=events('vehicle-choice')
        require(len(flips)==3 and 'vehicle='+variant in flips[0].split() and flips[0]==flips[2] and flips[1]!=flips[2]
                and 'vehicle='+variant in begin,job+' menu swap')
    if repeat:
        require(len(events('replay-check'))==1 and events('replay-check')[0].startswith('same=True'),job+' replay')
        with (review/repeat/'events.tsv').open() as f: original=list(csv.DictReader(f,delimiter='\t'))
        keys={'finish','handbrake','roll-start','roll-link','roll-finish','drift-bank','drift-result','roll-blocked','drift-lost'}
        def stable(log):return [(e['type'],e['value']) for e in log if e['type'] in keys]
        require(stable(lines)==stable(original),job+' rewards or motion diverged')
    with (folder/'view.csv').open() as f:
        data=[r for r in csv.DictReader(f) if r['phase']=='play']
    require(data and all(math.isfinite(float(r[c])) for r in data for c in ('min_x','min_y','max_x','max_y')),job+' camera samples')
    border=min(min(float(r['min_x']),float(r['min_y']),1-float(r['max_x']),1-float(r['max_y'])) for r in data)
    if race in ['rally','east','plane','river']:
        require(border>=0,job+' out of frame '+str(border))
    if '-altSkill' in options or repeat:
        if race=='rally':
            require(events('drift-bank') and len(events('handbrake'))==2,job+' clean drift')
        else:
            require(len(events('roll-start'))==len(events('roll-finish'))==len(events('roll-link'))==1,job+' roll')
    warnings=('Unknown finish:', 'Bad actor axis','Missing model:', 'MissingReferenceException','Shader error')
    log=(folder/'player.log').read_text(errors='replace')
    require(not any(x in log for x in warnings),job+' assets')
    if 'vehicle=falcon' in begin: require('Actors/Falcon Propeller=(0.000, 0.000, 2.246)' in log,job+' propeller')
    report=dict(job=job,frames=len(data),min_border=round(border,4),finish=finish[0],drift=events('drift-result'),roll=events('roll-finish'),replay=events('replay-check'))
    with summary.open('a') as f: f.write(json.dumps(report,ensure_ascii=False)+'\n')
    print(job,finish[0],flush=True)

for race,job,machine,skill,shots in [
    ('rally','r2','r2','drift','0.2,3.85,4.04,32.2,67.6'), ('plane','falcon','falcon','left','1.6,2.28,2.45,2.64,11.5,16.8,33.8'),
    ('rally','zy4',None,'drift','3.85'), ('plane','scout',None,'right','2.39,11.5')]:
    choice=['-altVehicle',machine] if machine else []
    case(race,job,*choice,'-altSkill',skill,'-altShots',shots)
    if machine:case(race,job+'-repeat',*choice,repeat=job)
for race in ('ski','bike','wing'): case(race,race,'-altShots','5')
case('plane','falcon-over','-altVehicle','falcon','-altBranch','high','-altKeys','1','-altSkill','right','-altShots','2.34,11.4')
case('plane','falcon-free','-altVehicle','falcon','-altFree','1','-altSkill','left','-altShots','4.1,6.8')
case('river','falcon-river','-altVehicle','falcon','-altShots','45,134,215')
case('east','r2-pass','-altVehicle','r2','-altShots','35,261,495')
print('PASS',summary)
