#!/usr/bin/python3
"""Local fixtures only. Never request an AGY response or change the Unity project."""
import json,shutil,runpy,hashlib,tempfile,subprocess,re
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
m=runpy.run_path(str(ROOT/'Tools/AGY/collect'))
check,hashes,digest=(m[k] for k in ('check','hashes','digest'))
def save(p,data):
    p.parent.mkdir(parents=True,exist_ok=True)
    p.write_text(json.dumps(data) if type(data)!=str else data)
def negative(expected):
    global rejected
    try:check('fixture',tree)
    except ValueError as e:
        assert expected in str(e),str(e)
        print('PASS rejected',expected)
        rejected+=1
        return
    raise AssertionError('Accepted '+expected)
with tempfile.TemporaryDirectory(dir=ROOT/'.work') as tmp:
    tree=Path(tmp).resolve()
    work=tree/'.work/AGY/fixture'
    base=tree/'.work/AGY-base/fixture'
    proof=tree/'Evidence/AGY/fixture'
    tool=tree/'Tools/AGY/check'
    tool.parent.mkdir(parents=True)
    shutil.copy2(ROOT/'Tools/AGY/check',tool)
    path='Assets/Altitude/Course.cs'
    dep='Assets/Altitude/Model.cs'
    new='Assets/Altitude/Light.cs'
    for root in (tree,work,base):
        save(root/path,'class Course : Model {}\n')
        save(root/dep,'class Model {}\n')
    version=re.search(r'm_EditorVersion: (\S+)',(ROOT/'ProjectSettings/ProjectVersion.txt').read_text())[1]
    sdk=Path('/Applications/Unity/Hub/Editor')/version/'Unity.app/Contents/Resources/Scripting/DotNetSdk'
    rsp=max(ROOT.glob('Library/Bee/artifacts/*P.dag/Assembly-CSharp.rsp'),key=lambda p:p.stat().st_mtime)
    refs=[]
    for line in rsp.read_text().splitlines():
        if line.startswith('-r:"'):refs.append('-r:"'+str(ROOT/line[4:-1])+'"')
    save(base/'player.rsp','-target:library\n'+'\n'.join(refs)+'\n')
    mock='local-synthetic-fixture-only'
    spec=dict(model=mock,write=[path,new],new=[new],inputs=hashes(work),frozen=hashes(base),sdk=str(sdk),validator=digest(tool.read_bytes()))
    save(proof/'spec.json',spec)
    save(work/path,'class Course : Model { public Light lamp = new Light(); }\n')
    save(work/new,'class Light {}\n')
    def compile_candidate():
        run=subprocess.run([tool],cwd=work,capture_output=True,text=True)
        assert run.returncode==0,run.stdout+run.stderr
        return run.stdout.strip().splitlines()[-1].split()[1]
    report=compile_candidate()
    result=dict(model=mock,response='LOCAL SYNTHETIC TEST',outputs={n:digest((work/n).read_bytes()) for n in [path,new]},status='SUCCESS')
    trace=[dict(tool='run_command',error=False,check=report)]
    save(proof/'result.json',result)
    save(proof/'tools.json',trace)
    out=check('fixture',tree)
    assert (out/'changes.diff').read_text().count('@@ ')==2
    assert (out/'files'/path).read_bytes()==(work/path).read_bytes()
    print('PASS local synthetic receipt, real Roslyn baseline and repeat compile, copied for review only')
    rejected=0
    for key,val,msg in [('model','other','model mismatch'),('response','','empty'),('status','FAILED','failed'),('outputs',{},'result changed')]:
        save(proof/'result.json',{**result,key:val})
        negative(msg)
    save(proof/'result.json',result)
    save(proof/'tools.json',[])
    negative('no self-check')
    save(proof/'tools.json',trace)
    rogue=work/'wrong.txt'
    rogue.symlink_to(tree/dep)
    negative('redirected')
    rogue.unlink()
    save(rogue,'not allowed')
    negative('file added')
    rogue.unlink()
    save(work/dep,'modified')
    negative('read-only')
    shutil.copyfile(tree/dep,work/dep)
    save(tree/dep,'changed')
    negative('project input changed')
    shutil.copyfile(work/dep,tree/dep)
    save(tree/new,'conflict')
    negative('new path collision')
    (tree/new).unlink()
    save(base/path,'modified')
    negative('modified baseline')
    shutil.copyfile(tree/path,base/path)
    save(proof/'spec.json',{**spec,'new':['../new']})
    negative('invalid ownership')
    save(proof/'spec.json',{**spec,'write':['../new']})
    negative('invalid path')
    save(proof/'spec.json',spec)
    save(work/path,'class Course : Missing {}')
    result['outputs'][path]=digest((work/path).read_bytes())
    save(proof/'result.json',result)
    trace[0]['check']=digest(json.dumps(result['outputs'],sort_keys=True).encode())
    save(proof/'tools.json',trace)
    negative('independent build failed')
    save(proof/'error.txt','synthetic failure')
    negative('service failed')
    assert not (tree/new).exists() and (tree/path).read_text()=='class Course : Model {}\n'
    print('PASS',rejected,'negative cases. No AGY invocation, no real delivery.')
