"""Run the Mac Player's East Pass obstacle probes in guest mode.
Run separately from the clean races. Two of these three flights intentionally crash.
Usage from project root: python3 -Bu Tests/Flagship/surface.py 0.1.163
"""
import csv, json, os, re, subprocess, sys
from pathlib import Path

root = Path(__file__).resolve().parents[2]
os.chdir(root)
version = sys.argv[1]
if not re.fullmatch(r'\d+\.\d+\.\d+', version):
    raise SystemExit('Expected a version')

folder = root / 'Evidence' / version / 'surface'
folder.mkdir()
for scenario, impact in [('pass-hit', True), ('pass-over', False), ('pass-rock', True)]:
    args = ['Tools/ride',version,'plane','surface/'+scenario,'-batchmode','-altOffscreen','1',
            '-altGuest','1','-altSilent','1','-altRecord','1','-altVehicle','falcon',
            '-altBranch',scenario,'-altLimit','2','-altShots','0.025,0.25,0.75']
    with (folder/(scenario+'.log')).open('x') as f:
        subprocess.run(args,env=dict(os.environ,ALT_WINDOWS='direct'),stdout=f,stderr=subprocess.STDOUT,check=True,timeout=120)
    with (folder/scenario/'events.tsv').open() as f:
        events = list(csv.DictReader(f,delimiter='\t'))
    with (folder/scenario/'fly.csv').open() as f:
        flight = list(csv.DictReader(f))
    kinds = [e['type'] for e in events]
    begin = [e['value'] for e in events if e['type']=='begin']
    if len(begin)!=1 or not all(s in begin[0].split() for s in ['vehicle=falcon','profile=test']):
        raise SystemExit(scenario+' wrong plane/profile')
    if not {'inspection','offscreen','partial'} <= set(kinds) or len(flight)<240:
        raise SystemExit(scenario+' incomplete')
    if any(kinds.count(k)!=int(impact) for k in ('air-fault','hit','reset')):
        raise SystemExit(scenario+' unexpected contact or recovery count')
    margin = min(float(row['clearance']) for row in flight)
    if impact:
        if not (margin<=0 and kinds.index('air-fault')<kinds.index('hit')<kinds.index('reset')
                and float(flight[-1]['clearance'])>5 and int(flight[-1]['flags'])==0):
            raise SystemExit(scenario+' failed to recover')
    elif not margin>0:
        raise SystemExit(scenario+' clear flight reported contact')
    proof = dict(scenario=scenario,expected_contact=impact,resets=kinds.count('reset'),min_metres=margin,
                 final_metres=float(flight[-1]['clearance']),fault=[e['value'] for e in events if e['type']=='air-fault'])
    with (folder/'results.jsonl').open('a') as out:
        out.write(json.dumps(proof,ensure_ascii=False)+'\n')
    print(proof)
