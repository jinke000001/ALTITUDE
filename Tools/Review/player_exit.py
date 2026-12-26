"""LaunchServices can return zero even when the Player calls Quit(2).
Check only launch and termination, leaving outcome and pace to their own audits."""
from pathlib import Path
import csv, re, sys, os

def inspect(folder, command, version):
    table=folder/'events.tsv'
    report=folder/'player.log'
    if not table.is_file() or not report.is_file():
        return 'missing Player evidence'
    with table.open(encoding='utf-8-sig') as f:
        entries=list(csv.DictReader(f,delimiter='\t'))
    kinds={e['type'] for e in entries}
    if not entries or entries[0]['type']!='build' or not entries[0]['value'].startswith(version+' / '):
        return 'unexpected build'
    issues=kinds.intersection({'launchFailed','selectionFailed','preloadFailed','captureFailed','incomplete'})
    if issues:return 'Player reported '+', '.join(sorted(issues))
    for line in report.read_text(encoding='utf8',errors='replace').splitlines():
        if re.match(r'^(?:[\w.]*Exception:|Shader error|Fatal [Ee]rror|Crash!!!)',line):
            return line.split(':')[0][:68]
    if 'offscreen' in kinds:
        if (folder/'frames.csv').exists() or not (folder/'logic.csv').is_file():return 'ambiguous timing source'
        for e in entries:
            if e['type'] not in ('ui','shot'):continue
            path=folder/e['value'].split(' ')[0]
            if not path.is_file() or path.parent!=folder or path.stat().st_size<512:return 'missing render'
            with path.open('rb') as image:
                if image.read(24)[16:]!=b'\0\0\x07\x80\0\0\x04\x38':return 'wrong render size'
    if command=='manual':return None if 'phase' in kinds else 'no on-screen phase'
    if command in {'map','switch'}:return None if 'switch-end' in kinds else 'incomplete route selection'
    if 'replay-open' in kinds:
        checks=[e['value'] for e in entries if e['type']=='replay-check']
        mismatches=[v for v in checks if not v.startswith('same=True ')]
        if mismatches:
            if os.environ.get('ALT_REPLAY_EXPERIMENT')!='1':return 'replay diverged: '+mismatches[0][:180]
            print('Experimental replay diverged. Not an exact reproduction.')
        if 'partial' not in kinds and (not checks or len(checks)!=sum(e['type']=='begin' for e in entries)):
            return 'missing replay result'
    if 'partial' in kinds or 'replay-end' in kinds:
        print('Partial run, no full-course result')
        return None
    starts=sum(e['type']=='begin' for e in entries)
    finishes=sum(e['type']=='finish' for e in entries)
    if not starts or starts!=finishes:return f'begin={starts} finish={finishes}'
    if command=='relay' and finishes<2:return 'missing relay'
    return None

if __name__=='__main__':
    problem=inspect(Path(sys.argv[1]),sys.argv[2],sys.argv[3])
    if problem:sys.exit('Player check failed: '+problem)
