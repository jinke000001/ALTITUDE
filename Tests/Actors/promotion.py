"""Rehearse actor changes only in an empty sandbox, including a failed rename."""
from pathlib import Path
import hashlib, os, re, runpy, shutil, sys
from unittest.mock import patch
root=Path(__file__).resolve().parents[2]
if len(sys.argv)!=2 or re.fullmatch('[A-Za-z0-9][A-Za-z0-9_-]{0,62}',sys.argv[1]) is None:raise ValueError('tag')
sandbox=root/'.work/Actors/tests'/sys.argv[1]
sandbox.mkdir(parents=True,exist_ok=False)
tools=sandbox/'Tools/Actors'
tools.mkdir(parents=True)
installer=tools/'install.py'
installer.write_bytes((root/'Tools/Actors/install.py').read_bytes())
stage=Path('.work/Actors/stage/Enduro')
proof=Path('Evidence/Actors')
data={}
for revision in ['003','004']:
    data[revision]={}
    for log in (root/proof).glob(f'Enduro-{revision}-*'):
        if log.suffix not in ('.log','.sha256'):continue
        (sandbox/proof).mkdir(exist_ok=True,parents=True)
        shutil.copyfile(log,sandbox/proof/log.name)
    for entry in (root/proof/f'Enduro-{revision}-installed.sha256').read_text().splitlines():
        digest,dest=entry.split('  ')
        src=stage/revision/Path(dest).name
        b=(root/src).read_bytes()
        assert hashlib.sha256(b).hexdigest()==digest
        (sandbox/src).parent.mkdir(parents=True,exist_ok=True)
        (sandbox/src).write_bytes(b)
        data[revision][dest]=b
        if revision=='004':
            (sandbox/dest).parent.mkdir(parents=True,exist_ok=True)
            (sandbox/dest).write_bytes(b)
def install(rev,when=0):
    real=os.replace
    called=0
    def replace(src,dst):
        nonlocal called
        assert Path(src).resolve().is_relative_to(sandbox)
        assert Path(dst).resolve().is_relative_to(sandbox)
        called+=1
        if when==called:raise OSError('deliberate failure at replace '+str(when))
        return real(src,dst)
    old='004' if rev=='003' else '003'
    try:
        with patch.object(sys,'argv',[str(installer),'Enduro',rev,'--from',old]),patch.object(os,'replace',replace):
            runpy.run_path(str(installer),run_name='__main__')
    except OSError as e:
        print('installer declined',e);return False
    return True
def check(rev):
    for d,b in data[rev].items():
        match=(sandbox/d).read_bytes()==b
        print(d,rev,match,flush=True)
        assert match,'mixed actor install'
stale=sandbox/stage/'003/Enduro.json.promote'
stale.write_bytes(b'sentinel')
assert not install('003') and stale.read_bytes()==b'sentinel'
check('004')
stale.rename(stale.with_suffix('.retained'))
for step in range(1,4):
    assert not install('003',step)
    check('004')
for v in ['003','004','004']:
    assert install(v);check(v)
print('PASS stale staging, 3 interrupted moves, rollback, promotion and retry')
