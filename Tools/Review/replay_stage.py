"""Protect tools that launch already-built Players. This does not launch the app.
Known selectors must match both sport and length. Old, standalone axis tapes
without a sidecar can still run and must pass the final step comparison.
"""
import csv, re, sys
from pathlib import Path

STAGES=[('rally','east'),('ski','north'),('bike','west'),('plane','river'),('wing','ridge'),(),('lab',)]
def stage(command,args):
    def value(k,fallback):
        if k not in args:return fallback
        i=args.index(k)
        if args.count(k)!=1 or i+1>=len(args) or not args[i+1]:raise ValueError('invalid '+k)
        return args[i+1]
    tape=value('-altReplay',None)
    if tape is None:return ''
    file=Path(tape)
    if not file.is_absolute() or file.name!='axes.csv' or not file.is_file():
        raise ValueError('expected an absolute path to a local axes.csv')
    n=value('-altReplayRun','1')
    if not re.fullmatch('[1-9][0-9]*',n):raise ValueError('expected positive replay number')
    table=file.with_name('events.tsv')
    if not table.exists():return 'Legacy input without route metadata. Check outcome against replay steps.'
    if not table.is_file() or table.is_symlink():raise ValueError('expected a local event file')
    with table.open(encoding='utf-8-sig') as f:
        starts=[e['value'] for e in csv.DictReader(f,delimiter='\t') if e['type']=='begin' and e['run']==n]
    if len(starts)!=1:raise ValueError('missing or ambiguous start for replay '+n)
    info=starts[0].split()
    def field(key):
        result=[v.split('=',1)[1] for v in info if v.startswith(key+'=')]
        if len(result)>1:raise ValueError('duplicate '+key)
        return result[0] if result else None
    kind=field('sport')
    if kind not in ('0','1','2','3','4','6'):raise ValueError('invalid replay sport')
    default={'0':'zy4','3':'scout'}.get(kind,'standard')
    machine=field('vehicle') or default
    if value('-altVehicle',default)!=machine:
        raise ValueError('replay requires vehicle '+machine)
    options=STAGES[int(kind)]
    full=field('full')
    if full is None:
        if command not in options:raise ValueError('wrong replay sport')
        return 'Legacy input without length metadata. Check outcome against replay steps.'
    if full not in ('True','False') or (full=='True' and len(options)==1):raise ValueError('invalid replay length')
    expected=options[int(full=='True')]
    if command!=expected:raise ValueError('replay '+n+' belongs to '+expected+', selected '+command)
    return 'Replay '+n+' matches '+expected

if __name__=='__main__':
    try:
        note=stage(sys.argv[1],sys.argv[2:])
        if note:print(note)
    except (ValueError,OSError,KeyError,csv.Error) as exc:
        sys.exit('Replay preflight failed: '+str(exc))
