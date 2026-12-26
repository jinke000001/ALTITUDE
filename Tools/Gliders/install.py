"""Promote one approved revision. Refuses to replace any differing asset."""
from pathlib import Path
import hashlib, sys, os
# Same project-local staging gates as Tools/Actors/install.py.
root=Path(__file__).resolve().parents[2]
name,rev=sys.argv[1:]
assert name in ('Alpine','Swift','Chute') and rev.isdigit()
path=root/'.work/Gliders/stage'/name/rev
logs=[p.read_text() for p in (root/'Evidence/Gliders').glob(f'{name}-{rev}-rt*.log')]
targets=[]
for ext in ('blend','json','fbx'):
    src=path/(name+'.'+ext)
    destination=root/('Assets/Altitude/Resources/Gliders' if ext=='fbx' else 'Models/Gliders')/src.name
    content=src.read_bytes()
    digest=hashlib.sha256(content).hexdigest()
    assert any(f'PASS {name} {rev}' in l and digest in l for l in logs),src
    assert not destination.exists() or destination.read_bytes()==content,destination
    targets.append((destination,content,digest))
for dest,content,digest in targets:
    dest.parent.mkdir(parents=True,exist_ok=True)
    if not dest.exists():
        staging=path/(dest.name+'.promote')
        with staging.open('xb') as out:out.write(content)
        # Atomic no-clobber promotion on this local volume.
        os.link(staging,dest)
        staging.unlink()
    assert dest.read_bytes()==content
    print(digest,dest.relative_to(root),sep='  ')
