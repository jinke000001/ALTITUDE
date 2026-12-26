"""Sandbox the reviewed model installer against preserved Enduro copies only."""
from cedar059 import STORE,ROOT,PIN,git,sha256
from pathlib import Path
import json,sys,tempfile,subprocess
OLD="32fe840"
receipt=STORE/"Actors"
def read(relative):
    src=ROOT/relative
    assert src.resolve()==src and src.is_file()
    return src.read_bytes()
def test(w):
    def put(path,content):
        f=w/path
        assert f.resolve().is_relative_to(w)
        f.parent.mkdir(parents=True,exist_ok=True)
        f.write_bytes(content)
        return f
    installer=put("Tools/Actors/install.py",git(PIN,"Tools/Actors/install.py"))
    data={}
    for rev,pin in [('003',OLD),('004',PIN)]:
        stage=Path('.work/Actors/stage/Enduro')/rev
        log=Path('Evidence/Actors')/f'Enduro-{rev}-installed.sha256'
        rec=put(log,read(log))
        for report in receipt.glob(f'Enduro-{rev}-rt*.log'):
            put(report.relative_to(ROOT),read(report.relative_to(ROOT)))
        data[rev]={}
        for entry in rec.read_text().splitlines():
            digest,dest=entry.split('  ',1)
            filename=stage/Path(dest).name
            content=read(filename)
            assert sha256(content).hexdigest()==digest and content==git(pin,dest)
            if rev=='004':assert content==read(dest)
            put(filename,content)
            data[rev][dest]=content
        assert len(data[rev])==3
        print(rev,'stage = receipt = git',pin,'and current files' if rev=='004' else '')
    assert git(OLD,"Assets/Altitude/Resources/Actors/Enduro.fbx.meta")==git(PIN,"Assets/Altitude/Resources/Actors/Enduro.fbx.meta")
    def pivots(d):
        p=json.loads(d['Models/Actors/Enduro.json'])
        for part in p['parts']:part.pop('triangles',None)
        return p['parts']
    assert pivots(data['003'])==pivots(data['004'])
    print('unchanged rig, part slots and asset metadata')
    def current():return {dest:(w/dest).read_bytes() for dest in data['004']}
    for dest,content in data['004'].items():put(dest,content)
    def install(args,ok):
        p=subprocess.run([sys.executable,'-B',installer,'Enduro',*args],cwd=w,capture_output=True,timeout=8)
        assert (p.returncode==0)==ok,p.stderr[:120]
    install(['003'],False)
    assert current()==data['004']
    print('unauthorized revision replacement refused')
    install(['003','--from','004'],True)
    assert current()==data['003']
    print('004 to 003 restored all three historical git blobs')
    install(['004','--from','003'],True)
    assert current()==data['004']
    print('003 to 004 restored all three target git blobs')
    put('.work/Actors/stage/Enduro/003/Enduro.json.promote',b'fixture: previous interrupted write')
    install(['003','--from','004'],False)
    now=current()
    print('interruption between file replacements leaves mixed versions',[(k,'003' if v==data['003'][k] else '004') for k,v in now.items()])
    assert all(v in (data['003'][k],data['004'][k]) for k,v in now.items())
    install(['004','--from','003'],True)
    assert current()==data['004']
    print('preserved copies recover mixed install back to 004')
if __name__=='__main__':
    with tempfile.TemporaryDirectory(dir=STORE/'QA'/'cedar059') as sandbox:test(Path(sandbox).resolve())
