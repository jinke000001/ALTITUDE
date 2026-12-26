"""Materialize only specific public sources, checked against the tree's content IDs."""
import hashlib, json, pathlib, subprocess, urllib.parse, sys, re, tarfile
base=pathlib.Path(__file__).resolve().parents[3]
reuse=base/'.work/Reuse'
sources={
 'Air':('zarrar3d/ArcadeAircraftPhysics','342383e89d0e998e7c3c43472eae09c146aa8864'),
 'Splines/Open':('RobProductions/OpenSplinePlacer','02b36eb430942ab8de064d6f679a6db8d1a9cff4'),
 'Splines/Roads':('PolsCommits/procedural-roads','1756cb23e86bf4584ab6fa7024c1e537aad208b7')}
def public(url):
    return subprocess.check_output(['curl','-q','-fsSL','--connect-timeout','12','--max-time','110','--retry','2','-A','Altitude-Local-Component-Evaluation','--max-filesize','55000000',url])
def build(name):
    repo,sha=sources[name];root=reuse/name
    root.mkdir(parents=True,exist_ok=True)
    tree=root/'tree.json'
    if not tree.exists():tree.write_bytes(public('https://api.github.com/repos/'+repo+'/git/trees/'+sha+'?recursive=1'))
    tree=json.loads(tree.read_bytes());assert tree['sha']==sha and not tree.get('truncated')
    for entry in tree['tree']:
        path=entry['path']
        if entry['type']!='blob' or entry['mode'] not in ('100644','100755'):continue
        if not re.search(r'(^|/)(LICENSE(\.md|\.txt)?|COPYING|README.md)$|\.(unitypackage|cs|asmdef)$|/package\.json$',path,re.I):continue
        target=root/'original'/path
        if not target.resolve().is_relative_to((root/'original').resolve()):raise Exception('unexpected path')
        print(name,path,entry['size'],flush=True)
        if '--files' not in sys.argv:continue
        target.parent.mkdir(exist_ok=True,parents=True)
        contents=target.read_bytes() if target.exists() else public('https://raw.githubusercontent.com/'+repo+'/'+sha+'/'+urllib.parse.quote(path))
        assert len(contents)==entry['size']
        assert hashlib.sha1(b'blob %d\0'%len(contents)+contents).hexdigest()==entry['sha']
        if not target.exists():target.write_bytes(contents)
        if name!='Air' or target.suffix!='.unitypackage':continue
        # No tar extraction or code execution. Read the names, then only the C# sources.
        by_guid={}
        with tarfile.open(target,'r:gz') as t:
            for e in t:
                m=re.fullmatch(r'(?:\./)?([a-f0-9]{32})/(pathname|asset)',e.name)
                if not m or not e.isfile():continue
                by_guid.setdefault(m.group(1),{})[m.group(2)]=e
            info=[]
            for guid,d in by_guid.items():
                if 'pathname' not in d:continue
                assert d['pathname'].size<2048
                key=t.extractfile(d['pathname']).read().decode()
                info.append([guid,key,d['asset'].size if 'asset' in d else None])
                if 'asset' in d and key.endswith('.cs'):
                    assert d['asset'].size<400000 and re.fullmatch('[A-Za-z0-9_]+.cs',pathlib.Path(key).name)
                    code=t.extractfile(d['asset']).read()
                    dest=root/'scripts'/pathlib.Path(key).name
                    dest.parent.mkdir(exist_ok=True)
                    if dest.exists(): assert dest.read_bytes()==code
                    else:dest.write_bytes(code)
            (root/'inventory.json').write_text(json.dumps(info,indent=2))
if __name__=='__main__':
    for name in sources:
        if len(sys.argv)>1 and sys.argv[1]!='--files' and sys.argv[1]!=name:continue
        build(name)
