"""Check the Apple Silicon Editor and match URP to its bundled copy before first import."""
import sys,json,subprocess
from pathlib import Path
path=Path(sys.argv[1]).resolve()
assert path.name=='Unity.app' and (path/'Contents/MacOS/Unity').is_file(), path
modules=path.parent/'PlaybackEngines/MacStandaloneSupport'
print('Host',path)
print('Standalone', modules, modules.is_dir())
root=path/'Contents/Resources/PackageManager/BuiltInPackages'
assert root.exists(),root
data={p.parent.name:json.loads(p.read_text())['version'] for p in root.glob('*/package.json')}
manifest=Path('Packages/manifest.json')
j=json.loads(manifest.read_text())
print('Builtin package count',len(data))
for k,v in j['dependencies'].items():
    if data.get(k) != v:print(k,v,data.get(k,'registry'))
urp='com.unity.render-pipelines.universal'
if j['dependencies'][urp]!=data[urp]:
    assert not Path('Packages/packages-lock.json').exists(), 'URP changed after first import'
    j['dependencies'][urp]=data[urp]
    manifest.write_text(json.dumps(j,indent=2)+'\n')
for k in ('com.unity.render-pipelines.core',urp,'com.unity.shadergraph','com.unity.ugui','com.unity.modules.vehicles','com.unity.modules.imgui'):
    print(k,data.get(k))
print('Apple executables',subprocess.check_output(['lipo','-archs',path/'Contents/MacOS/Unity'],text=True).strip())
