"""Read-only FBX geometry, transforms and colors in role-local Unity coordinates."""
import bpy,sys,struct,json,numpy as np
from pathlib import Path
root=Path(__file__).resolve().parents[2]
out=root/'.work/WingView/mesh'
bpy.ops.wm.read_factory_settings(use_empty=True)
data={}
for label in ('Swift','Chute'):
    src=root/'Assets/Altitude/Resources/Gliders'/f'{label}.fbx'
    parsed=json.loads((root/'Models/Gliders'/f'{label}.json').read_text())
    bpy.ops.import_scene.fbx(filepath=str(src),use_anim=False)
    bpy.context.view_layer.update()
    for node in parsed['parts']:
        name=node['name'];ob=bpy.data.objects[name]
        p=np.array(ob.matrix_world.translation)
        m=np.array(ob.matrix_world)
        assert np.max(np.abs(p-np.array(node['origin_m'])))<1e-5
        print(name,ob.parent.name if ob.parent else '-',p)
        ob.data.calc_loop_triangles()
        va=np.array([tuple(v.co) for v in ob.data.vertices])
        va=(va@m[:3,:3].T)[:,[0,2,1]]
        np.asarray(va,dtype='<f4').tofile(out/f'{name}.pts')
        data[name]=dict(pivot=p[[0,2,1]].tolist(),parent=node['parent'],vertex=len(va),triangles=len(ob.data.loop_triangles))
(out/'model.json').write_text(json.dumps(data,indent=2))
