"""Read public metadata, license and controller code only, no game assets or contact with hosts."""
import json,hashlib,tarfile,subprocess
from pathlib import Path
root=Path(__file__).resolve().parents[3]
temp=root/'.work/Reuse/Pad'
temp.mkdir(parents=True,exist_ok=True)
wand='d75f65212681da26b251bf60a3cf71b802671607'
peak='ce7a66b1abf86fdc9f1b1123cd2b5f3a5e96dfeb'
def sha(data):return hashlib.sha256(data).hexdigest()
def text(url):
    return subprocess.check_output(['curl','--proto','=https','--retry','2','--max-time','45','-fsSL',url])
archive=root/'.work/Phone/wand.tgz'
digest=sha(archive.read_bytes())
assert digest=='16e0291b405d1064e36bc90f6b8bc837d69d0be61e2d52c901da5c9bcb7e8760',digest
print('wildwinter/phone-wand v0.10.0 archive sha256',digest)
with tarfile.open(archive) as ar:
    assert ar.pax_headers.get('comment')==wand
    print('pax commit confirmed',wand)
    n=0
    for p in ar:
        if p.isfile() and (p.name.endswith(('.cs','.ts','package.json','LICENSE','.md'))):
            linked=archive.parent/p.name
            data=ar.extractfile(p).read()
            assert data==linked.read_bytes(),p.name
            if p.name.endswith('LICENSE') and p.name.count('/')==1:
                print(data.decode().splitlines()[0],data.decode().splitlines()[2])
            if p.name.endswith('clients/unity/PhoneWand/package.json'):
                package=json.loads(data)
                assert package.get('version')=='0.10.0'
                print('Unity package',package.get('version'),'target',package.get('unity'))
            n+=1
    print('verified source/doc files',n)
manifest=temp/'peak-tree.json'
if not manifest.exists():
    data=text(f'https://api.github.com/repos/agi23-g8/peak-panic/git/trees/{peak}?recursive=1')
    manifest.write_bytes(data)
meta=json.loads(manifest.read_bytes())
assert meta['sha']==peak and meta['truncated']==False
print('agi23-g8/peak-panic commit',peak)
tree={e['path']:e['sha'] for e in meta['tree'] if e['type']=='blob'}
for file in ['LICENSE','README.md','Assets/Scripts/Inputs/MobileAccelerometer.cs',
        'Assets/Scripts/Inputs/EnableAccelerometer.cs','Assets/Scripts/UI/ClientUIManager.cs',
        'Assets/Scripts/Networking/NetworkPlayer.cs','Assets/Scripts/Networking/RelayManager.cs',
        'Assets/Scripts/Networking/ServerManager.cs']:
    out=temp/'peak'/file
    data=out.read_bytes() if out.exists() else text(f'https://raw.githubusercontent.com/agi23-g8/peak-panic/{peak}/{file}')
    assert len(data)<200000
    blob=hashlib.sha1(b'blob '+str(len(data)).encode('ascii')+b'\0'+data).hexdigest()
    assert blob==tree[file],file
    if not out.exists():
        out.parent.mkdir(exist_ok=True,parents=True)
        out.write_bytes(data)
    if file=='LICENSE':
        lines=data.decode().splitlines()
        print(lines[0],lines[2])
    print('blob checked',blob,file,'sha256',sha(data))
