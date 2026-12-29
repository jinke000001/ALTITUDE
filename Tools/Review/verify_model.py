"""Check an ALTITUDE Windows asset pack into a new inspection directory, never execute scripts."""
import hashlib, io, json, pathlib, re, sys, zipfile
from pathlib import Path, PurePosixPath

def require(ok, why):
    if not ok: raise ValueError(why)

def digest(data): return hashlib.sha256(data).hexdigest()

def unpack(archive):
    path=archive.resolve(strict=True)
    receipt=json.loads(path.with_suffix('.json').read_text())
    require(0 < path.stat().st_size == receipt['bytes'] < 128*1024**2,'size')
    data=path.read_bytes()
    require(digest(data)==receipt['sha256'],'archive SHA256')
    payload={}
    with zipfile.ZipFile(io.BytesIO(data)) as z:
        require(1<len(z.filelist)<128 and sum(m.file_size for m in z.filelist)<400*1024**2,'bounds')
        roots=set()
        for m in z.filelist:
            loc=PurePosixPath(m.filename)
            require(re.fullmatch(r'[A-Za-z0-9_./-]+',m.filename) and not loc.is_absolute() and
                '..' not in loc.parts and len(loc.parts)>=2 and str(loc)==m.filename and
                loc.suffix.lower() in {'.py','.blend','.fbx','.md','.txt','.json','.png','.jpg'},'path')
            roots.add(loc.parts[0])
            key='/'.join(loc.parts[1:])
            require(key.lower() not in {k.lower() for k in payload},'duplicate')
            payload[key]=z.read(m)
        require(len(roots)==1,'layout')
    checks=payload.pop('SHA256SUMS.txt')
    expected={}
    for line in checks.decode('utf-8-sig').splitlines():
        sha,key=line.split('  ',1)
        require(key not in expected,'ambiguous manifest')
        expected[key]=sha.lower()
    require({n:digest(b) for n,b in payload.items()}==expected,'member SHA256')
    directory=path.with_suffix('')
    directory.mkdir(exist_ok=False)
    payload['SHA256SUMS.txt']=checks
    for key,binary in payload.items():
        target=directory/key
        target.parent.mkdir(exist_ok=True,parents=True)
        with target.open('xb') as f: f.write(binary)
    print(directory.name,receipt['bytes'],'bytes',len(expected),'members verified',receipt['sha256'])
if __name__=='__main__': unpack(Path(sys.argv[1]))
