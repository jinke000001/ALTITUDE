"""No imported scene or installers. Lab under .work with explicitly selected, reviewed scripts."""
import sys, re, json, shutil, pathlib, tarfile, hashlib
base=pathlib.Path(__file__).resolve().parents[3]
folder=base/'.work/Reuse'
air=folder/'Air'
tag=sys.argv[1]
assert re.fullmatch('bench-[a-z0-9-]+',tag)
lab=folder/tag
assert not lab.exists()
scripts=lab/'Assets'
editor=scripts/'Editor'
editor.mkdir(exist_ok=False,parents=True)
(lab/'ProjectSettings').mkdir()
shutil.copy(base/'ProjectSettings/ProjectVersion.txt',lab/'ProjectSettings')
(lab/'Packages').mkdir()
(lab/'Packages/manifest.json').write_text(json.dumps({'dependencies':{'com.unity.modules.physics':'1.0.0','com.unity.modules.terrain':'1.0.0','com.unity.modules.terrainphysics':'1.0.0','com.unity.modules.imgui':'1.0.0','com.unity.splines':'2.9.2'}},indent=2))
for path in [folder/'Air',folder/'Splines/Roads',folder/'Splines/Open']:
    shutil.copy(path/'original/LICENSE',lab/('LICENSE-'+path.name))
for f in (folder/'Splines/Open/original/Runtime/Scripts').rglob('*.cs'):shutil.copy(f,scripts)
for f in (folder/'Splines/Roads/original/Assets/Scripts').rglob('*.cs'):
    if f.name!='RoadEditorWindow.cs':shutil.copy(f,scripts)
for f in ('MountainPath.cs','CourseLine.cs','Geometry.cs'):
    shutil.copy(base/'Assets/Altitude/World'/f,scripts)
shutil.copy(base/'Assets/Altitude/Core/EchoRoute.cs',scripts)
for f in (base/'Tests/Reuse/Air').glob('*.cs'):shutil.copy(f,editor)
for f in (base/'Tests/Reuse/Splines').glob('*.cs'):shutil.copy(f,editor)
# Extract collider transforms, not the demo's actual art, scene or scripts.
m=json.loads((air/'inventory.json').read_text()); guid=next(g for g,n,s in m if n.endswith('.unity'))
with tarfile.open(next((air/'original').glob('*.unitypackage'))) as t:
    f=t.extractfile(next(o for o in t if o.name.lstrip('./')==guid+'/asset')); scene=f.read().decode()
items=re.split('^--- !u!(\\d+) &(\\d+)\\n',scene,flags=re.M)
nodes={};colliders=set()
def find(s,key):
    return re.search('^  '+key+r': (.+)$',s,re.M)[1]
def member(s,key):return int(re.search(r'fileID: (\d+)',find(s,key))[1])
def vec(s,key):return [float(x) for x in re.findall(r'[xyzw]: ([^,}]+)',find(s,key))]
for i in range(1,len(items),3):
    kind,idx,s=items[i:i+3];idx=int(idx)
    if kind=='4': nodes[idx]=(member(s,'m_GameObject'),member(s,'m_Father'),vec(s,'m_LocalPosition'),vec(s,'m_LocalRotation'),vec(s,'m_LocalScale'))
    if kind=='65':colliders.add(member(s,'m_GameObject'))
lines=['using UnityEngine; public static class Fuselage {public static void Demo(Transform parent){']
def visit(idx,ref):
    for id,(obj,ancestor,pos,q,scale) in nodes.items():
        if ancestor!=idx:continue
        x='t'+str(id)
        def cs(a):return ','.join(str(v)+'f' for v in a)
        lines.append(f'var {x}=new GameObject("fixture").transform;{x}.SetParent({ref},false);{x}.localPosition=new Vector3({cs(pos)});{x}.localRotation=new Quaternion({cs(q)});{x}.localScale=new Vector3({cs(scale)});')
        if obj in colliders:lines.append(f'{x}.gameObject.AddComponent<BoxCollider>();')
        visit(id,x)
visit(879574840,'parent')
(editor/'Fuselage.cs').write_text('\n'.join(lines+['}}']))
print('extracted',sum('BoxCollider' in l for l in lines),'boxes')
# Inject recorded controls at the entry of upstream HandleInput and call the
# original FixedUpdate forces in a manually stepped, offscreen PhysX scene.
src=(air/'scripts/Aircraft.cs').read_text()
assert 'System.IO' not in src and 'Process.' not in src and 'UnityEditor' not in src
src=src[:src.index('    void Awake()')]+'''
    float benchDt;
    public void Demo(float dt,int version){
        benchDt=dt;
        rb=GetComponent<Rigidbody>();
        rb.centerOfMass=new Vector3(0,0,1.24f);
        liftCoefficient=1.8f;
        turnRate=new Vector3(35,15,45);
        if(version>=2){throttle=_EngineThrottle=.5f;}
        if(version>=3){stallSpeed=22;cornerSpeed=46;maxSpeed=82;}
        if(version>=4){liftCoefficient=6.8f;enginePower=5080f;}
    }
    public void Bench(float keyboardPitch,float keyboardRoll,bool more,bool less){
        float keyboardYaw=0;
        mousePitch=0;mouseRoll=0;
''' +src[src.index('        pitch = Mathf.Clamp(keyboardPitch'):]
src=src[:src.index('    private void ChaseCamera()')]+src[src.index('    private void CalculationsAndDebugInfo()'):]
src=src.replace('ThrottleInput = throttle;','''ThrottleInput = throttle;
        CalculationsAndDebugInfo();
        LiftDragAndLateralForces();
        StallBehavior();
        DampingForces();
        TurnTorque();
        HandleEngineThrust();''')
src=src.replace('Input.GetKey(KeyCode.LeftControl)','less').replace('Input.GetKey(KeyCode.LeftShift)','more').replace('Time.deltaTime','benchDt').replace('rb.velocity','rb.linearVelocity')
src=re.sub(r'#if UNITY_EDITOR.*?#endif','',src,flags=re.S)
assert not re.search(r'\bInput\s*\.',src)
(scripts/'Aircraft.cs').write_text('// Adapted for input / clock / camera isolation, see LICENSE-Air.\n'+src)
files=sorted(p for p in lab.rglob('*') if p.is_file())
(lab/'inputs.sha256').write_text(''.join(hashlib.sha256(p.read_bytes()).hexdigest()+'  '+str(p.relative_to(lab))+'\n' for p in files))
print(lab)
